using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace Aphae.Core
{
    /// <summary>What the title screen says about a save. Reading it is quick.</summary>
    public sealed class SavedInfo
    {
        /// <summary>The place the player was in, by the id of its set, or <see cref="SavedGame.TestOffice"/>.</summary>
        public string Place { get; internal set; }
        public int Day { get; internal set; }
        /// <summary>"14:05".</summary>
        public string Time { get; internal set; }
        public bool HasEpisode { get; internal set; }
    }

    /// <summary>
    /// A whole game as bytes, and back: the place the player is in, with its
    /// episode if one is running, and every other place they have been to,
    /// each in a block of its own. What was saved and loaded goes on exactly
    /// as if it had not been. Where the bytes are kept is up to the game.
    ///
    /// The first 16 bytes never change their meaning, so that every version
    /// can tell a damaged save from one that a later version wrote.
    /// </summary>
    public sealed class SavedGame
    {
        /// <summary>Goes up when a version can no longer read what the next one writes: see "Saves" in unity/README.md.</summary>
        public const int Format = 1;
        /// <summary>The place that has no set data.</summary>
        public const string TestOffice = "office";

        // No save of a game comes near this. It is there for a file that is not one.
        internal const int MostBytes = 64 * 1000 * 1000;
        const int MostPlaces = 100;
        static readonly byte[] Magic = { (byte)'A', (byte)'p', (byte)'h', (byte)'a', (byte)'e', (byte)'S', (byte)'a', (byte)'v' };
        const int FrontBytes = 16, HashBytes = 32;

        /// <summary>A place the player has been to.</summary>
        public sealed class PlayedPlace
        {
            public string Id { get; }
            public Simulation Sim { get; }

            public PlayedPlace(string id, Simulation sim)
            {
                Id = id;
                Sim = sim;
            }
        }

        /// <summary>Where the player is. Always one of <see cref="Places"/>, and the first.</summary>
        public string Place { get; private set; }
        /// <summary>What places they have not been to yet are made from.</summary>
        public int RunSeed { get; private set; }
        public IReadOnlyList<PlayedPlace> Places { get; private set; }
        /// <summary>The episode in the place they are in, or null in free play.</summary>
        public Episode Episode { get; private set; }
        /// <summary>Places that could not be read. They start fresh, and the player is told.</summary>
        public IReadOnlyList<string> StartFresh { get; private set; }
        /// <summary>Those of <see cref="StartFresh"/> that were damaged. The others have changed since the save.</summary>
        public IReadOnlyList<string> DamagedPlaces { get; private set; }

        public Simulation Sim => Places[0].Sim;

        // --- Writing ---

        /// <summary>
        /// The game as it stands. Never during a step: ask <see cref="MayWrite"/>, and
        /// otherwise wait for the end of it. An episode that has let go of its place is left out.
        /// </summary>
        /// <param name="place">Where the player is.</param>
        /// <param name="places">Every place they have been to, in any order.</param>
        public static byte[] Write(string place, int runSeed, IReadOnlyList<PlayedPlace> places, Episode episode = null)
        {
            var ordered = new List<PlayedPlace>();
            foreach (var one in places)
                if (one.Id == place)
                    ordered.Insert(0, one);
                else
                    ordered.Add(one);
            if (ordered.Count == 0 || ordered[0].Id != place)
                throw new ArgumentException($"{place} is not one of the places", nameof(place));
            if (episode != null && !episode.IsRunning)
                episode = null;
            if (episode != null && episode.Sim != ordered[0].Sim)
                throw new ArgumentException("the episode is in another place", nameof(episode));
            if (!MayWrite(places, episode))
                throw new InvalidOperationException("a game is not saved in the middle of a step");

            var stream = new MemoryStream();
            var to = new BinaryWriter(stream);
            to.Write(Magic);
            to.Write(Format);
            to.Write(FrontCheck(stream.ToArray()));
            Block(to, inner =>
            {
                SaveInput.WriteText(inner, place);
                inner.Write(runSeed);
                inner.Write((int)ordered[0].Sim.Clock.GameMinutes);
                inner.Write((byte)(episode != null ? 1 : 0));
                SaveInput.WriteCount(inner, (uint)ordered.Count);
                foreach (var one in ordered)
                    SaveInput.WriteText(inner, one.Id);
            });
            foreach (var one in ordered)
                Block(to, inner =>
                {
                    inner.Write(one.Sim.Seed);
                    inner.Write(one.Sim.Office.LayoutMark);
                    SaveInput.WriteCount(inner, (uint)one.Sim.Agents.Count);
                    foreach (var agent in one.Sim.Agents)
                        SaveInput.WriteText(inner, agent.Id);
                    inner.Write(SaveWriter.Write(one.Sim, one == ordered[0] ? episode : null));
                });
            return stream.ToArray();
        }

        /// <summary>False in the middle of a step, where half of it has happened and half has not.</summary>
        public static bool MayWrite(IReadOnlyList<PlayedPlace> places, Episode episode = null)
        {
            foreach (var one in places)
                if (one.Sim.IsStepping)
                    return false;
            return episode == null || !episode.IsStepping;
        }

        static void Block(BinaryWriter to, Action<BinaryWriter> write)
        {
            var stream = new MemoryStream();
            write(new BinaryWriter(stream));
            byte[] bytes = stream.ToArray();
            to.Write(bytes.Length);
            to.Write(Hash(bytes, 0, bytes.Length));
            to.Write(bytes);
        }

        static byte[] Hash(byte[] bytes, int from, int count)
        {
            using (var sha = SHA256.Create())
                return sha.ComputeHash(bytes, from, count);
        }

        static int FrontCheck(byte[] front) => BitConverter.ToInt32(Hash(front, 0, FrontBytes - 4), 0);

        // --- Reading ---

        /// <summary>What to say about a save, without building anything. Throws what <see cref="Read"/> throws, except for what is wrong in a place or after the last one.</summary>
        public static SavedInfo Peek(byte[] bytes)
        {
            var header = Guarded(() => ReadHeader(bytes));
            return new SavedInfo
            {
                Place = header.Places[0],
                Day = header.Minutes / 1440 + 1,
                Time = $"{header.Minutes / 60 % 24:00}:{header.Minutes % 60:00}",
                HasEpisode = header.HasEpisode,
            };
        }

        /// <summary>
        /// The game, ready to go on. It throws a <see cref="SaveException"/> and nothing else. What
        /// shows the game has to be listening before the first step: some lines are only
        /// drawn when there is somebody to hear them.
        /// </summary>
        /// <param name="load">Where set data comes from. Null: the game's own.</param>
        public static SavedGame Read(byte[] save, Func<string, PlayableSetDefinition> load = null)
        {
            load ??= PlayableSetDefinition.Load;
            var header = Guarded(() => ReadHeader(save));
            var places = new List<PlayedPlace>();
            var fresh = new List<string>();
            var damaged = new List<string>();
            Episode episode = null;
            bool ends = false; // where the last one ends is known, whether or not it could be read
            for (int i = 0; i < header.Places.Count; i++)
            {
                string id = header.Places[i];
                ends = false;
                try
                {
                    var (bytes, hash) = Guarded(() => ReadBytes(header.Input));
                    ends = true;
                    var block = Guarded(() => Checked(bytes, hash, id));
                    Episode running = null;
                    places.Add(new PlayedPlace(id, Guarded(() => ReadPlace(block, id, load, i == 0 && header.HasEpisode, out running))));
                    if (i == 0)
                        episode = running;
                }
                catch (SaveException error) when (i > 0)
                {
                    fresh.Add(id); // not where the player is: it costs that place, and not the game
                    if (error.Problem == SaveProblem.Damaged)
                        damaged.Add(id);
                }
            }
            if (ends && header.Input.Left > 0)
                throw SaveInput.Damaged("there is more after the last place");
            return new SavedGame { Place = header.Places[0], RunSeed = header.RunSeed, Places = places, Episode = episode, StartFresh = fresh, DamagedPlaces = damaged };
        }

        // Whatever goes wrong in there, the file was not right.
        static T Guarded<T>(Func<T> read)
        {
            try
            {
                return read();
            }
            catch (Exception error) when (!(error is SaveException))
            {
                throw new SaveException(SaveProblem.Damaged, "it cannot be read: " + error.Message, error);
            }
        }

        sealed class Header
        {
            public SaveInput Input;
            public int RunSeed, Minutes;
            public bool HasEpisode;
            public readonly List<string> Places = new List<string>();
        }

        static Header ReadHeader(byte[] bytes)
        {
            if (bytes == null || bytes.Length < FrontBytes || bytes.Length > MostBytes)
                throw SaveInput.Damaged("it is no size for a save");
            var input = new SaveInput(bytes, 0, bytes.Length);
            byte[] front = input.Bytes(Magic.Length);
            for (int i = 0; i < Magic.Length; i++)
                if (front[i] != Magic[i])
                    throw SaveInput.Damaged("it is not a save");
            int format = input.Int();
            if (input.Int() != FrontCheck(bytes))
                throw SaveInput.Damaged("its first bytes are wrong");
            if (format > Format)
                throw new SaveException(SaveProblem.Newer, $"format {format}, and this is {Format}");
            if (format < 1)
                throw SaveInput.Damaged("there never was such a format");

            var block = ReadBlock(input, "the front");
            var header = new Header { Input = input };
            string place = block.Text();
            header.RunSeed = block.Int();
            header.Minutes = block.Int();
            header.HasEpisode = block.Byte() != 0;
            int count = block.Count();
            if (count < 1 || count > MostPlaces || header.Minutes < 0)
                throw SaveInput.Damaged("its front cannot be right");
            for (int i = 0; i < count; i++)
            {
                string id = block.Text();
                if (header.Places.Contains(id))
                    throw SaveInput.Damaged($"{id} is in it twice");
                header.Places.Add(id);
            }
            if (header.Places[0] != place)
                throw SaveInput.Damaged("its front cannot be right");
            if (block.Left > 0)
                throw SaveInput.Damaged("there is more in its front than there should be");
            return header;
        }

        static SaveInput ReadBlock(SaveInput input, string what)
        {
            var (bytes, hash) = ReadBytes(input);
            return Checked(bytes, hash, what);
        }

        static (byte[] bytes, byte[] hash) ReadBytes(SaveInput input)
        {
            int count = input.Int();
            byte[] hash = input.Bytes(HashBytes);
            return (input.Bytes(count), hash);
        }

        static SaveInput Checked(byte[] bytes, byte[] hash, string what)
        {
            byte[] now = Hash(bytes, 0, bytes.Length);
            for (int i = 0; i < HashBytes; i++)
                if (hash[i] != now[i])
                    throw SaveInput.Damaged($"{what} is not what was written");
            return new SaveInput(bytes, 0, bytes.Length);
        }

        static Simulation ReadPlace(SaveInput input, string id, Func<string, PlayableSetDefinition> load, bool hasEpisode, out Episode episode)
        {
            int seed = input.Int();
            int layout = input.Int();
            var cast = new string[input.Count()];
            for (int i = 0; i < cast.Length; i++)
                cast[i] = input.Text();
            var sim = Build(id, seed, cast, load);
            episode = hasEpisode ? new Episode(sim) : null;
            SaveReader.Read(input, sim, episode, sim.Office.LayoutMark == layout);
            return sim;
        }

        // The place as it is when it opens, with the same people in the same order.
        static Simulation Build(string id, int seed, string[] cast, Func<string, PlayableSetDefinition> load)
        {
            SaveException Gone(string what) => new SaveException(SaveProblem.Older, what);
            if (id == TestOffice)
            {
                var office = new Simulation(seed);
                if (office.Agents.Count != cast.Length)
                    throw Gone("the cast is another one");
                for (int i = 0; i < cast.Length; i++)
                    if (office.Agents[i].Id != cast[i])
                        throw Gone("the cast is another one");
                return office;
            }
            var set = load(id) ?? throw Gone($"there is no {id} any more");
            if (set.spawns.Length != cast.Length)
                throw Gone("the cast is another one");
            var written = set.spawns;
            set.spawns = Array.ConvertAll(cast, who => Array.Find(written, spawn => spawn.id == who) ?? throw Gone($"{who} is gone"));
            try
            {
                return PlayableSetBuilder.CreateSimulation(set, seed);
            }
            finally
            {
                set.spawns = written; // it may be shared
            }
        }
    }
}
