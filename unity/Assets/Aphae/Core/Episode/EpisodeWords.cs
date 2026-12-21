using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Every line an episode shows, from Resources/Data/episode_lines.json.
    /// A line is picked by key, by its own random numbers, so editing the
    /// words never changes what happens. {owner} is a name and {owner.he} a
    /// pronoun; both come from the character data.
    /// </summary>
    public sealed class EpisodeWords
    {
#pragma warning disable 0649
        [Serializable]
        public sealed class Entry
        {
            public string key;
            public string[] say;
        }

        [Serializable]
        public sealed class Voice
        {
            public string id;
            public Entry[] lines;
        }

        [Serializable]
        internal sealed class Data
        {
            public Entry[] shared;
            public Voice[] people;
        }
#pragma warning restore 0649

        /// <summary>Whoever the file has no voice for speaks with this one.</summary>
        public const string Anyone = "*";

        static readonly Regex Slot = new Regex(@"\{(\w+)(?:\.(\w+))?\}", RegexOptions.CultureInvariant);

        readonly Data _data;
        readonly RunRandom _rng;
        readonly Dictionary<string, object> _fills = new Dictionary<string, object>();

        EpisodeWords(Data data, int seed)
        {
            _data = data;
            _rng = new RunRandom(unchecked(seed * 22695477 + 919));
            _rng.Next(); // the first sample follows the seed too closely
        }

        public static EpisodeWords Load(int seed)
        {
            var asset = Resources.Load<TextAsset>("Data/episode_lines");
            return new EpisodeWords(JsonUtility.FromJson<Data>(asset != null ? asset.text : "{}"), seed);
        }

        public IReadOnlyList<Entry> Shared => _data.shared ?? new Entry[0];
        public IReadOnlyList<Voice> People => _data.people ?? new Voice[0];

        /// <summary>What a name in braces stands for from now on: an agent, or words.</summary>
        public EpisodeWords With(string slot, object value)
        {
            _fills[slot] = value;
            return this;
        }

        public string Say(string key) => Fill(Pick(Array.Find(_data.shared ?? new Entry[0], e => e.key == key), key));

        /// <summary>The same, with the way to say it picked by its number, so nothing is drawn.</summary>
        public string Say(string key, int way)
        {
            var entry = Array.Find(_data.shared ?? new Entry[0], e => e.key == key);
            if (entry?.say == null || entry.say.Length == 0)
                throw new InvalidOperationException($"episode_lines.json has nothing for '{key}'");
            return Fill(entry.say[way % entry.say.Length]);
        }

        /// <summary>How many ways there are to say a shared line.</summary>
        public int Ways(string key) => Array.Find(_data.shared ?? new Entry[0], e => e.key == key)?.say?.Length ?? 0;

        /// <summary>Whether there is a shared line for this.</summary>
        public bool Knows(string key) => Array.Exists(_data.shared ?? new Entry[0], e => e.key == key);

        /// <summary>The same, in one person's own voice.</summary>
        public string Say(AgentSim who, string key)
        {
            var entry = Find(who.Id, key) ?? Find(Anyone, key);
            return Fill(Pick(entry, key));
        }

        internal string VoiceLine(string id, string key) => (Find(id, key) ?? Find(Anyone, key)).say[0];

        public bool Has(string id, string key) => Find(id, key) != null;

        Entry Find(string id, string key)
        {
            var voice = Array.Find(_data.people ?? new Voice[0], v => v.id == id);
            return voice?.lines == null ? null : Array.Find(voice.lines, e => e.key == key);
        }

        string Pick(Entry entry, string key)
        {
            if (entry?.say == null || entry.say.Length == 0)
                throw new InvalidOperationException($"episode_lines.json has nothing for '{key}'");
            // No draw for a line there is only one of: how often the corner of the screen asks must not change the rest.
            return entry.say.Length == 1 ? entry.say[0] : entry.say[_rng.Next(entry.say.Length)];
        }

        string Fill(string template) => Slot.Replace(template, match =>
        {
            string slot = match.Groups[1].Value;
            if (!_fills.TryGetValue(slot, out object value))
                throw new InvalidOperationException($"nothing to put in {match.Value} of \"{template}\"");
            if (value is AgentSim agent)
                return match.Groups[2].Success ? Grammar(agent, match.Groups[2].Value) : CastNames.Of(agent);
            return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        });

        /// <summary>"he", "him", "his", "himself", and the verb that goes with them. A capital gives a capital.</summary>
        public static string Grammar(AgentSim agent, string form)
        {
            string pronoun = SocialMemory.PronounOf(agent.Personality);
            int column = pronoun == "he" ? 0 : pronoun == "she" ? 1 : 2;
            string[] row;
            switch (form.ToLowerInvariant())
            {
                case "he": row = new[] { "he", "she", "they" }; break;
                case "him": row = new[] { "him", "her", "them" }; break;
                case "his": row = new[] { "his", "her", "their" }; break;
                case "himself": row = new[] { "himself", "herself", "themselves" }; break;
                case "s": row = new[] { "s", "s", "" }; break;
                case "is": row = new[] { "is", "is", "are" }; break;
                case "was": row = new[] { "was", "was", "were" }; break;
                case "has": row = new[] { "has", "has", "have" }; break;
                default: throw new InvalidOperationException($"no such word form: {form}");
            }
            string word = row[column];
            return char.IsUpper(form[0]) ? char.ToUpperInvariant(word[0]) + word.Substring(1) : word;
        }

        /// <summary>"Alice", "Alice and Dave", "Alice, Dave and Emma".</summary>
        public static string Names(IReadOnlyList<AgentSim> people)
        {
            string text = "";
            for (int i = 0; i < people.Count; i++)
                text += (i == 0 ? "" : i == people.Count - 1 ? " and " : ", ") + CastNames.Of(people[i]);
            return text;
        }
    }
}
