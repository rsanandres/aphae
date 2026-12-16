using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// The lines agents say when no language model is writing for them.
    /// The pools are extracted from the Godot conversation script (see
    /// unity/Tools/extract_dialogue.py); the choice between pools is a port
    /// of _heuristic_line. Left out: confessions, secrets, lines that
    /// quote a memory, romantic and mourning lines.
    /// </summary>
    public sealed class DialogueLines
    {
#pragma warning disable 0649
        [Serializable]
        internal sealed class Data
        {
            public string[] tired, hungry, stressed, positive, negative, neutral, neutral_late;
            public string[] trait_openness, trait_conscientiousness, trait_extraversion, trait_agreeableness, trait_neuroticism;
        }
#pragma warning restore 0649

        readonly Data _data;
        readonly PlaceLines _place; // null where everything may be said

        DialogueLines(Data data, PlaceLines place = null)
        {
            _data = data;
            _place = place;
        }

        /// <summary>The same lines without the ones that make no sense in a place, and with the place's own. A null place changes nothing.</summary>
        public DialogueLines At(PlaceLines place)
        {
            if (place == null)
                return this;
            var own = place.Pools;
            return new DialogueLines(WithoutGaps(new Data
            {
                tired = place.Fit(_data.tired, own.tired),
                hungry = place.Fit(_data.hungry, own.hungry),
                stressed = place.Fit(_data.stressed, own.stressed),
                positive = place.Fit(_data.positive, own.positive),
                negative = place.Fit(_data.negative, own.negative),
                neutral = place.Fit(_data.neutral, own.neutral),
                neutral_late = place.Fit(_data.neutral_late, own.neutral_late),
                trait_openness = place.Fit(_data.trait_openness, own.trait_openness),
                trait_conscientiousness = place.Fit(_data.trait_conscientiousness, own.trait_conscientiousness),
                trait_extraversion = place.Fit(_data.trait_extraversion, own.trait_extraversion),
                trait_agreeableness = place.Fit(_data.trait_agreeableness, own.trait_agreeableness),
                trait_neuroticism = place.Fit(_data.trait_neuroticism, own.trait_neuroticism),
            }), place);
        }

        /// <summary>Every pool by name, for checks.</summary>
        public IEnumerable<KeyValuePair<string, string[]>> Pools()
        {
            yield return new KeyValuePair<string, string[]>("tired", _data.tired);
            yield return new KeyValuePair<string, string[]>("hungry", _data.hungry);
            yield return new KeyValuePair<string, string[]>("stressed", _data.stressed);
            yield return new KeyValuePair<string, string[]>("positive", _data.positive);
            yield return new KeyValuePair<string, string[]>("negative", _data.negative);
            yield return new KeyValuePair<string, string[]>("neutral", _data.neutral);
            yield return new KeyValuePair<string, string[]>("neutral_late", _data.neutral_late);
            yield return new KeyValuePair<string, string[]>("trait_openness", _data.trait_openness);
            yield return new KeyValuePair<string, string[]>("trait_conscientiousness", _data.trait_conscientiousness);
            yield return new KeyValuePair<string, string[]>("trait_extraversion", _data.trait_extraversion);
            yield return new KeyValuePair<string, string[]>("trait_agreeableness", _data.trait_agreeableness);
            yield return new KeyValuePair<string, string[]>("trait_neuroticism", _data.trait_neuroticism);
        }

        public static DialogueLines Load()
        {
            var asset = Resources.Load<TextAsset>("Data/dialogue");
            return asset != null ? FromJson(asset.text) : Fallback();
        }

        public static DialogueLines FromJson(string json)
        {
            var data = JsonUtility.FromJson<Data>(json);
            if (data == null || data.neutral == null || data.neutral.Length == 0)
                return Fallback();
            return new DialogueLines(WithoutGaps(data));
        }

        static Data WithoutGaps(Data data)
        {
            // A pool the file left out or left empty borrows the neutral lines, so a pick never fails.
            data.tired = Filled(data.tired, data.neutral);
            data.hungry = Filled(data.hungry, data.neutral);
            data.stressed = Filled(data.stressed, data.neutral);
            data.positive = Filled(data.positive, data.neutral);
            data.negative = Filled(data.negative, data.neutral);
            data.trait_openness = Filled(data.trait_openness, data.neutral);
            data.trait_conscientiousness = Filled(data.trait_conscientiousness, data.neutral);
            data.trait_extraversion = Filled(data.trait_extraversion, data.neutral);
            data.trait_agreeableness = Filled(data.trait_agreeableness, data.neutral);
            data.trait_neuroticism = Filled(data.trait_neuroticism, data.neutral);
            data.neutral_late ??= new string[0]; // only ever added to the neutral pool, so empty is fine
            return data;
        }

        static string[] Filled(string[] pool, string[] fallback) => pool != null && pool.Length > 0 ? pool : fallback;

        static DialogueLines Fallback()
        {
            var one = new[] { "Hey there, {listener}." };
            return new DialogueLines(new Data
            {
                tired = one, hungry = one, stressed = one, positive = one, negative = one, neutral = one, neutral_late = one,
                trait_openness = one, trait_conscientiousness = one, trait_extraversion = one, trait_agreeableness = one,
                trait_neuroticism = one,
            });
        }

        /// <summary>What the speaker says to the listener right now, and which kind of line it is.</summary>
        public string Pick(Simulation sim, AgentSim speaker, AgentSim listener, out string kind)
        {
            var p = speaker.Personality;
            string quirk = p.Quirks.Count > 0 ? sim.Pick(p.Quirks) : "";
            string goal = p.Goals.Count > 0 ? sim.Pick(p.Goals) : "";
            string listenerQuirk = listener.Personality.Quirks.Count > 0 ? sim.Pick(listener.Personality.Quirks) : "";

            int hour = sim.Clock.Hours;
            string greeting = hour < 12 ? "Morning" : hour < 17 ? "Afternoon" : "Evening";
            bool late = hour >= 20 || hour < 6;

            string line;
            if (sim.Chance(0.25f))
            {
                // A quarter of the time, the speaker's strongest trait does the talking, or what they alone say in this place.
                kind = "trait";
                line = sim.Pick(_place == null ? TraitPool(p) : _place.WithOwn(speaker.Id, TraitPool(p)));
            }
            else
            {
                var needPools = new List<string[]>();
                if (speaker.Needs.Get(NeedType.Energy) < 30f) needPools.Add(_data.tired);
                if (speaker.Needs.Get(NeedType.Hunger) < 30f) needPools.Add(_data.hungry);
                if (speaker.Needs.Get(NeedType.Productivity) < 30f) needPools.Add(_data.stressed);

                // How they feel about the listener today: what they remember colours the long-run affinity.
                string tone = SocialMemory.Tone(SocialMemory.Warmth(speaker, listener, sim.Clock.GameMinutes));
                if (needPools.Count > 0 && sim.Chance(0.4f))
                {
                    kind = "need";
                    line = sim.Pick(sim.Pick(needPools));
                }
                else if (tone == "positive")
                {
                    kind = "positive";
                    line = sim.Pick(_data.positive);
                }
                else if (tone == "negative")
                {
                    kind = "negative";
                    line = sim.Pick(_data.negative);
                }
                else
                {
                    kind = "neutral";
                    var pool = new List<string>(_data.neutral);
                    if (late)
                        pool.AddRange(_data.neutral_late);
                    line = sim.Pick(pool);
                }
            }

            return CastNames.Read(Substitute(line, CastNames.Of(speaker), CastNames.Of(listener), quirk, goal, listenerQuirk, greeting, sim.Clock.TimeString));
        }

        string[] TraitPool(PersonalityProfile p)
        {
            // The strongest trait; ties go to the first in this order.
            string[] pool = _data.trait_openness;
            float max = p.Openness;
            if (p.Conscientiousness > max) { max = p.Conscientiousness; pool = _data.trait_conscientiousness; }
            if (p.Extraversion > max) { max = p.Extraversion; pool = _data.trait_extraversion; }
            if (p.Agreeableness > max) { max = p.Agreeableness; pool = _data.trait_agreeableness; }
            if (p.Neuroticism > max) pool = _data.trait_neuroticism;
            return pool;
        }

        public static string Substitute(string line, string speaker, string listener, string quirk, string goal,
            string listenerQuirk, string greeting, string time)
        {
            return line
                .Replace("{speaker}", speaker)
                .Replace("{listener}", listener)
                .Replace("{quirk}", quirk != "" ? quirk : "that thing I do")
                .Replace("{goal}", goal != "" ? goal : "what I'm working toward")
                .Replace("{l_quirk}", listenerQuirk != "" ? listenerQuirk : "your thing")
                .Replace("{greeting}", greeting)
                .Replace("{time}", time);
        }
    }
}
