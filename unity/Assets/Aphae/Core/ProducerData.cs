using System;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Numbers and lines for producer moves, from Resources/Data/producer.json.
    /// Chances are tuned there: at the even-odds trust, with nothing remembered,
    /// a move is about half likely to work and a quarter each to be refused or to backfire.
    /// </summary>
    [Serializable]
    public sealed class ProducerData
    {
#pragma warning disable 0649
        [Serializable]
        public sealed class Voice
        {
            public string id;
            public string seatWorks, seatRefuses, seatBackfire;
            public string rumourWorks, rumourRefuses, rumourBackfire, rumourPass;
            public string starWorks, starRefuses, starBackfire, starLeftOut;

            /// <summary>Their line for one outcome, by its name in the file. Null when there is none.</summary>
            public string Line(string key)
            {
                switch (key)
                {
                    case "seatWorks": return seatWorks;
                    case "seatRefuses": return seatRefuses;
                    case "seatBackfire": return seatBackfire;
                    case "rumourWorks": return rumourWorks;
                    case "rumourRefuses": return rumourRefuses;
                    case "rumourBackfire": return rumourBackfire;
                    case "rumourPass": return rumourPass;
                    case "starWorks": return starWorks;
                    case "starRefuses": return starRefuses;
                    case "starBackfire": return starBackfire;
                    case "starLeftOut": return starLeftOut;
                    default: return null;
                }
            }
        }

        [Serializable]
        public sealed class TrustRow
        {
            public string id;
            public float trust;
        }

        [Serializable]
        public sealed class Band
        {
            public string id;
            public float at;
            public string words;
        }

        [Serializable]
        public sealed class KeyedLine
        {
            public string id;
            public string text;
            public string own;
        }
#pragma warning restore 0649

        public int movesPerDay = 2;
        public float needFirst = 40f;
        public float recoverPerMinute = 0.00417f;
        public float evenTrust = 55f;
        public float refuseAtEven = 0.25f;
        public float backfireAtEven = 0.25f;
        public float refusePerTrustPoint = 0.005f;
        public float backfirePerTrustPoint = 0.0035f;
        public float memoryRefusePerPoint = 0.08f;
        public float memoryBackfirePerPoint = 0.05f;
        public float passOnChance = 0.45f;
        public float defaultTrust = 55f;
        public float tension = -4f;
        public float madeUp = 5f;
        public float rumour = -4f;
        public float passed = -3f;
        public float starPull = 6f;
        public float leftOut = -5f;
        public float bonded = 4f;
        public float refused = -2f;
        public float seatBackfireTrust = 16f;
        public float rumourBackfireTrust = 18f;
        public float starBackfireTrust = 10f;
        public float starBackfireOnStar = 6f;
        public string noNeighbouringSeats;
        public string noMovesLeft;
        public string waiting;
        public string waitingSeats;
        public string goingToSit;
        public string expired;
        public string cancelled;
        public string severalThings;
        public string pickOne;
        public string pickTwo;
        public string pickDifferent;
        public string heardRumour;
        public TrustRow[] startingTrust;
        public Band[] bands;
        public KeyedLine[] trustReasons;
        public KeyedLine[] memoryReasons;
        public Voice[] voices;

        static ProducerData _loaded;

        public static ProducerData Load()
        {
            if (_loaded != null)
                return _loaded;
            var asset = Resources.Load<TextAsset>("Data/producer");
            ProducerData data = null;
            if (asset != null && !string.IsNullOrEmpty(asset.text))
            {
                try
                {
                    data = JsonUtility.FromJson<ProducerData>(asset.text);
                }
                catch (ArgumentException)
                {
                    data = null;
                }
            }
            data ??= new ProducerData();
            data.bands ??= new Band[0];
            data.voices ??= new Voice[0];
            data.startingTrust ??= new TrustRow[0];
            data.trustReasons ??= new KeyedLine[0];
            data.memoryReasons ??= new KeyedLine[0];
            return _loaded = data;
        }

        public float TrustFor(string id)
        {
            var row = Array.Find(startingTrust, item => item.id == id);
            return row != null ? Mathf.Clamp(row.trust, 0f, 100f) : defaultTrust;
        }

        public Band BandFor(float refuse)
        {
            Band best = null;
            foreach (var band in bands)
            {
                if (refuse + 1e-4f < band.at)
                    continue;
                if (best == null || band.at > best.at)
                    best = band;
            }
            return best ?? new Band { id = "unlikely", at = 0f, words = "is unlikely to refuse" };
        }

        public string TrustReason(string bandId) => Text(trustReasons, bandId, "{Pronoun} is thinking about it.");

        public string MemoryReason(MemoryKind kind) => Text(memoryReasons, kind.ToString(), "{Pronoun} remembers something.");

        public string OwnReason(MemoryKind kind)
        {
            var line = Array.Find(memoryReasons, item => item.id == kind.ToString());
            return line != null && !string.IsNullOrEmpty(line.own) ? line.own : "I remember it.";
        }

        static string Text(KeyedLine[] lines, string id, string fallback)
        {
            var line = Array.Find(lines, item => item.id == id);
            return line != null && !string.IsNullOrEmpty(line.text) ? line.text : fallback;
        }

        public string Line(string id, string key)
        {
            var voice = Array.Find(voices, item => item.id == id) ?? Array.Find(voices, item => item.id == "*");
            if (voice == null)
                return "...";
            string line = voice.Line(key);
            return string.IsNullOrEmpty(line) ? "..." : line;
        }
    }
}
