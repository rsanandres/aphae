using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Aphae.Core
{
    /// <summary>Everything the player ever reads about saves.</summary>
    public static class SaveLines
    {
        public const string Continue = "Continue";
        public const string Replaces = "A new game replaces the one you left.";
        public const string OneBefore = "The last save was damaged. This is the one before it.";
        public const string OneBeforeOlder = "Your last save is from an older version. The file is kept, and this is the one before it.";
        public const string OneBeforeNewer = "Your last save is from a newer version. The file is kept, and this is the one before it.";
        public const string Damaged = "Your save can't be read. The file is kept, and you can start a new game.";
        public const string Older = "Your save is from an older version and won't open in this one. The file is kept.";
        public const string Newer = "Your save is from a newer version. Update the game to go on with it.";
        public const string CannotWrite = "The game can't save right now. It will keep trying.";
        public const string OpenTwice = "Aphae is open twice, so this one has stopped saving.";
        public const string Stopped = "Something went wrong, so the game stopped saving. Your last save is kept. Restart the game to carry on from it.";
        public const string StoppedWithNone = "Something went wrong, so the game can't save. Restart it to start over.";

        /// <summary>"Day 1, 14:05, the Studio".</summary>
        public static string Left(SavedGame game) =>
            $"Day {game.Sim.Clock.Day}, {game.Sim.Clock.TimeString}, {Place(game.Place)}";

        /// <summary>What the title says about what was found: one line per problem, or none.</summary>
        public static IReadOnlyList<string> About(SaveFound found, SavedGame game, bool countsOnly = false)
        {
            var lines = new List<string>();
            switch (found)
            {
                case SaveFound.OneBefore: lines.Add(OneBefore); break;
                case SaveFound.OneBeforeOlder: lines.Add(OneBeforeOlder); break;
                case SaveFound.OneBeforeNewer: lines.Add(OneBeforeNewer); break;
                case SaveFound.Damaged: lines.Add(Damaged); break;
                case SaveFound.Older: lines.Add(Older); break;
                case SaveFound.Newer: lines.Add(Newer); break;
            }
            if (game != null)
            {
                // Leave room for the backup warning above both reasons for starting fresh.
                AddPlaces(lines, game.StartFresh.Except(game.DamagedPlaces), false, countsOnly);
                AddPlaces(lines, game.DamagedPlaces, true, countsOnly);
            }
            return lines;
        }

        static void AddPlaces(List<string> lines, IEnumerable<string> places, bool damaged, bool countsOnly)
        {
            var names = places.Select(Place).ToArray();
            if (names.Length == 0)
                return;
            if (names.Length == 1)
            {
                lines.Add(Sentence(names[0]) + (damaged ? " couldn't be read from your save, so it starts fresh." : " has changed since your save, so it starts fresh."));
                return;
            }

            string subject = countsOnly ? $"{names.Length} places"
                : Sentence(string.Join(", ", names.Take(names.Length - 1)) + " and " + names.Last());
            lines.Add(subject + (damaged ? " couldn't be read and will start fresh." : " have changed and will start fresh."));
        }

        static string Sentence(string words) => char.ToUpperInvariant(words[0]) + words.Substring(1);

        // The way one would say it. A bar with a name of its own has no "the".
        static string Place(string id)
        {
            if (id == SavedGame.TestOffice)
                return "the Office";
            string name = null;
            try
            {
                name = PlayableSetDefinition.Load(id)?.displayName;
            }
            catch (Exception)
            {
                // a place of another version
            }
            if (string.IsNullOrEmpty(name))
                name = ReadableId(id);
            return id == "velvet" ? name : "the " + name;
        }

        // A set that is gone has only its id left, and that comes out of a file.
        static string ReadableId(string id)
        {
            var name = new StringBuilder();
            foreach (char letter in id)
                if (name.Length < 24 && (char.IsLetterOrDigit(letter) || letter == '_'))
                    name.Append(letter == '_' ? ' ' : letter);
            return name.Length == 0 ? "place" : Sentence(name.ToString());
        }
    }
}
