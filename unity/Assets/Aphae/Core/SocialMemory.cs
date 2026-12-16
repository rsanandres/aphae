using System;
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

        internal static void Remember(Simulation sim, AgentSim agent, AgentSim about, MemoryKind kind, float strength, string obj = "", Secret over = null)
        {
            var memory = new Memory(kind, about.Id, strength, sim.Clock.GameMinutes, obj, over);
            agent.Memories.Add(memory);
            sim.RaiseRemembered(agent, memory);
        }

        /// <summary>The same, if there is room for it without losing anything that came out of a secret.</summary>
        internal static void RememberIfRoom(Simulation sim, AgentSim agent, AgentSim about, MemoryKind kind, float strength, Secret over = null)
        {
            var memory = new Memory(kind, about.Id, strength, sim.Clock.GameMinutes, "", over);
            if (agent.Memories.AddIfRoom(memory))
                sim.RaiseRemembered(agent, memory);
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
        /// <paramref name="why"/> is set only when the pick changed. It names
        /// a memory only if the same roll without that one ends differently.
        /// </summary>
        public static AgentSim Reconsider(AgentSim agent, IReadOnlyList<AgentSim> candidates, AgentSim pick, float spare, float now, out Reason why)
        {
            why = null;
            var target = Choose(agent, candidates, pick, spare, now, null);
            if (target == pick)
                return pick;

            // Only what speaks for the one or against another can be the reason to go.
            bool Changes(Predicate<Memory> without) => Choose(agent, candidates, pick, spare, now, without) != target;
            var decisive = agent.Memories.Strongest(now, memory => memory.Strength > 0f == (memory.Who == target.Id) && Changes(other => other == memory));
            string text;
            if (decisive != null && decisive.Who == target.Id)
                text = Seeking(target, decisive, now);
            else if (decisive != null)
                text = Avoiding(ById(candidates, decisive.Who), decisive, now);
            else if (Changes(memory => memory.Who == pick.Id && memory.Strength < 0f))
                text = $"Avoiding {CastNames.Of(pick)}: {SeveralBad}";
            else if (Changes(memory => memory.Who == target.Id && memory.Strength > 0f))
                text = $"Looking for {CastNames.Of(target)}: {SeveralGood}";
            else
                text = $"Going to {CastNames.Of(target)}, not {CastNames.Of(pick)}: I feel better about {CastNames.Of(target)} right now";
            why = new Reason(text, now, decisive);
            return target;
        }

        // The choice itself, as if the memories left out had never been made.
        static AgentSim Choose(AgentSim agent, IReadOnlyList<AgentSim> candidates, AgentSim pick, float spare, float now, Predicate<Memory> without)
        {
            // To the lonely a bad memory counts for nothing here, so nobody is avoided.
            bool lonely = IsLonely(agent);
            float FeelingAbout(AgentSim other) => agent.Memories.FeelingAbout(other.Id, now,
                memory => (lonely && memory.Strength < 0f) || (without != null && without(memory)));

            AgentSim best = null;
            float bestFeeling = 0f;
            foreach (var other in candidates)
            {
                if (other == pick)
                    continue;
                float theirs = FeelingAbout(other);
                if (best == null || theirs > bestFeeling) // the first of equals, in cast order
                {
                    best = other;
                    bestFeeling = theirs;
                }
            }
            float feeling = FeelingAbout(pick);
            if (best == null || bestFeeling <= feeling)
                return pick;
            if (feeling <= -Threshold)
                return spare < Mathf.Min(MaxAvoidChance, -feeling / Memories.FeelingLimit * 1.5f) ? best : pick;
            return bestFeeling >= Threshold && spare < Mathf.Min(MaxSeekChance, (bestFeeling - feeling) / (Memories.FeelingLimit * 2f)) ? best : pick;
        }

        static bool IsLonely(AgentSim agent) => agent.Needs.Get(NeedType.Social) < TooLonelyToAvoid;

        static AgentSim ById(IReadOnlyList<AgentSim> agents, string id)
        {
            foreach (var agent in agents)
                if (agent.Id == id)
                    return agent;
            return null;
        }

        /// <summary>
        /// Why an agent will not walk up to the only person around, or null
        /// if they would go. Loneliness wins in the end.
        /// </summary>
        public static Reason KeepsAway(AgentSim agent, AgentSim other, float now)
        {
            bool Stays(Predicate<Memory> without) => agent.Memories.FeelingAbout(other.Id, now, without) <= -Threshold;
            if (IsLonely(agent) || !Stays(null))
                return null;
            var decisive = agent.Memories.Strongest(now, memory => memory.Who == other.Id && memory.Strength < 0f && !Stays(m => m == memory));
            return new Reason(decisive != null ? Avoiding(other, decisive, now) : $"Avoiding {CastNames.Of(other)}: {SeveralBad}", now, decisive);
        }

        // --- Choosing a line ---

        /// <summary>
        /// Affinity as it feels right now. Bad memories count against no more
        /// than 40 points of it, so a friend can still be cross.
        /// </summary>
        public static float Warmth(AgentSim speaker, AgentSim listener, float now, Predicate<Memory> without = null)
        {
            float affinity = speaker.Relationships.With(listener.Name).Affinity;
            float feeling = speaker.Memories.FeelingAbout(listener.Id, now, without);
            return (feeling < 0f ? Mathf.Min(affinity, 40f) : affinity) + feeling * 6f;
        }

        /// <summary>Which pool of lines a level of warmth speaks from.</summary>
        public static string Tone(float warmth) => warmth > 30f ? "positive" : warmth < -20f ? "negative" : "neutral";

        /// <summary>
        /// Why a line of this kind was said, if it took memories to say it,
        /// else null. One is named only if the tone would not be the same without it.
        /// </summary>
        public static Reason ForLine(AgentSim speaker, AgentSim listener, string kind, float now)
        {
            string without = Tone(speaker.Relationships.With(listener.Name).Affinity);
            if (kind != Tone(Warmth(speaker, listener, now)) || kind == without)
                return null; // a line about a need or a trait, or one they would have said anyway
            bool good = speaker.Memories.FeelingAbout(listener.Id, now) > 0f;
            var decisive = speaker.Memories.Strongest(now, memory => memory.Who == listener.Id && memory.Strength > 0f == good &&
                Tone(Warmth(speaker, listener, now, other => other == memory)) != kind);
            string manner = good ? "Friendlier with " : kind == "negative" ? "Short with " : "Cooler with ";
            return new Reason($"{manner}{CastNames.Of(listener)}: {(decisive != null ? Describe(decisive, listener, now) : good ? SeveralGood : SeveralBad)}", now, decisive);
        }

        // --- Putting it into words ---

        // Pronouns come from the character data. The name a player reads is the cast name.

        public static string Avoiding(AgentSim who, Memory memory, float now) => $"Avoiding {CastNames.Of(who)}: {Describe(memory, who, now)}";
        public static string Seeking(AgentSim who, Memory memory, float now) => $"Looking for {CastNames.Of(who)}: {Describe(memory, who, now)}";

        // When it took several memories and no single one can be given as the reason.
        const string SeveralBad = "more than one sore point between us";
        const string SeveralGood = "more than one thing brings us closer";

        /// <summary>"he ignored me this morning"</summary>
        public static string Describe(Memory memory, AgentSim who, float now) => $"{What(memory, PronounOf(who.Personality))} {When(memory.Minutes, now)}";

        /// <summary>"he ignored me more than once"</summary>
        public static string DescribeRepeated(Memory memory, AgentSim who) => $"{What(memory, PronounOf(who.Personality))} more than once";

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
                case MemoryKind.StoodByMe: return pronoun + " stood by me";
                case MemoryKind.StoodByThem: return "I stood by " + Them(pronoun);
                case MemoryKind.TurnedOnMe: return pronoun + " turned on me over the tape";
                case MemoryKind.WentOffThem: return "I went off " + Them(pronoun) + " over the tape";
                case MemoryKind.DodgedMe: return pronoun + " wouldn't say what was cut";
                case MemoryKind.BlamedMe: return pronoun + " said I'd been talking";
                case MemoryKind.BlamedThem: return "I told " + Them(pronoun) + " to stop talking about me";
                case MemoryKind.ToldMeStraight: return pronoun + " came and talked to me about it";
                case MemoryKind.ProducerTension: return "we were sat together and it went cold";
                case MemoryKind.ProducerMadeUp: return "we made up";
                case MemoryKind.ProducerRumour: return "I heard a rumour about " + Them(pronoun);
                case MemoryKind.ProducerPassed: return "a rumour about " + Them(pronoun) + " reached me";
                case MemoryKind.ProducerStar: return pronoun + " had the star";
                case MemoryKind.ProducerLeftOut: return pronoun + " got the star and I was left out";
                case MemoryKind.ProducerBonded: return "we stuck together";
                case MemoryKind.ProducerRefused: return "I turned the producer down";
                case MemoryKind.WonMatch: return "I beat " + Them(pronoun) + " at air hockey";
                case MemoryKind.LostMatch: return pronoun + " beat me at air hockey";
                case MemoryKind.Splashed: return memory.Strength > 0f ? pronoun + " splashed me and it was funny" : pronoun + " splashed me in the pool";
                case MemoryKind.BuiltOnMine: return pronoun + " built on my idea";
                case MemoryKind.BuiltOnTheirs: return "I built on " + Their(pronoun) + " idea";
                case MemoryKind.ShotMineDown: return pronoun + " shot my idea down";
                case MemoryKind.ShotTheirsDown: return "I shot " + Their(pronoun) + " idea down";
                case MemoryKind.MovedMyCard: return pronoun + " moved my card on the wall";
                case MemoryKind.ProducerCut: return "I was shown at my worst in the episode";
                case MemoryKind.HeardOnScreen: return memory.Strength > 0f ? pronoun + " said something kind about me in the episode" : pronoun + " talked about me in the episode";
                default: return $"{pronoun} took the {memory.Object} I wanted";
            }
        }

        static string Their(string pronoun) => pronoun == "she" ? "her" : pronoun == "he" ? "his" : "their";
        static string Them(string pronoun) => pronoun == "she" ? "her" : pronoun == "he" ? "him" : "them";

        static string When(float then, float now)
        {
            float age = now - then;
            if (age <= 10f)
                return "just now";
            int days = (int)(now / 1440f) - (int)(then / 1440f);
            int hour = (int)(then / 60f) % 24;
            if (days > 1)
            {
                // Two dates can be little more than a day apart.
                int whole = Mathf.RoundToInt(age / 1440f);
                return whole > 1 ? whole + " days ago" : "a day ago";
            }
            // A night lasts until five, and is "last night" only once it is over.
            string night = (int)(now / 60f) % 24 < 5 ? "earlier tonight" : age < 120f ? "not long ago" : "last night";
            if (days == 1)
                return hour >= 17 ? night : "yesterday";
            return hour < 5 ? night : hour < 12 ? "this morning" : hour < 17 ? "this afternoon" : "this evening";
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
