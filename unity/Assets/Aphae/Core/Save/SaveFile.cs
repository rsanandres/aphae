using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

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
    /// </summary>
    public sealed class SaveFile
    {
        public const string Name = "game.save", BackupName = "game.before.save", NewName = "game.new.save";

        public string Folder { get; }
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
            if (Found == SaveFound.None && TryRead(NewName, out var written) == SaveFound.Good && Finish())
            {
                // The game was killed between the old one going and the new one coming.
                Found = SaveFound.Good;
                game = written;
            }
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

        static string WordForPlaces(SavedGame game) => game.DamagedPlaces.Count > 0 ? "damaged" : "older";

        static string Word(SaveFound found) => found.ToString().ToLowerInvariant();

        // A swap that was cut short is finished now.
        bool Finish()
        {
            try
            {
                File.Move(At(NewName), At(Name));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        SaveFound TryRead(string name, out SavedGame game)
        {
            game = null;
            try
            {
                var file = new FileInfo(At(name));
                if (!file.Exists)
                    return SaveFound.None;
                if (file.Length > SavedGame.MostBytes)
                    return SaveFound.Damaged;
                game = SavedGame.Read(File.ReadAllBytes(file.FullName), _load);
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
        /// it is full or locked, and the last one is then still there. Not for two
        /// threads at once.
        /// </summary>
        public void Write(byte[] save)
        {
            Directory.CreateDirectory(Folder);
            using (var stream = new FileStream(At(NewName), FileMode.Create, FileAccess.Write))
            {
                stream.Write(save, 0, save.Length);
                stream.Flush(flushToDisk: true);
            }
            while (_setAside.Count > 0)
            {
                var (file, what) = _setAside[0];
                if (File.Exists(At(file)))
                    File.Move(At(file), NameFor(what));
                _setAside.RemoveAt(0);
            }
            if (File.Exists(At(Name)))
                File.Replace(At(NewName), At(Name), At(BackupName), ignoreMetadataErrors: true);
            else
                File.Move(At(NewName), At(Name));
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
