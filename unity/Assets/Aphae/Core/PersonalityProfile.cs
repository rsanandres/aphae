using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Who an agent is: Big Five traits, goals, quirks and how fast their
    /// needs drain. Loaded from the same JSON files the Godot project uses
    /// (resources/personalities); port of scripts/data/personality_profile.gd.
    /// </summary>
    public sealed class PersonalityProfile
    {
        public string Id = "";
        public string Name = "Unknown";
        public string Description = "";
        public string Backstory = "";
        public string SpeechStyle = "";
        public Color Color = new Color(0.5f, 0.5f, 0.5f);

        // Big Five, each 0-1.
        public float Openness = 0.5f;
        public float Conscientiousness = 0.5f;
        public float Extraversion = 0.5f;
        public float Agreeableness = 0.5f;
        public float Neuroticism = 0.5f;

        public readonly List<string> Goals = new List<string>();
        public readonly List<string> Quirks = new List<string>();
        public readonly List<string> VoiceLines = new List<string>();

        readonly float[] _decayMultipliers = { 1f, 1f, 1f, 1f, 1f };

        /// <summary>How much faster or slower than the base rate this person's need drains.</summary>
        public float DecayMultiplier(NeedType need) => _decayMultipliers[(int)need];
        public void SetDecayMultiplier(NeedType need, float value) => _decayMultipliers[(int)need] = value;

        public static readonly string[] CastIds = { "alice", "bob", "clara", "dave", "emma" };

        /// <summary>Load one of the bundled personalities by file name, or null.</summary>
        public static PersonalityProfile Load(string id)
        {
            var asset = Resources.Load<TextAsset>("Data/personalities/" + id);
            return asset != null ? FromJson(asset.text, id) : null;
        }

        public static PersonalityProfile FromJson(string json, string id = "")
        {
            Data data;
            try
            {
                data = JsonUtility.FromJson<Data>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
            if (data == null)
                return null;

            var profile = new PersonalityProfile
            {
                Id = id,
                Name = string.IsNullOrEmpty(data.name) ? "Unknown" : data.name,
                Description = data.description ?? "",
                Backstory = data.backstory ?? "",
                SpeechStyle = data.speech_style ?? "",
            };
            // A short or missing colour array must not abort the load.
            if (data.color != null && data.color.Length >= 3)
                profile.Color = new Color(data.color[0], data.color[1], data.color[2]);
            if (data.big_five != null)
            {
                profile.Openness = data.big_five.openness;
                profile.Conscientiousness = data.big_five.conscientiousness;
                profile.Extraversion = data.big_five.extraversion;
                profile.Agreeableness = data.big_five.agreeableness;
                profile.Neuroticism = data.big_five.neuroticism;
            }
            if (data.goals != null) profile.Goals.AddRange(data.goals);
            if (data.quirks != null) profile.Quirks.AddRange(data.quirks);
            if (data.voice_lines != null) profile.VoiceLines.AddRange(data.voice_lines);
            if (data.need_decay_multipliers != null)
            {
                profile.SetDecayMultiplier(NeedType.Energy, data.need_decay_multipliers.energy);
                profile.SetDecayMultiplier(NeedType.Hunger, data.need_decay_multipliers.hunger);
                profile.SetDecayMultiplier(NeedType.Social, data.need_decay_multipliers.social);
                profile.SetDecayMultiplier(NeedType.Productivity, data.need_decay_multipliers.productivity);
            }
            return profile;
        }

        public string PersonalitySummary()
        {
            var traits = new List<string>();
            if (Openness > 0.7f) traits.Add("creative and curious");
            else if (Openness < 0.3f) traits.Add("practical and conventional");
            if (Conscientiousness > 0.7f) traits.Add("organized and disciplined");
            else if (Conscientiousness < 0.3f) traits.Add("spontaneous and flexible");
            if (Extraversion > 0.7f) traits.Add("outgoing and energetic");
            else if (Extraversion < 0.3f) traits.Add("quiet and reserved");
            if (Agreeableness > 0.7f) traits.Add("friendly and cooperative");
            else if (Agreeableness < 0.3f) traits.Add("competitive and blunt");
            if (Neuroticism > 0.7f) traits.Add("anxious and sensitive");
            else if (Neuroticism < 0.3f) traits.Add("calm and emotionally stable");
            return traits.Count > 0 ? string.Join(", ", traits) : "balanced personality";
        }

        public string Mood(Needs needs)
        {
            var moods = new List<string>();
            if (needs.Get(NeedType.Energy) < 30f) moods.Add(Neuroticism > 0.5f ? "exhausted" : "tired");
            if (needs.Get(NeedType.Hunger) < 30f) moods.Add(Neuroticism > 0.5f ? "starving" : "hungry");
            if (needs.Get(NeedType.Social) < 30f) moods.Add(Extraversion > 0.5f ? "lonely" : "withdrawn");
            if (needs.Get(NeedType.Productivity) < 30f) moods.Add(Conscientiousness > 0.5f ? "guilty about slacking" : "unproductive");
            if (moods.Count == 0) moods.Add(Agreeableness > 0.5f ? "content" : "fine");
            return string.Join(", ", moods);
        }

        // The JSON shape, field for field (JsonUtility matches names exactly).
#pragma warning disable 0649
        [Serializable]
        sealed class Data
        {
            public string name;
            public string description;
            public string backstory;
            public float[] color;
            public BigFive big_five;
            public string[] goals;
            public string[] quirks;
            public string speech_style;
            public string[] voice_lines;
            public Multipliers need_decay_multipliers;
        }

        [Serializable]
        sealed class BigFive
        {
            public float openness = 0.5f;
            public float conscientiousness = 0.5f;
            public float extraversion = 0.5f;
            public float agreeableness = 0.5f;
            public float neuroticism = 0.5f;
        }

        [Serializable]
        sealed class Multipliers
        {
            public float energy = 1f;
            public float hunger = 1f;
            public float social = 1f;
            public float productivity = 1f;
        }
#pragma warning restore 0649
    }
}
