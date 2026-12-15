using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Where memories meet the rest of the sim: which events write one, how
    /// they sway a choice of person or line, and how they are put into words.
    /// They only ever weigh on choices between people, so a need that sends
    /// someone to an object is never overruled.
    /// </summary>
    public static class SocialMemory
    {
        // How each event feels at first.
        public const float GoodTalk = 3f;
        public const float ColdTalk = -3f;
        public const float SeatTaken = -4f;
        public const float TurnedDown = -4f;
        public const float Ignored = -5f;

        /// <summary>Feelings weaker than this do not change who someone walks up to.</summary>
        public const float Threshold = 2.5f;
        /// <summary>Below this much social need, company is company: nobody is avoided.</summary>
        public const float TooLonelyToAvoid = 40f;
        const float MaxAvoidChance = 0.8f;
        const float MaxSeekChance = 0.5f;

        // --- Writing ---

        internal static void Remember(Simulation sim, AgentSim agent, AgentSim about, MemoryKind kind, float strength, string obj = "")
        {
            agent.Memories.Add(new Memory(kind, about.Id, strength, sim.Clock.GameMinutes, obj));
        }

        /// <summary>A talk ran to its end. Each remembers how the other spoke to them.</summary>
        internal static void TalkEnded(Simulation sim, AgentSim a, AgentSim b, bool aWasCold, bool bWasCold)
        {
            Remember(sim, a, b, bWasCold ? MemoryKind.ColdTalk : MemoryKind.GoodTalk, bWasCold ? ColdTalk : GoodTalk);
            Remember(sim, b, a, aWasCold ? MemoryKind.ColdTalk : MemoryKind.GoodTalk, aWasCold ? ColdTalk : GoodTalk);
        }

        /// <summary>Someone walked over to talk, and the other person was talking or busy.</summary>
        internal static void TurnedAway(Simulation sim, AgentSim agent, AgentSim other, bool otherWasTalking)
        {
            if (otherWasTalking)
                Remember(sim, agent, other, MemoryKind.Ignored, Ignored);
            else
                Remember(sim, agent, other, MemoryKind.TurnedDown, TurnedDown);
        }

        /// <summary>Someone reached an object to find it taken.</summary>
        internal static void SeatLost(Simulation sim, AgentSim agent, OfficeObject obj)
        {
            foreach (var other in sim.Agents)
            {
                if (other != agent && obj.IsOccupiedBy(other))
                {
                    Remember(sim, agent, other, MemoryKind.SeatTaken, SeatTaken, obj.DisplayName.ToLowerInvariant());
                    return;
                }
            }
        }

        // --- Choosing a person ---

        /// <summary>
        /// Think again about someone already picked, in the light of what is
        /// remembered: perhaps avoid them for someone else, perhaps seek out
        /// someone better liked. <paramref name="spare"/> is what was left of
        /// the roll that picked them (0-1), so no new random number is drawn.
        /// <paramref name="cause"/> is set only when the pick changed.
        /// </summary>
        public static AgentSim Reconsider(AgentSim agent, IReadOnlyList<AgentSim> candidates, AgentSim pick, float spare, float now, out Memory cause)
        {
            cause = null;
            AgentSim best = null;
            float bestFeeling = 0f;
            foreach (var other in candidates)
            {
                if (other == pick)
                    continue;
                float theirs = agent.Memories.FeelingAbout(other.Id, now);
                if (best == null || theirs > bestFeeling) // the first of equals, in cast order
                {
                    best = other;
                    bestFeeling = theirs;
                }
            }
            float feeling = agent.Memories.FeelingAbout(pick.Id, now);
            if (best == null || bestFeeling <= feeling)
                return pick;

            if (feeling <= -Threshold)
            {
                if (spare >= Mathf.Min(MaxAvoidChance, -feeling / Memories.FeelingLimit * 1.5f))
                    return pick;
                cause = agent.Memories.Strongest(pick.Id, good: false, now);
                return best;
            }
            if (bestFeeling >= Threshold && spare < Mathf.Min(MaxSeekChance, (bestFeeling - feeling) / (Memories.FeelingLimit * 2f)))
            {
                cause = agent.Memories.Strongest(best.Id, good: true, now);
                return best;
            }
            return pick;
        }

        /// <summary>
        /// The memory that keeps an agent from walking up to the only person
        /// around, or null if they would go. Loneliness wins in the end.
        /// </summary>
        public static Memory KeepsAway(AgentSim agent, AgentSim other, float now)
        {
            if (agent.Needs.Get(NeedType.Social) < TooLonelyToAvoid || agent.Memories.FeelingAbout(other.Id, now) > -Threshold)
                return null;
            return agent.Memories.Strongest(other.Id, good: false, now);
        }

        // --- Choosing a line ---

        /// <summary>
        /// Affinity as it feels right now. Bad memories count against no more
        /// than 40 points of it, so a friend can still be cross.
        /// </summary>
        public static float Warmth(AgentSim speaker, AgentSim listener, float now)
        {
            float affinity = speaker.Relationships.With(listener.Name).Affinity;
            float feeling = speaker.Memories.FeelingAbout(listener.Id, now);
            return (feeling < 0f ? Mathf.Min(affinity, 40f) : affinity) + feeling * 6f;
        }

        /// <summary>Which pool of lines a level of warmth speaks from.</summary>
        public static string Tone(float warmth) => warmth > 30f ? "positive" : warmth < -20f ? "negative" : "neutral";

        /// <summary>Why a line of this kind was said, if it took a memory to say it, else null.</summary>
        public static Reason ForLine(AgentSim speaker, AgentSim listener, string kind, float now)
        {
            string without = Tone(speaker.Relationships.With(listener.Name).Affinity);
            if (kind != Tone(Warmth(speaker, listener, now)) || kind == without)
                return null; // a line about a need or a trait, or one they would have said anyway
            bool good = speaker.Memories.FeelingAbout(listener.Id, now) > 0f;
            var memory = speaker.Memories.Strongest(listener.Id, good, now);
            string manner = good ? "Friendlier with " : kind == "negative" ? "Short with " : "Cooler with ";
            return new Reason($"{manner}{listener.Personality.Name}: {Describe(memory, listener, now)}", now, memory);
        }

        // --- Putting it into words ---

        // Names and pronouns come from the character data each time, so a recast changes them here too.

        public static string Avoiding(AgentSim who, Memory memory, float now) => $"Avoiding {who.Personality.Name}: {Describe(memory, who, now)}";
        public static string Seeking(AgentSim who, Memory memory, float now) => $"Looking for {who.Personality.Name}: {Describe(memory, who, now)}";

        /// <summary>"he ignored me this morning"</summary>
        public static string Describe(Memory memory, AgentSim who, float now) => $"{What(memory, PronounOf(who.Personality))} {When(memory.Minutes, now)}";

        static string What(Memory memory, string pronoun)
        {
            switch (memory.Kind)
            {
                case MemoryKind.GoodTalk: return "we had a good talk";
                case MemoryKind.ColdTalk: return pronoun + " gave me the cold shoulder";
                case MemoryKind.Ignored: return pronoun + " ignored me";
                case MemoryKind.TurnedDown: return pronoun + " had no time for me";
                case MemoryKind.TrustedMe: return pronoun + " trusted me with a secret";
                case MemoryKind.LeakedMine: return pronoun + " let my secret out";
                case MemoryKind.KeptMine: return pronoun + " kept quiet when my secret came out";
                case MemoryKind.MyLeak: return $"I let {Their(pronoun)} secret out";
                case MemoryKind.SecretOut: return $"{Their(pronoun)} secret came out";
                case MemoryKind.HidFromMe: return $"I found out {pronoun} hid something from me";
                case MemoryKind.AboutMe: return $"{Their(pronoun)} {(memory.Strength > 0f ? "kind " : "")}secret about me came out";
                default: return $"{pronoun} took the {memory.Object} I wanted";
            }
        }

        static string Their(string pronoun) => pronoun == "she" ? "her" : pronoun == "he" ? "his" : "their";

        static string When(float then, float now)
        {
            if (now - then <= 10f)
                return "just now";
            int days = (int)(now / 1440f) - (int)(then / 1440f);
            int hour = (int)(then / 60f) % 24;
            if (days > 0)
                return days > 1 ? days + " days ago" : hour >= 17 ? "last night" : "yesterday";
            return hour < 5 ? "last night" : hour < 12 ? "this morning" : hour < 17 ? "this afternoon" : "this evening";
        }

        static readonly Regex SheWords = new Regex(@"\b(she|her|hers|herself)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex HeWords = new Regex(@"\b(he|him|his|himself)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// The pronoun the character's own write-up uses for them. The data
        /// has no field for it, so it is read from the description, then the
        /// backstory; a text that uses both or neither says nothing, and with
        /// nothing said it is "they".
        /// </summary>
        public static string PronounOf(PersonalityProfile personality)
        {
            foreach (string text in new[] { personality.Description, personality.Backstory })
            {
                bool she = SheWords.IsMatch(text), he = HeWords.IsMatch(text);
                if (she != he)
                    return she ? "she" : "he";
            }
            return "they";
        }
    }
}
