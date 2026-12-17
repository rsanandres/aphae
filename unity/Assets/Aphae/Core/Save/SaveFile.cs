using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace Aphae.Core
{
    /// <summary>What was in the folder when the game looked.</summary>
    public enum SaveFound
    {
        None,
        Good,
        /// <summary>The last save was damaged or gone, and the one before it is good.</summary>
        OneBefore,
        /// <summary>An older version wrote the last save, and the one before it is good.</summary>
        OneBeforeOlder,
        /// <summary>A newer version wrote the last save, and the one before it is good.</summary>
        OneBeforeNewer,
        Damaged,
        Older,
        Newer,
    }

    /// <summary>
    /// The player's save in its folder. A new one is written next to the old
    /// one, put on the disk, and only then takes its place, so that a game that
    /// is killed at any moment leaves a whole save behind. The one before is
    /// kept as a backup. A save that could not be read is never written over
    /// and never deleted: it gets another name, with the date, before the next
    /// one takes its place.
    ///
    /// Two copies of the game may be open. Each writes its new save under a name
    /// of its own, and looks, right before it puts it in place, whether the last
    /// one is still the one it knows. If it is not, the other copy's save stays.
    /// </summary>
    public sealed class SaveFile
    {
        public const string Name = "game.save", BackupName = "game.before.save";
        const string NewNames = "game.new*.save";
        // Putting a save in place takes far less than this. A new one that has been lying there longer was left behind.
        const int SwapMilliseconds = 1000;
        static readonly TimeSpan LeftBehind = TimeSpan.FromMinutes(1);

        public string Folder { get; }
        /// <summary>What the next save is called until it takes its place. No other copy of the game uses it.</summary>
        public string NewName { get; } = $"game.new.{Guid.NewGuid().ToString("N").Substring(0, 12)}.save";
        public SaveFound Found { get; private set; }
        /// <summary>The game that was found, ready to go on, or null.</summary>
        public SavedGame Game { get; private set; }

        /// <summary>
        /// The next <see cref="Write"/> gives a file the player may still want another name.
        /// So a game is not written before the player has really gone on with it.
        /// </summary>
        public bool PutsAside => _setAside.Exists(one => one.file == Name || Found != SaveFound.Good);

        readonly Func<string, PlayableSetDefinition> _load;
        // What must not be written over, and what its new name says is wrong with it.
        readonly List<(string file, string what)> _setAside = new List<(string, string)>();
        // The content of the last save as this game read or wrote it, or null for no file. Not to be
        // trusted when it could not be read.
        string _mark;
        bool _marked;
        string _tried; // what a write that threw may have put there all the same

        /// <param name="load">Where set data comes from. Null: the game's own.</param>
        public SaveFile(string folder, Func<string, PlayableSetDefinition> load = null)
        {
            Folder = folder;
            _load = load;
        }

        string At(string name) => Path.Combine(Folder, name);

        /// <summary>Look for a save. Nothing that is wrong with one makes this throw.</summary>
        public void Look()
        {
            _setAside.Clear();
            Found = TryRead(Name, out var game);
            if (Found == SaveFound.None && Finish())
                Found = TryRead(Name, out game);
            if (Found == SaveFound.Good)
            {
                if (game.StartFresh.Count > 0)
                    _setAside.Add((Name, WordForPlaces(game))); // what is left of that place is in there
                // Nothing goes on from this one, but the next save would take its place.
                var before = TryRead(BackupName, out _);
                if (before != SaveFound.Good && before != SaveFound.None)
                    _setAside.Add((BackupName, Word(before)));
            }
            else
            {
                if (Found != SaveFound.None)
                    _setAside.Add((Name, Word(Found)));
                var before = TryRead(BackupName, out var backup);
                if (before == SaveFound.Good)
                {
                    Found = Found == SaveFound.Newer ? SaveFound.OneBeforeNewer : Found == SaveFound.Older ? SaveFound.OneBeforeOlder : SaveFound.OneBefore;
                    game = backup;
                    if (game.StartFresh.Count > 0)
                        _setAside.Add((BackupName, WordForPlaces(game)));
                }
                else if (before != SaveFound.None)
                {
                    _setAside.Add((BackupName, Word(before)));
                    if (Found == SaveFound.None || Found == SaveFound.Damaged)
                        Found = before;
                }
            }
            Game = game;
        }

        /// <summary>Remember what is there without opening it as a game: for one that starts as if there were none.</summary>
        public void LookPast()
        {
            try
            {
                _mark = MarkOf(Name);
                _marked = true;
            }
            catch (Exception)
            {
                _marked = false;
            }
        }

        static string WordForPlaces(SavedGame game) => game.DamagedPlaces.Count > 0 ? "damaged" : "older";

        static string Word(SaveFound found) => found.ToString().ToLowerInvariant();

        // The old one is gone and the new one has not come: a game was killed between the two, whichever
        // it was, or another copy is between them right now. True when there is something to read again.
        bool Finish()
        {
            try
            {
                string left = new DirectoryInfo(Folder).GetFiles(NewNames).OrderByDescending(file => file.LastWriteTimeUtc)
                    .Where(file => !File.Exists(At(BackupName)) || file.LastWriteTimeUtc >= File.GetLastWriteTimeUtc(At(BackupName))) // or it is from some earlier day
                    .Select(file => file.Name).FirstOrDefault(name => TryRead(name, out _) == SaveFound.Good);
                if (left == null)
                    return false;
                var age = DateTime.UtcNow - File.GetLastWriteTimeUtc(At(left));
                if (age < TimeSpan.FromMilliseconds(SwapMilliseconds))
                    for (int waited = 0; waited < SwapMilliseconds; waited += 50)
                    {
                        Thread.Sleep(50);
                        if (File.Exists(At(Name)))
                            return true;
                    }
                if (TryRead(left, out _) != SaveFound.Good)
                    return File.Exists(At(Name));
                File.Move(At(left), At(Name));
                return true;
            }
            catch (Exception)
            {
                return File.Exists(At(Name)); // the other copy was faster, or there is no folder
            }
        }

        // Null if it is not there. It throws when that cannot be told, or when it cannot be opened.
        FileStream Open(string name)
        {
            try
            {
                return new FileStream(At(name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
        }

        // Tells one content from another. One that is too long for a save goes by its length: the game
        // never writes one, so it only has to be told from a save, and reading it would take long.
        static string Mark(Stream stream)
        {
            if (stream.Length > SavedGame.MostBytes)
                return "long" + stream.Length.ToString(CultureInfo.InvariantCulture);
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(stream).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        string MarkOf(string name)
        {
            using (var stream = Open(name))
                return stream == null ? null : Mark(stream);
        }

        SaveFound TryRead(string name, out SavedGame game)
        {
            game = null;
            if (name == Name)
                _marked = false;
            try
            {
                byte[] bytes = null;
                using (var stream = Open(name))
                {
                    bool fits = stream != null && stream.Length <= SavedGame.MostBytes;
                    if (fits)
                    {
                        var copy = new MemoryStream();
                        stream.CopyTo(copy);
                        bytes = copy.ToArray();
                    }
                    if (name == Name)
                    {
                        _mark = stream == null ? null : Mark(fits ? new MemoryStream(bytes) : (Stream)stream);
                        _marked = true;
                    }
                    if (stream == null)
                        return SaveFound.None;
                    if (!fits)
                        return SaveFound.Damaged;
                }
                game = SavedGame.Read(bytes, _load);
                return SaveFound.Good;
            }
            catch (SaveException error)
            {
                return error.Problem == SaveProblem.Newer ? SaveFound.Newer : error.Problem == SaveProblem.Older ? SaveFound.Older : SaveFound.Damaged;
            }
            catch (Exception)
            {
                return SaveFound.Damaged; // it is there, and cannot be opened
            }
        }

        /// <summary>
        /// Put a save in place of the last one. It throws what the disk throws, when
        /// it is full or locked, and the last one is then still there. It throws a
        /// <see cref="SaveTakenException"/> when another copy of the game has written the last
        /// one, which then stays. Not for two threads at once.
        /// </summary>
        public void Write(byte[] save)
        {
            Directory.CreateDirectory(Folder);
            try
            {
                using (var stream = new FileStream(At(NewName), FileMode.Create, FileAccess.Write))
                {
                    stream.Write(save, 0, save.Length);
                    stream.Flush(flushToDisk: true);
                }
            }
            catch (Exception)
            {
                Remove(NewName); // half a save is of no use, and the disk may be full
                throw;
            }
            string mark = Mark(new MemoryStream(save));
            // From here to the swap as little as possible: what another copy writes in between is not seen.
            if (IsTaken())
            {
                Remove(NewName);
                throw new SaveTakenException();
            }
            _tried = mark;
            try
            {
                while (_setAside.Count > 0)
                {
                    var (file, what) = _setAside[0];
                    if (File.Exists(At(file)))
                        File.Move(At(file), NameFor(what));
                    if (file == Name)
                        _mark = null;
                    _setAside.RemoveAt(0);
                }
                if (File.Exists(At(Name)))
                    File.Replace(At(NewName), At(Name), At(BackupName), ignoreMetadataErrors: true);
                else
                    File.Move(At(NewName), At(Name));
            }
            catch (Exception)
            {
                // The disk, or another copy that came in between.
                if (!IsTaken())
                    throw;
                Remove(NewName);
                throw new SaveTakenException();
            }
            _mark = mark;
            _marked = true;
            _tried = null;
            RemoveWhatWasLeftBehind();
        }

        // Whether the last save is one that this game has neither read nor written.
        bool IsTaken()
        {
            for (int look = 0; _marked; look++)
            {
                string now = MarkOf(Name);
                if (now != null && now == _tried)
                    _mark = now; // it got there after all
                if (now == _mark)
                    return false;
                if (now != null)
                    return true;
                // Gone. Either another copy is putting its own there right now, or the player has cleared the folder.
                if (look == 5)
                    return false;
                Thread.Sleep(20);
            }
            return false;
        }

        void Remove(string name)
        {
            try
            {
                File.Delete(At(name));
            }
            catch (Exception)
            {
                // the next save that gets through sees to it
            }
        }

        // New ones of games that were killed. They never became a save, and there is a later one now.
        void RemoveWhatWasLeftBehind()
        {
            try
            {
                foreach (var file in new DirectoryInfo(Folder).GetFiles(NewNames))
                    if (DateTime.UtcNow - file.LastWriteTimeUtc > LeftBehind)
                        Remove(file.Name);
            }
            catch (Exception)
            {
                // the save is written, and that is what counts
            }
        }

        // "game 2026-12-16 14-05-33 damaged.save", and a number if there is one of that name.
        string NameFor(string what)
        {
            string name = $"game {DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture)} {what}";
            string path = At(name + ".save");
            for (int i = 2; File.Exists(path); i++)
                path = At($"{name} {i}.save");
            return path;
        }
    }
}
