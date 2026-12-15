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
            /// <summary>The choice waits until then, at the latest, for a tape.</summary>
            public string latest = "20:00";
            /// <summary>How long past the time of the choice someone already confessing is waited for.</summary>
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

        /// <summary>What the same three options do to a secret that was already out.</summary>
        [Serializable]
        public sealed class Known
        {
            public Sides air;
            public float buryTrust, talkStrength;
            public int warnTalks = 2;
        }

        [Serializable]
        public sealed class StartingTrustRow
        {
            public string id;
            public float trust;
        }

        public string set = "studio";
        public string choice = "15:00", end = "22:00";
        public Call call = new Call();
        public Sides air = new Sides();
        public Bury bury = new Bury();
        public Warn warn = new Warn();
        public Known known = new Known();
        /// <summary>One point of trust counts this much next to a memory's strength when the ending is read.</summary>
        public float trustWeight = 0.2f;
        /// <summary>Trust in the producer has to move this much since the morning to be called a change.</summary>
        public float feelChange = 4f;
        /// <summary>Only for <see cref="StandInProducerDesk"/>.</summary>
        public StartingTrustRow[] standInTrust = new StartingTrustRow[0];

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
