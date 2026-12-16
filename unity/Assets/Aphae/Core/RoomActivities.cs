using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Data-driven room activities: solo cabinets with bystander remarks,
    /// two-player match tables, and places people share for a while, such as a
    /// dance floor or the rings in a pool, with some too shy to join a crowd.
    /// Attached only when a set defines those stations or match pairs, and uses
    /// its own seeded RNG so sets without it stay untouched. What people choose
    /// to do in the Arcade is here, at the Pool in RoomActivities.Pool.cs and in
    /// the Story room in RoomActivities.StoryRoom.cs.
    /// </summary>
    public sealed partial class RoomActivities
    {
        public const float AirHockeyWaitMinutes = 15f;
        public const float SoloWaitCooldownMinutes = 90f;
        /// <summary>After a match someone does something else for this long before the next one.</summary>
        public const float MatchRestMinutes = 90f;
        /// <summary>How often someone who only fancied a chat looks for a game instead.</summary>
        const float GameOverChat = 0.25f;
        public const float ShyExtraversionLimit = 0.4f;
        public const int ShyMaxWatchers = 1;
        public const float DanceWatchRadius = 85f;
        public const float ShyDanceCooldownMinutes = 120f;
        public const float WatchCommentCooldownMinutes = 25f;
        public const float WatchDistance = 38f;
        public const float SharedDanceSocialBonus = 10f;
        public const float WatchSocialBonus = 5f;
        /// <summary>Two people danced together when their dances overlapped this long, in game minutes.</summary>
        public const float SharedDanceMinutes = 5f;
        /// <summary>How often someone waiting at the table looks round for an opponent, in game minutes.</summary>
        public const float InviteEveryMinutes = 3f;
        const float InviteChance = 0.5f;

        // How a room full of games moves feelings. Kept small on purpose: people play together many times a
        // day, and at a conversation's +3 to +4 a week of that makes everybody best friends with everybody.
        const float DanceWarmth = 0.25f;
        const float MatchWarmth = 0.25f;      // either side, between people who get on
        const float SoreLoss = -1f;           // someone blunt, beaten by someone who is not a friend
        const float RivalLoss = -1.5f;
        const float RivalLossTrust = -1f;
        const float RivalAffinity = -5f;      // below this they are rivals, whatever happened today
        /// <summary>A need at or below this comes before any game.</summary>
        const float NeedFirst = 35f;

        internal sealed class MatchSlot
        {
            public OfficeObject EndA, EndB;
            public AgentSim Waiter;
            public OfficeObject WaitStation;
            public float WaitedMinutes;
            public float NextInvite;
            public AgentSim PlayerA, PlayerB;

            public OfficeObject Opposite(OfficeObject station) => station == EndA ? EndB : station == EndB ? EndA : null;
            public bool Contains(OfficeObject station) => station == EndA || station == EndB;
            public bool HasActive => PlayerA != null && PlayerB != null;

            public void Wait(AgentSim agent, OfficeObject station)
            {
                Waiter = agent;
                WaitStation = station;
                WaitedMinutes = 0f;
                NextInvite = InviteEveryMinutes;
            }
        }

        internal sealed class WatchIntent
        {
            public AgentSim Watcher;
            public AgentSim Player;
            public OfficeObject Cabinet;
            public Vector2 Spot;
            public bool StartedWalk;
        }

        /// <summary>Places of one kind that people are at together: the tiles of the dance floor, the rings in the pool, or the seats at the round table.</summary>
        internal sealed class Circle
        {
            public string Type;
            /// <summary>What is said on leaving it, by its name in places.json. Null: nothing.</summary>
            public string Line;
            public readonly List<OfficeObject> Spots = new List<OfficeObject>();
            public Vector2 Centre;
            /// <summary>Anybody nearer to the middle than this is watching.</summary>
            public float WatchRadius;
            /// <summary>What doing it together does: company, and a little warmth between those who are not rivals.</summary>
            public float SocialBonus, Warmth;
            /// <summary>Two who are there together chat.</summary>
            public bool HasChats;
            public int Alone, Shared;
        }

        internal sealed class Session
        {
            public AgentSim Who;
            public Circle Circle;
            public OfficeObject Spot;
            /// <summary>Who is there at the same time, and since when.</summary>
            public readonly Dictionary<AgentSim, float> Beside = new Dictionary<AgentSim, float>();
            /// <summary>Who shared enough of it to count, in the order they left.</summary>
            public readonly List<AgentSim> Partners = new List<AgentSim>();

            public void Part(AgentSim other, float now)
            {
                if (Beside.TryGetValue(other, out float since) && now - since >= SharedDanceMinutes && !Partners.Contains(other))
                    Partners.Add(other);
                Beside.Remove(other);
            }
        }

        readonly Simulation _sim;
        readonly PlaceLines _place;
        readonly RunRandom _rng;
        readonly List<MatchSlot> _matches = new List<MatchSlot>();
        readonly List<OfficeObject> _cabinets = new List<OfficeObject>();
        readonly List<Circle> _circles = new List<Circle>();
        readonly Circle _dance;

        readonly Dictionary<string, float> _noSoloWaitUntil = new Dictionary<string, float>();
        readonly Dictionary<string, float> _restedAt = new Dictionary<string, float>();
        readonly Dictionary<string, float> _shyDanceCooldownUntil = new Dictionary<string, float>();
        readonly Dictionary<string, float> _nextWatchAt = new Dictionary<string, float>();
        // Who has already said something about the game someone is playing now. Gone when the game ends.
        readonly Dictionary<AgentSim, HashSet<AgentSim>> _commented = new Dictionary<AgentSim, HashSet<AgentSim>>();
        readonly List<WatchIntent> _watches = new List<WatchIntent>();
        readonly List<Session> _sessions = new List<Session>();

        public int MatchesCompleted { get; private set; }
        public int MatchesTimedOut { get; private set; }
        public int CabinetComments { get; private set; }
        public int SoloDances => _dance?.Alone ?? 0;
        public int SharedDances => _dance?.Shared ?? 0;
        public int ShyDanceDeclines { get; private set; }

        /// <summary>Short spoken remark outside a full conversation: speaker, line, tone ("hostile" or "").</summary>
        public event Action<AgentSim, string, string> Remarked;
        /// <summary>Two-player match finished: winner, loser, station.</summary>
        public event Action<AgentSim, AgentSim, OfficeObject> MatchFinished;
        /// <summary>Bystander watched and commented on a cabinet player: watcher, player, cabinet.</summary>
        public event Action<AgentSim, AgentSim, OfficeObject> CabinetWatched;
        /// <summary>Someone finished a dance they shared with somebody. Raised for each of the two as they finish.</summary>
        public event Action<AgentSim, AgentSim> DancedTogether;
        /// <summary>A shy person decided not to dance because too many people were around.</summary>
        public event Action<AgentSim, int> ShyDeclinedDance;

        public static bool AppliesTo(PlayableSetDefinition set)
        {
            if (set == null)
                return false;
            if (set.matchPairs != null && set.matchPairs.Length > 0)
                return true;
            if (set.stations == null)
                return false;
            foreach (var station in set.stations)
            {
                if (station.kind == OfficeObject.Cabinet ||
                    station.kind == OfficeObject.AirHockey ||
                    station.kind == OfficeObject.DanceFloor ||
                    station.kind == OfficeObject.SwimRing ||
                    station.kind == OfficeObject.PoolEdge ||
                    station.kind == OfficeObject.DrinkTable ||
                    station.kind == OfficeObject.PitchTable ||
                    station.kind == OfficeObject.CardWall)
                    return true;
            }
            return false;
        }

        public static RoomActivities Attach(Simulation sim, PlayableSetDefinition set, PlaceLines place)
        {
            var activities = new RoomActivities(sim, set, place);
            activities.Wire();
            return activities;
        }

        RoomActivities(Simulation sim, PlayableSetDefinition set, PlaceLines place)
        {
            _sim = sim;
            _place = place;
            _rng = new RunRandom(unchecked(sim.Seed * 73856093 + 19349663));

            var byId = new Dictionary<string, OfficeObject>();
            foreach (var obj in sim.Office.Objects)
            {
                if (!string.IsNullOrEmpty(obj.Id))
                    byId[obj.Id] = obj;
                if (obj.Type == OfficeObject.Cabinet)
                    _cabinets.Add(obj);
            }

            _dance = AddCircle(OfficeObject.DanceFloor, "dance", DanceWatchRadius, SharedDanceSocialBonus, DanceWarmth);
            _rings = AddCircle(OfficeObject.SwimRing, "swim", SwimWatchRadius, SharedSwimSocialBonus, SwimWarmth);
            _edge = AddCircle(OfficeObject.PoolEdge, "dip", SwimWatchRadius, SharedSwimSocialBonus, SwimWarmth);
            _table = AddCircle(OfficeObject.DrinkTable, "table", SwimWatchRadius, SharedSwimSocialBonus, SwimWarmth);
            foreach (var circle in _circles)
                circle.HasChats = circle != _dance;
            _pitches = AddCircle(OfficeObject.PitchTable, null, SwimWatchRadius, SharedPitchSocialBonus, PitchWarmth);
            _wall = AddCircle(OfficeObject.CardWall, null, SwimWatchRadius, SharedWallSocialBonus, PitchWarmth);

            if (set.matchPairs != null)
            {
                foreach (var pair in set.matchPairs)
                {
                    if (byId.TryGetValue(pair.a, out var a) && byId.TryGetValue(pair.b, out var b) && a != b)
                        _matches.Add(new MatchSlot { EndA = a, EndB = b });
                }
            }
        }

        // Null when the set has none of the kind.
        Circle AddCircle(string type, string line, float watchRadius, float socialBonus, float warmth)
        {
            var circle = new Circle { Type = type, Line = line, WatchRadius = watchRadius, SocialBonus = socialBonus, Warmth = warmth };
            Vector2 sum = Vector2.zero;
            foreach (var obj in _sim.Office.Objects)
            {
                if (obj.Type != type)
                    continue;
                circle.Spots.Add(obj);
                sum += obj.Way != null ? obj.Position : obj.UsePoint;
            }
            if (circle.Spots.Count == 0)
                return null;
            circle.Centre = sum / circle.Spots.Count;
            _circles.Add(circle);
            return circle;
        }

        Circle CircleOf(OfficeObject obj)
        {
            for (int i = 0; i < _circles.Count; i++)
                if (_circles[i].Type == obj.Type)
                    return _circles[i];
            return null;
        }

        void Wire()
        {
            _sim.InteractionStarted += OnInteractionStarted;
            _sim.InteractionFinished += OnInteractionFinished;
            _sim.InteractionCancelled += OnInteractionCancelled;

            Func<AgentSim, Decision> inner = _sim.Brain;
            if (IsStoryRoom)
                _sim.Brain = agent => DecideInTheStoryRoom(agent, inner);
            else if (_rings != null || _edge != null || _table != null)
                _sim.Brain = agent => DecideAtThePool(agent, inner);
            else
                _sim.Brain = agent => Decide(agent, inner);
        }

        /// <summary>True while this agent is waiting alone at a table for somebody to come, or is in the middle of a pitch there.</summary>
        public bool IsWaiting(AgentSim agent)
        {
            for (int i = 0; i < _matches.Count; i++)
                if (_matches[i].Waiter == agent)
                    return true;
            return IsKeptAtTheTable(agent);
        }

        /// <summary>How many non-confessing others are currently within viewing range of the dance floor.</summary>
        public int CountDanceWatchers(AgentSim self) => CountWatchers(self, _dance);

        int CountWatchers(AgentSim self, Circle circle)
        {
            if (circle == null)
                return 0;
            int count = 0;
            var agents = _sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                var other = agents[i];
                if (other == self || _sim.Privacy.IsConfessing(other))
                    continue;
                if (Vector2.Distance(other.Position, circle.Centre) <= circle.WatchRadius)
                    count++;
            }
            return count;
        }

        /// <summary>Whether <paramref name="agent"/> is shy enough to mind a crowd on the dance floor.</summary>
        public static bool IsShy(AgentSim agent) => agent != null && agent.Personality.Extraversion < ShyExtraversionLimit;

        /// <summary>Whether <paramref name="agent"/> is currently on solo-wait cooldown after nobody joined air hockey.</summary>
        public bool IsOnSoloWaitCooldown(AgentSim agent) =>
            agent != null && _noSoloWaitUntil.TryGetValue(agent.Id, out float until) && _sim.Clock.GameMinutes < until;

        bool IsRestingFromHockey(AgentSim agent, float now) => _restedAt.TryGetValue(agent.Id, out float until) && now < until;

        // --- Brain wrapper ---

        Decision Decide(AgentSim agent, Func<AgentSim, Decision> inner)
        {
            DropWatchIntent(agent);

            float now = _sim.Clock.GameMinutes;
            NeedType urgent = agent.Needs.MostUrgent();
            float urgentValue = agent.Needs.Get(urgent);
            bool criticalNeed = urgentValue <= NeedFirst;

            // 1. If someone is waiting or walking to an air hockey end and the opposite end is open,
            //    give free agents a strong pull to meet them there so two-player matches happen reliably.
            if (!criticalNeed && !IsRestingFromHockey(agent, now) && !_sim.Privacy.IsConfessing(agent))
            {
                if (TryFindOpenMatchPartner(agent, out var waiter, out var openEnd))
                {
                    if (SocialMemory.KeepsAway(agent, waiter, now) == null)
                    {
                        float pull = urgentValue > 70f ? 0.65f : (urgent == NeedType.Social || urgent == NeedType.Productivity ? 0.60f : 0.25f);
                        if (Chance(pull))
                            return Decision.GoTo(openEnd).Because($"Joining {CastNames.Of(waiter)} at the air hockey table");
                    }
                }
            }

            Decision decision = inner(agent);

            // Nobody in the middle of a game stops to chat, so go and share what they are doing where that is possible.
            if (decision.Action == ActionType.TalkToAgent && decision.Agent != null)
            {
                decision = JoinInstead(agent, decision, now);
                if (decision.Action == ActionType.TalkToAgent && decision.Memory == null && urgentValue > 70f && Chance(GameOverChat))
                    decision = PickIdleArcadeActivity(agent, decision, now) ?? decision;
            }

            // 2. If the inner brain picked an air hockey end, route players to find each other and enforce cooldowns.
            if (decision.Action == ActionType.GoToObject && decision.Object != null && decision.Object.Type == OfficeObject.AirHockey)
            {
                decision = ResolveAirHockeyDecision(agent, decision, now);
            }

            // 3. If the inner brain picked the dance floor, enforce the shy-watcher gate BEFORE walking.
            if (decision.Action == ActionType.GoToObject && decision.Object != null && decision.Object.Type == OfficeObject.DanceFloor)
            {
                decision = ResolveDanceDecision(agent, decision, now);
            }

            // 4. When idle or wandering (nothing urgent), consider arcade activities:
            //    watching a cabinet player, joining a dancer, starting air hockey, dancing, or playing a cabinet.
            if ((decision.Action == ActionType.Idle || decision.Action == ActionType.Wander) &&
                urgentValue > 55f && !_sim.Privacy.IsConfessing(agent))
            {
                var arcadePick = PickIdleArcadeActivity(agent, decision, now);
                if (arcadePick.HasValue)
                    decision = arcadePick.Value;
            }

            return decision;
        }

        Decision ResolveAirHockeyDecision(AgentSim agent, Decision decision, float now)
        {
            var slot = SlotOf(decision.Object);
            if (slot == null)
                return decision;

            if (IsRestingFromHockey(agent, now))
                return FallbackArcadeActivity(agent, now, "Enough air hockey for now");

            // Someone already waiting or heading to one end: take the opposite end so they meet up.
            if (TryGetClaimedSide(slot, agent, out var other, out var openEnd))
            {
                if (openEnd != null && !_sim.Privacy.IsOffLimits(agent, openEnd.UsePoint) && SocialMemory.KeepsAway(agent, other, now) == null)
                    return Decision.GoTo(openEnd).Because($"Joining {CastNames.Of(other)} at the air hockey table");
                return FallbackArcadeActivity(agent, now, "Air hockey table is busy");
            }

            // Both ends already claimed: don't collide as a third player.
            if (BothEndsClaimed(slot, agent))
                return FallbackArcadeActivity(agent, now, "Air hockey table is full");

            // Nobody joined last time: do something else instead of coming straight back.
            if (IsOnSoloWaitCooldown(agent))
                return FallbackArcadeActivity(agent, now, "Giving air hockey a rest for now");
            if (!SomeoneMightPlay(agent, now))
                return FallbackArcadeActivity(agent, now, "Nobody is free for air hockey");

            return Decision.GoTo(decision.Object).Because("Up for air hockey: waiting at the table", decision.Memory);
        }

        Decision ResolveDanceDecision(AgentSim agent, Decision decision, float now)
        {
            if (IsPutOff(agent, _dance, now, out int watchers))
                return TooManyWatching(agent, now, watchers);

            var dancing = FindOtherAt(agent, _dance);
            if (dancing != null)
                return Decision.GoTo(decision.Object).Because($"Joining {CastNames.Of(dancing)} on the dance floor", decision.Memory);
            return Decision.GoTo(decision.Object).Because("In the mood to dance: heading to the dance floor", decision.Memory);
        }

        // Asked before they set off, so nobody walks up to the floor and turns round. Once they have set off they dance, whoever turns up.
        bool IsPutOff(AgentSim agent, Circle circle, float now, out int watchers)
        {
            watchers = 0;
            if (!IsShy(agent))
                return false;
            watchers = CountWatchers(agent, circle);
            return watchers > ShyMaxWatchers || IsShyDanceCooled(agent, now);
        }

        // Still put off by the last look: not a new one, and it does not put the next try further away.
        void NoteShy(AgentSim agent, float now, int watchers)
        {
            if (IsShyDanceCooled(agent, now))
                return;
            ShyDanceDeclines++;
            _shyDanceCooldownUntil[agent.Id] = now + ShyDanceCooldownMinutes;
            ShyDeclinedDance?.Invoke(agent, watchers);
        }

        Decision TooManyWatching(AgentSim agent, float now, int watchers)
        {
            NoteShy(agent, now, watchers);
            string why = watchers > ShyMaxWatchers ? "Too many people watching to dance" : "Still too shy to dance";
            var cabinet = FindOpen(agent, _cabinets);
            return cabinet != null ? Decision.GoTo(cabinet).Because(why + ": going to the arcade cabinet") : Decision.Idle.Because(why);
        }

        // Joining in keeps the reason they set off with when a memory was behind it.
        Decision JoinInstead(AgentSim agent, Decision decision, float now)
        {
            var other = decision.Agent;
            var at = other.UsingObject;
            if (at == null)
                return decision;
            if (at.Type == OfficeObject.Cabinet && TryStartCabinetWatch(agent, now, out var watch, only: other))
                return decision.Memory != null ? watch.Because(decision.Reason, decision.Memory) : watch;

            OfficeObject spot = null;
            string words = null;
            if (at.Type == OfficeObject.DanceFloor && !IsPutOff(agent, _dance, now, out _))
            {
                spot = FindOpen(agent, _dance?.Spots);
                words = $"Joining {CastNames.Of(other)} on the dance floor";
            }
            else if (at.Type == OfficeObject.AirHockey && IsWaiting(other) && !IsRestingFromHockey(agent, now))
            {
                var slot = SlotOf(at);
                if (TryGetClaimedSide(slot, agent, out _, out var openEnd) && !_sim.Privacy.IsOffLimits(agent, openEnd.UsePoint))
                    spot = openEnd;
                words = $"Joining {CastNames.Of(other)} at the air hockey table";
            }
            if (spot == null)
                return decision;
            return decision.Memory != null
                ? Decision.GoTo(spot).Because(decision.Reason, decision.Memory)
                : Decision.GoTo(spot).Because(words);
        }

        Decision? PickIdleArcadeActivity(AgentSim agent, Decision current, float now)
        {
            // Keep avoidance reasons intact when someone was specifically avoiding another person.
            if (current.Memory != null)
                return null;

            float roll = NextFloat();

            // A. Watch someone playing a cabinet and comment.
            if (roll < 0.28f && TryStartCabinetWatch(agent, now, out var watchDecision))
                return watchDecision;

            // B. Join someone already dancing on the dance floor.
            if (roll < 0.50f && _dance != null)
            {
                var partner = FindOtherAt(agent, _dance);
                var openSpot = FindOpen(agent, _dance?.Spots);
                if (partner != null && openSpot != null && SocialMemory.KeepsAway(agent, partner, now) == null)
                {
                    if (!IsPutOff(agent, _dance, now, out _))
                        return Decision.GoTo(openSpot).Because($"Joining {CastNames.Of(partner)} on the dance floor");
                }
            }

            // C. Start waiting at an open air hockey table (if not on solo-wait cooldown).
            if (roll < 0.65f && !IsRestingFromHockey(agent, now) && !IsOnSoloWaitCooldown(agent) && SomeoneMightPlay(agent, now))
            {
                var openTable = FindEmptyMatchEnd(agent);
                if (openTable != null)
                    return Decision.GoTo(openTable).Because("Up for air hockey: waiting at the table");
            }

            // D. Dance solo on the dance floor (respecting shyness). Half of those who found nothing above play a cabinet instead.
            if (roll < 0.80f && _dance != null && Chance(0.5f))
            {
                var openSpot = FindOpen(agent, _dance?.Spots);
                if (openSpot != null)
                {
                    if (IsPutOff(agent, _dance, now, out int watchers))
                        return IsShyDanceCooled(agent, now) ? (Decision?)null : TooManyWatching(agent, now, watchers);
                    return Decision.GoTo(openSpot).Because("In the mood to dance: heading to the dance floor");
                }
            }

            // E. Play a cabinet solo.
            if (roll < 0.92f)
            {
                var cab = FindOpen(agent, _cabinets);
                if (cab != null)
                    return Decision.GoTo(cab).Because("Fancy a round on the arcade cabinet");
            }

            return null;
        }

        Decision FallbackArcadeActivity(AgentSim agent, float now, string reason)
        {
            var cab = FindOpen(agent, _cabinets);
            if (cab != null)
                return Decision.GoTo(cab).Because(reason + ": going to the arcade cabinet");
            var dance = FindOpen(agent, _dance?.Spots);
            if (dance != null && !IsPutOff(agent, _dance, now, out _))
                return Decision.GoTo(dance).Because(reason + ": heading to the dance floor");
            return Decision.Idle.Because(reason);
        }

        // --- Lifecycle hooks ---

        void OnInteractionStarted(AgentSim agent, OfficeObject obj)
        {
            if (obj == null)
                return;
            if (IsStoryRoom && obj.Type == "desk")
            {
                SitDownToWrite(agent);
                return;
            }

            if (obj.Type == OfficeObject.Cabinet)
            {
                _commented[agent] = new HashSet<AgentSim>();
                return;
            }

            var circle = CircleOf(obj);
            if (circle != null)
            {
                var session = new Session { Who = agent, Circle = circle, Spot = obj };
                foreach (var other in _sessions)
                {
                    if (other.Circle != circle)
                        continue;
                    other.Beside[agent] = _sim.Clock.GameMinutes;
                    session.Beside[other.Who] = _sim.Clock.GameMinutes;
                }
                _sessions.Add(session);
                SettleInAtThePool(agent, circle);
                return;
            }

            var slot = SlotOf(obj);
            if (slot == null)
                return;

            if (slot.Waiter != null && slot.Waiter != agent && slot.Waiter.UsingObject == slot.WaitStation && slot.WaitStation != obj)
            {
                // Second player arrived: start the match for both!
                slot.PlayerA = slot.Waiter;
                slot.PlayerB = agent;
                slot.Waiter = null;
                slot.WaitStation = null;
            }
            else if (!slot.HasActive && slot.Waiter == null)
            {
                // First player arrived: hold their timer until an opponent arrives or wait expires.
                slot.Wait(agent, obj);
            }
        }

        void OnInteractionFinished(AgentSim agent, OfficeObject obj)
        {
            if (obj == null)
                return;
            if (IsStoryRoom && obj.Type == "desk")
            {
                GetUpFromWriting(agent, finished: true);
                return;
            }

            if (obj.Type == OfficeObject.Cabinet)
            {
                _commented.Remove(agent);
                return;
            }

            if (CircleOf(obj) != null)
            {
                FinishTogether(agent);
                return;
            }

            var slot = SlotOf(obj);
            if (slot == null || !slot.HasActive)
                return;
            if (slot.PlayerA != agent && slot.PlayerB != agent)
                return;

            // The other one finishes in the same step or the next. The match is settled by then.
            AgentSim a = slot.PlayerA, b = slot.PlayerB;
            slot.PlayerA = null;
            slot.PlayerB = null;
            ResolveMatch(a, b, obj);
        }

        void OnInteractionCancelled(AgentSim agent, OfficeObject obj)
        {
            if (obj == null)
                return;
            if (IsStoryRoom && obj.Type == "desk")
            {
                GetUpFromWriting(agent, finished: false);
                return;
            }

            if (obj.Type == OfficeObject.Cabinet)
            {
                _commented.Remove(agent);
                return;
            }

            if (CircleOf(obj) != null)
            {
                Leave(agent);
                return;
            }

            var slot = SlotOf(obj);
            if (slot == null)
                return;

            if (slot.Waiter == agent)
            {
                slot.Waiter = null;
                slot.WaitStation = null;
            }
            else if (slot.HasActive && (slot.PlayerA == agent || slot.PlayerB == agent))
            {
                AgentSim partner = slot.PlayerA == agent ? slot.PlayerB : slot.PlayerA;
                slot.PlayerA = null;
                slot.PlayerB = null;
                if (partner != null && partner.UsingObject != null && slot.Contains(partner.UsingObject))
                    partner.Execute(Decision.Idle.Because("Air hockey cut short"));
            }
        }

        internal void Tick(float simDelta)
        {
            TickMatchWaits(simDelta);
            TickCabinetWatches();
            TickPoolTalk();
            TickTheStoryRoom(simDelta);
        }

        void TickMatchWaits(float simDelta)
        {
            float now = _sim.Clock.GameMinutes;
            for (int i = 0; i < _matches.Count; i++)
            {
                var slot = _matches[i];
                var waiter = slot.Waiter;
                if (waiter == null)
                    continue;
                slot.WaitedMinutes += simDelta;
                // Somebody is on their way over: nobody walks off just before they get here.
                if (IsEndClaimed(slot.Opposite(slot.WaitStation), waiter, out _))
                    continue;
                if (slot.WaitedMinutes >= AirHockeyWaitMinutes)
                {
                    slot.Waiter = null;
                    slot.WaitStation = null;
                    MatchesTimedOut++;
                    _noSoloWaitUntil[waiter.Id] = now + SoloWaitCooldownMinutes;
                    Say(waiter, "airHockeyNoShow", "", "");
                    waiter.Execute(Decision.Idle.Because("Nobody came for air hockey"));
                }
                else if (slot.WaitedMinutes >= slot.NextInvite)
                {
                    // People decide only about every 25 minutes, which is longer than the wait, so whoever is idle is asked.
                    slot.NextInvite += InviteEveryMinutes;
                    var free = FindSomeoneIdle(waiter, now);
                    if (free != null && Chance(InviteChance))
                        free.Execute(Decision.GoTo(slot.Opposite(slot.WaitStation)).Because($"Joining {CastNames.Of(waiter)} at the air hockey table"));
                }
            }
        }

        void TickCabinetWatches()
        {
            float now = _sim.Clock.GameMinutes;

            // Active walk-over watchers.
            for (int i = _watches.Count - 1; i >= 0; i--)
            {
                var w = _watches[i];
                if (w.Player.UsingObject != w.Cabinet || _sim.Privacy.IsConfessing(w.Watcher) || _sim.Conversations.IsBusy(w.Watcher))
                {
                    _watches.RemoveAt(i);
                    continue;
                }
                if (!w.StartedWalk)
                {
                    if (w.Watcher.State == AgentState.Idle)
                    {
                        w.StartedWalk = true;
                        if (Vector2.Distance(w.Watcher.Position, w.Spot) > Config.AgentArriveDistance)
                            w.Watcher.WalkTo(w.Spot);
                    }
                    else
                    {
                        _watches.RemoveAt(i);
                    }
                    continue;
                }
                if (w.Watcher.State == AgentState.Walking)
                    continue;
                if (w.Watcher.State == AgentState.Idle && Vector2.Distance(w.Watcher.Position, w.Player.Position) <= WatchDistance)
                    CompleteCabinetWatch(w.Watcher, w.Player, w.Cabinet, now);
                _watches.RemoveAt(i);
            }

            // Passive bystanders who happen to be standing right beside an active cabinet player.
            var agents = _sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                var player = agents[i];
                var cabinet = player.UsingObject;
                if (cabinet == null || cabinet.Type != OfficeObject.Cabinet)
                    continue;
                for (int j = 0; j < agents.Count; j++)
                {
                    var watcher = agents[j];
                    if (watcher == player || watcher.State != AgentState.Idle || _sim.Conversations.IsBusy(watcher) || _sim.Privacy.IsConfessing(watcher))
                        continue;
                    if (Vector2.Distance(watcher.Position, player.Position) > WatchDistance)
                        continue;
                    if (!CanWatch(watcher, player, now) || SocialMemory.KeepsAway(watcher, player, now) != null)
                        continue;
                    CompleteCabinetWatch(watcher, player, cabinet, now);
                }
            }
        }

        void CompleteCabinetWatch(AgentSim watcher, AgentSim player, OfficeObject cabinet, float now)
        {
            if (!CanWatch(watcher, player, now))
                return;
            _commented[player].Add(watcher);
            _nextWatchAt[watcher.Id] = now + WatchCommentCooldownMinutes;
            watcher.FaceToward(player.Position);
            watcher.Needs.Restore(NeedType.Social, WatchSocialBonus);
            player.Needs.Restore(NeedType.Social, WatchSocialBonus);
            CabinetComments++;
            Say(watcher, "watch", CastNames.Of(player), "");
            CabinetWatched?.Invoke(watcher, player, cabinet);
        }

        // Gone, finished or not. Only those who were there for some of it did it together.
        Session Leave(AgentSim agent)
        {
            float now = _sim.Clock.GameMinutes;
            var session = _sessions.Find(d => d.Who == agent);
            if (session == null)
                return null;
            _sessions.Remove(session);
            if (IsStoryRoom)
                ForgetVisit(session);
            foreach (var other in _sessions)
            {
                session.Part(other.Who, now);
                other.Part(agent, now);
            }
            return session;
        }

        void FinishTogether(AgentSim agent)
        {
            var session = Leave(agent);
            if (session == null)
                return;
            var circle = session.Circle;

            if (session.Partners.Count == 0)
            {
                circle.Alone++;
                if (circle.Line != null && Chance(0.25f))
                    Say(agent, circle.Line, "", "");
                return;
            }

            circle.Shared++;
            agent.Needs.Restore(NeedType.Social, circle.SocialBonus);
            float now = _sim.Clock.GameMinutes;
            AgentSim firstPartner = null;
            foreach (var partner in session.Partners)
            {
                firstPartner ??= partner;
                var rel = agent.Relationships.With(partner.Name);
                rel.Interactions++;
                rel.LastInteractionMinutes = now;
                rel.Familiarity = Mathf.Clamp(rel.Familiarity + 1.5f, 0f, 100f);
                // A nicer evening than standing about, but it is talking that makes friends. A rival on the next tile changes nothing.
                if (rel.Affinity >= RivalAffinity)
                    rel.Affinity = Mathf.Clamp(rel.Affinity + circle.Warmth, -100f, 100f);
                if (circle == _dance)
                    DancedTogether?.Invoke(agent, partner);
            }
            // At the pool they have been talking all along.
            if (circle == _dance && firstPartner != null && Chance(0.45f))
                Say(agent, circle.Line, CastNames.Of(firstPartner), "");
        }

        void ResolveMatch(AgentSim a, AgentSim b, OfficeObject station)
        {
            MatchesCompleted++;
            float now = _sim.Clock.GameMinutes;
            _restedAt[a.Id] = _restedAt[b.Id] = now + MatchRestMinutes;

            float aChance = Mathf.Clamp(0.5f + (a.Personality.Conscientiousness - b.Personality.Conscientiousness) * 0.15f, 0.35f, 0.65f);
            bool aWins = Chance(aChance);
            AgentSim winner = aWins ? a : b;
            AgentSim loser = aWins ? b : a;

            var loserRel = loser.Relationships.With(winner.Name);
            float loserWarmth = SocialMemory.Warmth(loser, winner, now);
            bool isRival = loserWarmth < -10f || loserRel.Affinity < RivalAffinity;
            bool isFriend = !isRival && (loserWarmth > 20f || loserRel.Affinity > 15f);
            bool blunt = loser.Personality.Agreeableness < 0.45f;
            bool isSoreLoser = blunt || isRival || (loser.Personality.Neuroticism > 0.65f && Chance(0.5f));

            // Replace any prior air-hockey score memory against the same opponent so memory never floods.
            float winStrength = isRival ? Secrets.StrongMemory : 2.5f; // beating a rival is worth telling the booth
            float loseStrength = isRival
                ? (blunt ? -5.5f : -4.5f)
                : isFriend
                    ? (blunt ? -1.8f : -1.0f)
                    : (blunt ? -3.0f : -2.0f);

            var winMem = KeepScore(winner, new Memory(MemoryKind.WonMatch, loser.Id, winStrength, now, "air hockey"));
            var loseMem = KeepScore(loser, new Memory(MemoryKind.LostMatch, winner.Id, loseStrength, now, "air hockey"));

            // Relationship balance: friends stay friends over a week; losing to a rival stings.
            var winRel = winner.Relationships.With(loser.Name);
            winRel.Interactions++;
            winRel.LastInteractionMinutes = now;
            winRel.Affinity = Mathf.Clamp(winRel.Affinity + (isRival ? 0f : MatchWarmth), -100f, 100f);
            winRel.Familiarity = Mathf.Clamp(winRel.Familiarity + 2.0f, 0f, 100f);

            loserRel.Interactions++;
            loserRel.LastInteractionMinutes = now;
            float loserAffinityDelta = isRival ? RivalLoss : blunt && !isFriend ? SoreLoss : MatchWarmth;
            loserRel.Affinity = Mathf.Clamp(loserRel.Affinity + loserAffinityDelta, -100f, 100f);
            if (isRival)
                loserRel.Trust = Mathf.Clamp(loserRel.Trust + RivalLossTrust, 0f, 100f);
            loserRel.Familiarity = Mathf.Clamp(loserRel.Familiarity + 2.0f, 0f, 100f);

            winner.Reasons.Add(new Reason($"Beat {CastNames.Of(loser)} at air hockey", now, winMem));
            loser.Reasons.Add(new Reason($"Lost to {CastNames.Of(winner)} at air hockey", now, loseMem));

            Say(winner, "airHockeyWin", CastNames.Of(loser), "");
            Say(loser, isSoreLoser ? "airHockeyLossSore" : "airHockeyLossFriend", CastNames.Of(winner), isRival ? "hostile" : "");

            MatchFinished?.Invoke(winner, loser, station);
        }

        // The score, the splash or the answer, if it is remembered, or null when there is no room for it. Everything else about it happens either way.
        Memory KeepScore(AgentSim agent, Memory score)
        {
            if (!agent.Memories.KeepScore(score))
                return null;
            _sim.RaiseRemembered(agent, score);
            return score;
        }

        // --- Helpers ---

        void Say(AgentSim speaker, string key, string otherName, string tone)
        {
            IReadOnlyList<string> pool = _place != null ? _place.Activity(speaker.Id, key) : null;
            string line = pool != null && pool.Count > 0 ? pool[_rng.Next(pool.Count)] : FallbackLine(key);
            if (!string.IsNullOrEmpty(otherName))
                line = line.Replace("{other}", otherName);
            Remarked?.Invoke(speaker, line, tone ?? "");
        }

        static string FallbackLine(string key)
        {
            switch (key)
            {
                case "watch": return "Nice move.";
                case "airHockeyWin": return "Good game.";
                case "airHockeyLossSore": return "This table is definitely tilted.";
                case "airHockeyLossFriend": return "Good game, you got me.";
                case "airHockeyNoShow": return "Guess nobody wants a game.";
                case "dance": return "Good beat.";
                case "swim": return "That was a good float.";
                case "dip": return "The water's nice.";
                case "table": return "Good drink.";
                case "chat": return "Nice out here.";
                case "splash": return "Incoming.";
                case "splashedFriend": return "Ha! You got me.";
                case "splashedRival": return "Do you mind?";
                case "stayOut": return "I'm fine out here.";
                case "pitch": return "I've got an idea for an episode.";
                case "build": return "Yes. And then it gets bigger.";
                case "shootDown": return "I don't think so, {other}.";
                case "react": return "Could work.";
                case "pitchNoShow": return "Nobody came. Another time, then.";
                case "pin": return "That's up.";
                case "moveCard": return "{other}'s card goes better here.";
                case "putBack": return "Back where it was.";
                case "stare": return "Something's missing.";
                case "cardMovedFriend": return "Somebody moved my card. It's fine there.";
                case "cardMovedRival": return "That's not where I left my card, {other}.";
                case "wrote": return "That's a page done.";
                case "stuck": return "I'm stuck.";
                default: return "...";
            }
        }

        MatchSlot SlotOf(OfficeObject obj)
        {
            for (int i = 0; i < _matches.Count; i++)
                if (_matches[i].Contains(obj))
                    return _matches[i];
            return null;
        }

        bool IsEndClaimed(OfficeObject end, AgentSim exclude, out AgentSim claimer)
        {
            claimer = null;
            var agents = _sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                var other = agents[i];
                if (other == exclude)
                    continue;
                if (other.UsingObject == end || (other.State == AgentState.Walking && other.TargetObject == end))
                {
                    claimer = other;
                    return true;
                }
            }
            return false;
        }

        bool TryGetClaimedSide(MatchSlot slot, AgentSim self, out AgentSim claimer, out OfficeObject openEnd)
        {
            claimer = null;
            openEnd = null;
            if (slot.HasActive)
                return false;
            bool aClaimed = IsEndClaimed(slot.EndA, self, out var aBy);
            bool bClaimed = IsEndClaimed(slot.EndB, self, out var bBy);
            if (aClaimed && !bClaimed)
            {
                claimer = aBy;
                openEnd = slot.EndB;
                return true;
            }
            if (bClaimed && !aClaimed)
            {
                claimer = bBy;
                openEnd = slot.EndA;
                return true;
            }
            return false;
        }

        bool BothEndsClaimed(MatchSlot slot, AgentSim self) =>
            slot.HasActive || (IsEndClaimed(slot.EndA, self, out _) && IsEndClaimed(slot.EndB, self, out _));

        bool TryFindOpenMatchPartner(AgentSim self, out AgentSim waiter, out OfficeObject openEnd)
        {
            waiter = null;
            openEnd = null;
            for (int i = 0; i < _matches.Count; i++)
            {
                if (TryGetClaimedSide(_matches[i], self, out waiter, out openEnd) &&
                    openEnd != null && !_sim.Privacy.IsOffLimits(self, openEnd.UsePoint))
                    return true;
            }
            return false;
        }

        // Free to come over and play: nothing pressing, not in a confession, not promised to the producer, and not avoiding them.
        bool WouldPlay(AgentSim agent, AgentSim waiter, float now) =>
            agent != waiter && !IsRestingFromHockey(agent, now) && !_sim.Privacy.IsConfessing(agent) && !agent.KeepsToThemselves &&
            agent.Needs.Get(agent.Needs.MostUrgent()) > NeedFirst &&
            (_sim.Producer == null || !_sim.Producer.IsOnTheWayToSit(agent)) &&
            SocialMemory.KeepsAway(agent, waiter, now) == null;

        // Worth going to the table: someone has nothing to do right now.
        bool SomeoneMightPlay(AgentSim self, float now) => FindSomeoneIdle(self, now) != null;

        AgentSim FindSomeoneIdle(AgentSim waiter, float now)
        {
            AgentSim nearest = null;
            var agents = _sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                var other = agents[i];
                if (other.State != AgentState.Idle || !WouldPlay(other, waiter, now))
                    continue;
                if (nearest == null || (other.Position - waiter.Position).sqrMagnitude < (nearest.Position - waiter.Position).sqrMagnitude)
                    nearest = other;
            }
            return nearest;
        }

        OfficeObject FindEmptyMatchEnd(AgentSim self)
        {
            for (int i = 0; i < _matches.Count; i++)
            {
                var slot = _matches[i];
                if (slot.HasActive || IsEndClaimed(slot.EndA, self, out _) || IsEndClaimed(slot.EndB, self, out _))
                    continue;
                OfficeObject nearer = (slot.EndA.UsePoint - self.Position).sqrMagnitude <= (slot.EndB.UsePoint - self.Position).sqrMagnitude
                    ? slot.EndA : slot.EndB;
                if (!_sim.Privacy.IsOffLimits(self, nearer.UsePoint))
                    return nearer;
            }
            return null;
        }

        OfficeObject FindOpen(AgentSim self, IReadOnlyList<OfficeObject> spots)
        {
            var open = new List<OfficeObject>();
            for (int i = 0; i < (spots?.Count ?? 0); i++)
            {
                var spot = spots[i];
                if (spot.IsAvailable && spot.Suits(self) && !_sim.Privacy.IsOffLimits(self, spot.UsePoint) && !IsEndClaimed(spot, self, out _))
                    open.Add(spot);
            }
            return open.Count > 0 ? open[_rng.Next(open.Count)] : null;
        }

        AgentSim FindOtherAt(AgentSim self, Circle circle)
        {
            for (int i = 0; i < _sessions.Count; i++)
                if (_sessions[i].Circle == circle && _sessions[i].Who != self && _sessions[i].Who.UsingObject == _sessions[i].Spot)
                    return _sessions[i].Who;
            return null;
        }

        bool IsShyDanceCooled(AgentSim agent, float now) =>
            _shyDanceCooldownUntil.TryGetValue(agent.Id, out float until) && now < until;

        bool TryStartCabinetWatch(AgentSim watcher, float now, out Decision decision, AgentSim only = null)
        {
            decision = default;
            if (_nextWatchAt.TryGetValue(watcher.Id, out float ready) && now < ready)
                return false;

            var candidates = new List<(AgentSim player, OfficeObject cabinet, Vector2 spot)>();
            var agents = _sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                var player = agents[i];
                var cabinet = player.UsingObject;
                if (player == watcher || cabinet == null || cabinet.Type != OfficeObject.Cabinet || (only != null && player != only))
                    continue;
                if (SocialMemory.KeepsAway(watcher, player, now) != null)
                    continue;
                if (!CanWatch(watcher, player, now))
                    continue;
                Vector2? spot = FindWatchSpot(watcher, player);
                if (spot.HasValue)
                    candidates.Add((player, cabinet, spot.Value));
            }
            if (candidates.Count == 0)
                return false;

            var pick = candidates[_rng.Next(candidates.Count)];
            _watches.Add(new WatchIntent
            {
                Watcher = watcher,
                Player = pick.player,
                Cabinet = pick.cabinet,
                Spot = pick.spot,
            });
            decision = Decision.Idle.Because($"Watching {CastNames.Of(pick.player)} at the arcade cabinet");
            return true;
        }

        Vector2? FindWatchSpot(AgentSim watcher, AgentSim player)
        {
            // Look for a clear floor spot beside or slightly behind the cabinet player.
            Vector2? spot = _sim.Space.TalkSpot(watcher, player);
            if (spot.HasValue && Vector2.Distance(spot.Value, player.Position) <= WatchDistance)
                return spot;
            Vector2[] offsets =
            {
                new Vector2(22f, 6f), new Vector2(-22f, 6f),
                new Vector2(22f, 14f), new Vector2(-22f, 14f),
                new Vector2(0f, 22f),
            };
            foreach (var offset in offsets)
            {
                Vector2 candidate = _sim.Space.ClearSpot(watcher, _sim.Office.ClampInside(player.Position + offset));
                float dist = Vector2.Distance(candidate, player.Position);
                if (dist >= _sim.Space.Settle && dist <= WatchDistance && _sim.Nav.LineClear(candidate, player.Position))
                    return candidate;
            }
            return null;
        }

        bool CanWatch(AgentSim watcher, AgentSim player, float now)
        {
            if (_nextWatchAt.TryGetValue(watcher.Id, out float ready) && now < ready)
                return false;
            return _commented.TryGetValue(player, out var said) && !said.Contains(watcher);
        }

        void DropWatchIntent(AgentSim watcher) => _watches.RemoveAll(w => w.Watcher == watcher);

        float NextFloat() => (float)_rng.NextDouble();
        bool Chance(float probability) => NextFloat() < probability;
    }
}
