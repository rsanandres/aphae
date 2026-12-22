using System;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// The numbers for cutting an episode, from Resources/Data/cut.json: the
    /// kinds of moment, what is offered, what each audience likes and what the
    /// cast makes of it the next morning. The words are in episode_lines.json.
    /// </summary>
    [Serializable]
    public sealed class CutData
    {
        /// <summary>One kind of moment. The words for it are under "cut_clip_" and its id.</summary>
        [Serializable]
        public sealed class Kind
        {
            public string id;
            /// <summary>What it says on the moment: secret, gossip, row, kind, laugh or show.</summary>
            public string tag;
            /// <summary>What there is in it for an audience, 0 to 3.</summary>
            public float warm, trouble, secret, fun;
            /// <summary>How much it is worth offering.</summary>
            public float interest;
            /// <summary>It was said in the booth, so whoever said it minds.</summary>
            public bool booth;
            /// <summary>Whoever speaks is seen at their worst.</summary>
            public bool worst;
            /// <summary>It is about somebody who was not there, and who hears it when the cast watches.</summary>
            public bool heardBad, heardGood;
            /// <summary>The secret on the tape is told in it, or whoever speaks knows it and shows that. Once the cast has seen that, it is out.</summary>
            public bool carries;
        }

        /// <summary>What an audience likes. The place in the cut multiplies what a moment is worth to them.</summary>
        [Serializable]
        public sealed class Audience
        {
            public string id;
            public float warm, trouble, secret, fun;
            public float opening, middle, ending;
            /// <summary>The same person in all three, nobody in common from one to the next, and two of a kind.</summary>
            public float thread, jumps, repeat, request, scoop;
            /// <summary>Trouble for somebody, and later somebody being kind to them. A secret, and later what came of it.</summary>
            public float afterRow, payoff;

            public float Place(int place) => place == 0 ? opening : place == 1 ? middle : ending;
            public float Taste(Kind kind) => kind.warm * warm + kind.trouble * trouble + kind.secret * secret + kind.fun * fun;
        }

        /// <summary>The least score that gets a letter. Best first.</summary>
        [Serializable]
        public sealed class Letter
        {
            public string letter;
            public float blankets, keyholes;

            public float From(string audience) => audience == "blankets" ? blankets : keyholes;
        }

        /// <summary>What the cast makes of it.</summary>
        [Serializable]
        public sealed class Mind
        {
            /// <summary>How a memory of it feels, for somebody at their worst and for somebody whose words from the booth were used.</summary>
            public float worst, booth;
            /// <summary>And how much trust in the producer each of those costs.</summary>
            public float worstTrust, boothTrust;
            /// <summary>Hearing what somebody said about you, and seeing who passed on your secret.</summary>
            public float heardBad, heardGood, leaked;
        }

        public int least = 6, most = 9;
        /// <summary>Past the least, a moment is offered only if it is worth this much next to the ones already there.</summary>
        public float enough;
        /// <summary>What one more of the same kind, tag, person or line is worth less.</summary>
        public float againKind, againTag, againPerson, againLine;
        /// <summary>How much the seed moves what a moment is worth, so that two days alike do not offer the same.</summary>
        public float jitter;
        /// <summary>At least so many warm ones, and so many with trouble or a secret in them, if the day had them.</summary>
        public int leastWarm, leastRough;
        public Kind[] kinds = new Kind[0];
        public Audience[] audiences = new Audience[0];
        public Letter[] letters = new Letter[0];
        /// <summary>A reason that moved the score by less is not worth a third comment.</summary>
        public float worth;
        /// <summary>What a moment is worth to an audience when it does its job. What it falls short of that has held the grade down.</summary>
        public float good;
        /// <summary>When the cast watches it, the day after.</summary>
        public string morning = "08:00";
        public Mind mind = new Mind();
        /// <summary>How the jokes among the ordinary lines begin. The game does not know by itself that a line is one.</summary>
        public string[] jokes = new string[0];
        /// <summary>How lines begin that do not stand on their own.</summary>
        public string[] unquotable = new string[0];

        public Kind Of(string id) => Array.Find(kinds, kind => kind.id == id) ?? throw new InvalidOperationException($"cut.json has no kind '{id}'");
        public Audience Watching(string id) => Array.Find(audiences, audience => audience.id == id);

        // Saved clip kinds and caption keys. These describe the action, independently of the station id.
        internal static class StillKind
        {
            public const string Piano = "piano", Duet = "duet", Hockey = "hockey", Cabinet = "cabinet", Dance = "dance";
            public const string Float = "float", Splash = "splash", Pin = "pin", Build = "build", Veto = "veto";
        }

        // The two rows of StationStills.svg, counted from one. Zero is speech.
        static readonly string[] Frames =
        {
            StillKind.Piano, StillKind.Duet, StillKind.Hockey, StillKind.Cabinet, StillKind.Dance,
            StillKind.Float, StillKind.Splash, StillKind.Pin, StillKind.Build, StillKind.Veto,
        };

        public static int StationFrame(string kind) => Array.IndexOf(Frames, kind) + 1;

        public static CutData Load()
        {
            var asset = Resources.Load<TextAsset>("Data/cut");
            return (asset != null ? JsonUtility.FromJson<CutData>(asset.text) : null) ?? new CutData();
        }

        internal static bool StartsLikeOneOf(string line, string[] starts) => Array.Exists(starts, start => line.StartsWith(start, StringComparison.Ordinal));

        /// <summary>A number that depends on the seed and the words alone. Picking by it draws from nobody's random numbers.</summary>
        internal static uint Hash(int seed, string text)
        {
            unchecked
            {
                uint hash = 2166136261u ^ ((uint)seed * 16777619u);
                foreach (char c in text)
                    hash = (hash ^ c) * 16777619u;
                hash ^= hash >> 15;
                hash *= 2246822519u;
                return hash ^ (hash >> 13);
            }
        }
    }
}
