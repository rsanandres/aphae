using System;
using System.IO;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Where the save is. The player's own folder is only for a game the player
    /// started. The build's check modes, starts that skip the title and the
    /// Editor each have another one, and a test has none until it names one, so
    /// none of them can ever read, write or move a player's save.
    /// </summary>
    public static class SaveFolder
    {
        /// <summary>--save-folder [folder]: keep the save there.</summary>
        public const string Flag = "--save-folder";

        /// <summary>For tests: the folder to use, or "" to save nothing at all. Null is the game as it is.</summary>
        public static string ForTests;

        /// <summary>For tests: whether this is a check. Null is the game as it is.</summary>
        public static bool? CheckForTests;

        /// <summary>
        /// This start is a check, which is to go the same way however often it has run in
        /// its folder. So the game does not look for the save of the last time.
        /// </summary>
        public static bool IsCheck => CheckForTests ?? IsCheckWith(Environment.GetCommandLineArgs());

        // A folder that somebody named is looked at. Nothing in it may be written over unseen.
        public static bool IsCheckWith(string[] args) =>
            After(args, Flag, 1) == null && (Has(args, EpisodeSelfPlay.Flag) || Has(args, SmokeTest.Flag) || Has(args, SmokeTest.BuildCheckFlag));

        /// <summary>The folder, or null when nothing is to be saved.</summary>
        public static string Path
        {
            get
            {
                if (ForTests != null)
                    return ForTests.Length == 0 ? null : ForTests;
                return For(Environment.GetCommandLineArgs(), Application.isEditor, Application.persistentDataPath, Application.temporaryCachePath,
                    System.IO.Path.Combine(Application.dataPath, "..", "Library"));
            }
        }

        /// <param name="own">The player's.</param>
        public static string For(string[] args, bool isEditor, string own, string temporary, string library)
        {
            string asked = After(args, Flag, 1);
            if (asked != null)
                return asked;
            // Each of these plays by itself, or is for a quick look at something.
            if (Has(args, EpisodeSelfPlay.Flag))
                return Inside(After(args, EpisodeSelfPlay.Flag, 2) ?? temporary);
            foreach (string flag in new[] { SaveSelfCheck.Flag, SmokeTest.Flag, SmokeTest.BuildCheckFlag })
                if (Has(args, flag))
                    return Inside(After(args, flag, 1) ?? temporary);
            if (Has(args, "--skip-title") || Has(args, "--episode"))
                return Inside(temporary);
            return isEditor ? Inside(library) : own;
        }

        static string Inside(string folder) => System.IO.Path.Combine(folder, "aphae-saves");

        static bool Has(string[] args, string flag) => Array.IndexOf(args, flag) >= 0;

        static string After(string[] args, string flag, int places)
        {
            int at = Array.IndexOf(args, flag);
            return at >= 0 && at + places < args.Length && !args[at + places].StartsWith("-", StringComparison.Ordinal) ? args[at + places] : null;
        }
    }
}
