using System;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// The numbers of an episode, from Resources/Data/episode.json: which set
    /// it opens in, when things happen, what each choice does and how likely
    /// each reaction is. The words are in episode_lines.json.
    /// </summary>
    [Serializable]
    public sealed class EpisodeData
    {
        /// <summary>Sending someone to the booth when nobody goes by themselves.</summary>
        [Serializable]
        public sealed class Call
        {
            /// <summary>From when to send someone if there is no tape yet.</summary>
            public string first = "10:30";
            /// <summary>From when to send someone if every tape there is has got out.</summary>
            public string second = "13:40";
            /// <summary>Until then, whoever agreed to a seat in a producer's move is let get there first.</summary>
            public string leaveSeated = "14:30";
            /// <summary>The choice waits until then, at the latest, for a tape.</summary>
            public string latest = "20:00";
            /// <summary>How long past the time of the choice, or past the latest, someone already confessing is waited for.</summary>
            public float grace = 15f;
            public float retryMinutes = 4f;
        }

        /// <summary>How a person takes a side over a tape that was played.</summary>
        [Serializable]
        public sealed class Sides
        {
            public float kindBase, kindPerAgreeableness, kindPerFeeling, kindPerAffinity;
            public float kindLeast, kindMost;
            public float kindBothWays, kindTrust;
            public float unkindToOwner, unkindToThem, unkindTrust;
            public float producerTrust;
            /// <summary>From this chance up the card says they would probably be kind, and below one minus this that they probably would not.</summary>
            public float probably = 0.6f;
        }

        [Serializable]
        public sealed class Bury
        {
            public float producerTrust;
            /// <summary>How likely the gap is noticed and asked about: at a trust of 50, and for each 50 points less.</summary>
            public float askChance, askPerDistrust;
            /// <summary>From this chance up the card says they would probably ask, and below it that they might.</summary>
            public float probably = 0.5f;
            public float askToOwner, askProducerTrust;
            public float tellAfter, askAfter, until;
        }

        /// <summary>How likely one of the three answers to a warning is, before the three are weighed against each other.</summary>
        [Serializable]
        public sealed class Weight
        {
            public float start, perNeuroticism, perProducerTrust, someoneKnows, nobodyKnows;
        }

        [Serializable]
        public sealed class Warn
        {
            public Weight tell, blame, quiet;
            public float tellTrust, blameTrust, quietTrust;
            public float blameBothWays, blameTrustBetween;
            public float firstTalkAfter, talkGap, talksUntil, quietMinutes;
            public int tellTries = 4;
            /// <summary>An answer this likely is "probably"; one at least this much is a "might"; less is not mentioned.</summary>
            public float probably = 0.5f, might = 0.25f;
        }

        /// <summary>
        /// What a memory left by one of the producer's moves counts for,
        /// for each point of strength it still has, on top of what any memory does.
        /// </summary>
        [Serializable]
        public sealed class Moves
        {
            /// <summary>On the chance of being kind about the tape, of asking about the gap, and on the weight of blaming someone.</summary>
            public float perKind, perAsk, perBlame;
            /// <summary>In points of trust, when the owner picks who to tell or to blame, and when it comes to who would ask.</summary>
            public float perTrust;
            /// <summary>The card mentions a move that shifts someone's chance of being kind by this much.</summary>
            public float mention = 0.15f;
        }

        /// <summary>One more scene about a tape that was buried, or after someone went quiet, if there is a true one.</summary>
        [Serializable]
        public sealed class Evening
        {
            public string from = "20:15", until = "21:45";
        }

        /// <summary>How the secret on the tape goes round, and what it does when the owner finds out who did it. See <see cref="EpisodeSpread"/>.</summary>
        [Serializable]
        public sealed class Spread
        {
            /// <summary>How likely someone who knows is to pass it on at the end of a talk, if nothing about them or the owner says otherwise.</summary>
            public float chance;
            /// <summary>What that is multiplied by: one, and these for each point away from the middle, or of feeling about the owner.</summary>
            public float perAgreeableness, perNeuroticism, perFeeling, perMove;
            public float leastUrge = 0.15f, mostUrge = 2.5f, most = 0.9f;
            /// <summary>Nobody tells someone they trust no more than the first. From the second up trust makes no more difference.</summary>
            public float leastTrust = 20f, fullTrust = 60f;
            /// <summary>And what it is multiplied by once the choice is made.</summary>
            public float afterBury, afterWarn, afterBlame, whileQuiet;
            /// <summary>From this chance up, in one talk with the person they would most likely tell, the card says someone might.</summary>
            public float might = 0.2f;
            /// <summary>How likely someone who has it from a third person is to say so when they talk to the owner.</summary>
            public float letsOn;
            /// <summary>And to go to the owner about it, if nobody else has let it out.</summary>
            public float ownsUp;
            /// <summary>Minutes until they go: with it out, and without; and until the owner goes to whoever it was.</summary>
            public float heardAfter, ownsUpAfter, confrontAfter;
            public int tries = 12;
            /// <summary>What the owner thinks of the one who passed it on, and that one of themselves.</summary>
            public float toTeller, tellerTrust, ashamed;
        }

        /// <summary>What the same three options do to a secret that was already out.</summary>
        [Serializable]
        public sealed class Known
        {
            public Sides air;
            public float buryTrust, talkStrength;
            public int warnTalks = 2;
        }


        /// <summary>What keeps the day from going quiet. See <see cref="EpisodePace"/>.</summary>
        [Serializable]
        public sealed class Pace
        {
            /// <summary>From when. The morning has enough talk in it, and who goes to the booth first is settled there.</summary>
            public string from = "11:00";
            /// <summary>Someone who has finished what they were doing decides what is next after this long.</summary>
            public float idleMinutes = 1f;
            /// <summary>And takes a stroll no more often than this.</summary>
            public float strollMinutes = 10f;
            /// <summary>Nobody stops someone with a need below this for a chat.</summary>
            public float leaveBelow = 60f;
            /// <summary>A memory weaker than this is not worth telling, and no kind of story is told more often than that.</summary>
            public float newsStrength = 1.5f;
            public int newsTimes = 2;
        }

        public string set = "studio";
        public string choice = "15:00", end = "22:00";
        public Call call = new Call();
        public Pace pace = new Pace();
        public Sides air = new Sides();
        public Bury bury = new Bury();
        public Warn warn = new Warn();
        public Known known = new Known();
        public Moves moves = new Moves();
        public Spread spread = new Spread();
        public Evening evening = new Evening();
        /// <summary>One point of trust counts this much next to a memory's strength when the ending is read.</summary>
        public float trustWeight = 0.2f;
        /// <summary>Trust in the producer has to move this much since the morning to be called a change.</summary>
        public float feelChange = 4f;

        // A long route out of the pool or a two-player game can keep a caller
        // busy. Give the cast time to finish before the ordinary Studio call.
        internal static EpisodeData ForSet(string id)
        {
            var data = Load();
            if (!string.IsNullOrEmpty(id)) data.set = id;
            switch (id)
            {
                case "velvet": data.call.first = "10:15"; break;
                case "arcade": data.call.first = "10:10"; break;
                case "pool": data.call.first = "10:00"; break;
                case "story_room": data.call.first = "10:20"; break;
            }
            return data;
        }

        public static EpisodeData Load()
        {
            var asset = Resources.Load<TextAsset>("Data/episode");
            return (asset != null ? JsonUtility.FromJson<EpisodeData>(asset.text) : null) ?? new EpisodeData();
        }

        /// <summary>"15:00" as minutes after midnight.</summary>
        public static float Minutes(string time)
        {
            var parts = time.Split(':');
            return int.Parse(parts[0]) * 60 + int.Parse(parts[1]);
        }

        /// <summary>Game minutes as a time of day.</summary>
        public static string Time(float minutes) => $"{(int)(minutes / 60f) % 24:00}:{(int)minutes % 60:00}";
    }
}
