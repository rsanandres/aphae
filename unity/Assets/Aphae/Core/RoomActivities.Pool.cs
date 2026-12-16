using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// What people do at the Pool: float in a ring, sit on the edge with their
    /// feet in, have a drink at the table. Two who are at it together talk, and
    /// in the water one may splash the other. Some never get in, which the set
    /// data says, and shy people only when there is hardly anybody to see it.
    /// </summary>
    public sealed partial class RoomActivities
    {
        /// <summary>Around the middle of the rings: the water, both edges and the table.</summary>
        public const float SwimWatchRadius = 100f;
        const float SharedSwimSocialBonus = 8f;
        const float SwimWarmth = 0.05f;
        const float SplashWarmth = 0.05f;     // both ways, when it is funny
        const float RivalSplash = -1.5f;
        const float RivalSplashTrust = -1f;
        const float FunnySplash = 1.6f;       // how it feels to look back on
        const float MildSplash = 1.1f;
        const float RivalSplashFelt = -4.5f;  // enough to bring up in the cabin
        const float RivalsTogether = 1.5f;
        const float SplashChance = 0.3f;
        const float CrossSplashChance = 0.85f;
        const float StillCross = -3.8f;         // what is left of a bad memory, in how it feels now
        const float CrossSplash = -0.75f;
        const float CrossSplashFelt = -3f;
        /// <summary>After a float, a sit or a drink someone does something else for this long before they fancy the same again.</summary>
        public const float PoolRestMinutes = 120f;
        /// <summary>How often someone who only fancied a chat finds something to do by the water instead. People are never far apart here, so without it they talk all day.</summary>
        const float WaterOverChat = 0.62f;
        /// <summary>And with a close friend, who they will see in the water anyway.</summary>
        const float WaterOverOldFriends = 0.85f, OldFriends = 60f;
        /// <summary>How often somebody who could idle goes and does one of these.</summary>
        const float FancySomething = 0.5f;
        /// <summary>How long two people are together before the first of them says something, in game minutes.</summary>
        const float FirstWordAfter = 2f;
        const float ReplyAfter = 3.5f;
        const float NextWordAfter = 7f;

        readonly Circle _rings, _edge, _table;

        sealed class Reply
        {
            public AgentSim Who, To;
            public string Key, Tone;
            public float At;
        }

        readonly List<Reply> _replies = new List<Reply>();
        readonly Dictionary<Circle, float> _nextWord = new Dictionary<Circle, float>();
        readonly HashSet<string> _stayedOut = new HashSet<string>();
        readonly Dictionary<(string, Circle), float> _hadEnoughUntil = new Dictionary<(string, Circle), float>();

        public int Swims => (_rings?.Alone ?? 0) + (_rings?.Shared ?? 0);
        public int SharedSwims => _rings?.Shared ?? 0;
        public int Dips => (_edge?.Alone ?? 0) + (_edge?.Shared ?? 0);
        public int TableDrinks => (_table?.Alone ?? 0) + (_table?.Shared ?? 0);
        public int PoolChats { get; private set; }
        public int Splashes { get; private set; }

        /// <summary>One person in a ring splashed another: who, whom, and whether it was funny.</summary>
        public event Action<AgentSim, AgentSim, bool> Splashed;

        // --- Deciding ---

        Decision DecideAtThePool(AgentSim agent, Func<AgentSim, Decision> inner)
        {
            float now = _sim.Clock.GameMinutes;
            float urgent = agent.Needs.Get(agent.Needs.MostUrgent());
            Decision decision = inner(agent);

            // Nobody in the water comes out for a chat, so go and share what they are doing.
            if (decision.Action == ActionType.TalkToAgent && decision.Agent != null)
            {
                decision = JoinAtThePool(agent, decision, now);
                if (decision.Action == ActionType.TalkToAgent && decision.Memory == null && urgent > 70f && Chance(agent.Relationships.With(decision.Agent.Name).Affinity > OldFriends ? WaterOverOldFriends : WaterOverChat))
                    decision = PickAtThePool(agent, decision, now) ?? decision;
            }

            // The edge is nearer than the rings from nearly everywhere, so a swimmer looks up once more.
            if (decision.Action == ActionType.GoToObject && decision.Object != null && CircleOf(decision.Object) == _edge && WouldSwim(agent, now) && Chance(0.5f))
            {
                var ring = FindOpen(agent, _rings.Spots);
                if (ring != null)
                    decision = Decision.GoTo(ring).Because(decision.Reason, decision.Memory);
            }

            if (decision.Action == ActionType.GoToObject && decision.Object != null && CircleOf(decision.Object) == _rings &&
                IsPutOff(agent, _rings, now, out int watchers))
            {
                NoteShy(agent, now, watchers);
                decision = FeetIn(agent, decision, "Too many people about to swim") ?? Decision.Idle.Because("Too many people about to swim");
            }

            if ((decision.Action == ActionType.Idle || decision.Action == ActionType.Wander) && urgent > 55f && !_sim.Privacy.IsConfessing(agent) && Chance(FancySomething))
                decision = PickAtThePool(agent, decision, now) ?? decision;

            return FitPoolReason(agent, decision);
        }

        bool HadEnough(AgentSim agent, Circle circle, float now) =>
            circle != null && _hadEnoughUntil.TryGetValue((agent.Id, circle), out float until) && now < until;

        OfficeObject FindFancied(AgentSim agent, Circle circle, float now) =>
            circle == null || HadEnough(agent, circle, now) ? null : FindOpen(agent, circle.Spots);

        // Whether they would get in a ring now, as themselves and with these people about.
        bool WouldSwim(AgentSim agent, float now) =>
            _rings != null && _rings.Spots.Exists(ring => ring.Suits(agent)) && !IsPutOff(agent, _rings, now, out _);

        Decision? FeetIn(AgentSim agent, Decision instead, string why)
        {
            var spot = FindOpen(agent, _edge?.Spots);
            if (spot == null)
                return null;
            _stayedOut.Add(agent.Id);
            return Decision.GoTo(spot).Because(why + ": sitting on the edge instead", instead.Memory);
        }

        // Joining in keeps the reason they set off with when a memory was behind it.
        Decision JoinAtThePool(AgentSim agent, Decision decision, float now)
        {
            var other = decision.Agent;
            var at = other.UsingObject ?? (other.OffTheFloor ? other.TargetObject : null);
            var circle = at != null ? CircleOf(at) : null;
            if (circle == null)
                return decision;
            if (circle == _rings && !WouldSwim(agent, now))
                return FeetIn(agent, decision, "Not getting in") ?? Decision.Idle.Because($"Waiting for {CastNames.Of(other)} to get out of the water");
            var spot = FindOpen(agent, circle.Spots);
            if (spot == null)
                return Decision.Idle.Because($"Waiting for {CastNames.Of(other)} to finish");
            return decision.Memory != null
                ? Decision.GoTo(spot).Because(decision.Reason, decision.Memory)
                : Decision.GoTo(spot).Because($"Joining {CastNames.Of(other)} {Where(circle)}");
        }

        string Where(Circle circle) => circle == _rings ? "in the water" : circle == _edge ? "at the edge of the pool" : "at the table";

        Decision? PickAtThePool(AgentSim agent, Decision current, float now)
        {
            // Keep avoidance reasons intact when someone was specifically avoiding another person.
            if (current.Memory != null)
                return null;

            float roll = NextFloat();

            // Go where somebody already is.
            if (roll < 0.35f)
            {
                foreach (var circle in _circles)
                {
                    var partner = FindOtherAt(agent, circle);
                    if (partner == null || SocialMemory.KeepsAway(agent, partner, now) != null || (circle == _rings && !WouldSwim(agent, now)))
                        continue;
                    var beside = FindFancied(agent, circle, now);
                    if (beside != null)
                        return Decision.GoTo(beside).Because($"Joining {CastNames.Of(partner)} {Where(circle)}");
                }
            }

            if (roll < 0.65f && _rings != null)
            {
                if (WouldSwim(agent, now))
                {
                    var ring = FindFancied(agent, _rings, now);
                    if (ring != null)
                        return Decision.GoTo(ring).Because("Fancy a float: going to get a ring");
                }
                else if (HadEnough(agent, _edge, now))
                    return null;
                else if (!IsShy(agent))
                    return FeetIn(agent, current, "Not getting in");
                else if (!IsShyDanceCooled(agent, now))
                {
                    NoteShy(agent, now, CountWatchers(agent, _rings));
                    return FeetIn(agent, current, "Too many people about to swim");
                }
            }

            if (roll < 0.8f)
            {
                var edge = FindFancied(agent, _edge, now);
                if (edge != null)
                    return Decision.GoTo(edge).Because("Sitting by the water for a bit");
            }

            if (roll < 0.9f)
            {
                var seat = FindFancied(agent, _table, now);
                if (seat != null)
                    return Decision.GoTo(seat).Because("A drink at the table");
            }
            return null;
        }

        Decision FitPoolReason(AgentSim agent, Decision decision)
        {
            if (!IsAboutWork(decision.Reason))
                return decision;
            bool badly = agent.Needs.Get(NeedType.Productivity) < 30f;
            string why = badly ? "Bored stiff" : "Looking for something to do";
            if (decision.Action != ActionType.GoToObject || decision.Object == null)
                return decision.Because(why + ", but everything is taken", decision.Memory);
            var circle = CircleOf(decision.Object);
            string where = circle == null ? "going to the " + decision.Object.DisplayName.ToLowerInvariant()
                : circle == _rings ? "going to get a ring"
                : circle == _edge ? "sitting by the water"
                : "a drink at the table";
            return decision.Because(why + ": " + where, decision.Memory);
        }

        // --- Being there ---

        void SettleInAtThePool(AgentSim agent, Circle circle)
        {
            if (circle == _dance)
                return;
            _nextWord[circle] = _sim.Clock.GameMinutes + FirstWordAfter;
            _hadEnoughUntil[(agent.Id, circle)] = _sim.Clock.GameMinutes + PoolRestMinutes;
            if (circle == _edge && _stayedOut.Remove(agent.Id) && Chance(0.5f))
                Say(agent, "stayOut", "", "");
        }

        bool IsThere(AgentSim agent, Circle circle) => agent.UsingObject != null && agent.UsingObject.Type == circle.Type;

        void TickPoolTalk()
        {
            float now = _sim.Clock.GameMinutes;
            for (int i = _replies.Count - 1; i >= 0; i--)
            {
                var reply = _replies[i];
                if (now < reply.At)
                    continue;
                _replies.RemoveAt(i);
                var at = reply.Who.UsingObject;
                if (at != null && reply.To.UsingObject != null && at.Type == reply.To.UsingObject.Type)
                    Say(reply.Who, reply.Key, CastNames.Of(reply.To), reply.Tone);
            }

            for (int i = 0; i < _circles.Count; i++)
            {
                var circle = _circles[i];
                if (circle == _dance || !_nextWord.TryGetValue(circle, out float at) || now < at)
                    continue;
                // Two places in each, so two people at most.
                AgentSim a = null, b = null;
                foreach (var session in _sessions)
                {
                    if (session.Circle != circle || !IsThere(session.Who, circle))
                        continue;
                    if (a == null) a = session.Who;
                    else b ??= session.Who;
                }
                if (b == null)
                    continue;
                _nextWord[circle] = now + NextWordAfter;
                if (Chance(0.5f))
                    (a, b) = (b, a);
                // Whoever is cross splashes more, and it is the other one who gets wet.
                if (circle == _rings && !IsCross(a, b, now) && IsCross(b, a, now))
                    (a, b) = (b, a);
                if (circle == _rings && Chance(IsCross(a, b, now) ? CrossSplashChance : SplashChance))
                    Splash(a, b, now);
                else
                {
                    PoolChats++;
                    StillRivals(a, b);
                    Say(a, "chat", CastNames.Of(b), "");
                    _replies.Add(new Reply { Who = b, To = a, Key = "chat", Tone = "", At = now + ReplyAfter });
                }
            }
        }

        // Rivals next to each other in a small place get on each other's nerves a little.
        static void StillRivals(AgentSim a, AgentSim b)
        {
            foreach (var feeling in new[] { a.Relationships.With(b.Name), b.Relationships.With(a.Name) })
                if (feeling.Affinity < RivalAffinity)
                    feeling.Affinity = Mathf.Clamp(feeling.Affinity - RivalsTogether, -100f, 100f);
        }

        // Rivals, and anybody who still holds something against the other. An old splash does not count, or one would lead to the next all week.
        static bool IsCross(AgentSim who, AgentSim other, float now) =>
            who.Relationships.With(other.Name).Affinity < RivalAffinity ||
            who.Memories.FeelingAbout(other.Id, now, memory => memory.Kind == MemoryKind.Splashed) <= StillCross;

        // Funny from a friend, and annoying as soon as one of them is cross with the other.
        void Splash(AgentSim from, AgentSim to, float now)
        {
            Splashes++;
            var rel = to.Relationships.With(from.Name);
            bool isRival = SocialMemory.Warmth(to, from, now) < -10f || rel.Affinity < RivalAffinity;
            bool isAnnoying = isRival || IsCross(to, from, now) || IsCross(from, to, now);
            bool isFriend = !isAnnoying && rel.Affinity > 15f;
            var back = from.Relationships.With(to.Name);
            foreach (var one in new[] { rel, back })
            {
                one.Interactions++;
                one.LastInteractionMinutes = now;
                one.Familiarity = Mathf.Clamp(one.Familiarity + 1f, 0f, 100f);
            }
            rel.Affinity = Mathf.Clamp(rel.Affinity + (isRival ? RivalSplash : isAnnoying ? CrossSplash : SplashWarmth), -100f, 100f);
            if (isRival)
                rel.Trust = Mathf.Clamp(rel.Trust + RivalSplashTrust, 0f, 100f);
            else if (!isAnnoying && back.Affinity >= RivalAffinity)
                back.Affinity = Mathf.Clamp(back.Affinity + SplashWarmth, -100f, 100f);

            var memory = new Memory(MemoryKind.Splashed, from.Id, isRival ? RivalSplashFelt : isAnnoying ? CrossSplashFelt : isFriend ? FunnySplash : MildSplash, now);
            to.Memories.Replace(m => m.Who == from.Id && m.Kind == MemoryKind.Splashed, memory);
            _sim.RaiseRemembered(to, memory);
            from.Reasons.Add(new Reason($"Splashed {CastNames.Of(to)}", now));
            to.Reasons.Add(new Reason($"{CastNames.Of(from)} splashed me", now, memory));

            Say(from, "splash", CastNames.Of(to), "");
            _replies.Add(new Reply { Who = to, To = from, Key = isAnnoying ? "splashedRival" : "splashedFriend", Tone = isAnnoying ? "hostile" : "", At = now + 1f });
            Splashed?.Invoke(from, to, !isAnnoying);
        }
    }
}
