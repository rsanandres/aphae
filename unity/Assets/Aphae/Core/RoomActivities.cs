using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Data-driven room activities for sets with arcade stations (solo cabinets
    /// with bystander remarks, two-player match tables, and a dance floor with
    /// shy-dancer awareness). Attached only when a set defines those stations or
    /// match pairs, and uses its own seeded RNG so sets without it stay untouched.
    /// </summary>
    public sealed class RoomActivities
    {
        public const float AirHockeyWaitMinutes = 15f;
        public const float SoloWaitCooldownMinutes = 90f;
        public const float ShyExtraversionLimit = 0.4f;
        public const int ShyMaxWatchers = 1;
        public const float DanceWatchRadius = 85f;
        public const float ShyDanceCooldownMinutes = 20f;
        public const float WatchCommentCooldownMinutes = 25f;
        public const float WatchDistance = 38f;
        public const float SharedDanceSocialBonus = 10f;
        public const float WatchSocialBonus = 5f;

        sealed class MatchSlot
        {
            public OfficeObject EndA, EndB;
            public AgentSim Waiter;
            public OfficeObject WaitStation;
            public float WaitedMinutes;
            public AgentSim PlayerA, PlayerB;
            public bool Resolved;

            public OfficeObject Opposite(OfficeObject station) => station == EndA ? EndB : station == EndB ? EndA : null;
            public bool Contains(OfficeObject station) => station == EndA || station == EndB;
            public bool HasActive => PlayerA != null && PlayerB != null;
            public bool Involves(AgentSim agent) => Waiter == agent || PlayerA == agent || PlayerB == agent;
        }

        sealed class WatchIntent
        {
            public AgentSim Watcher;
            public AgentSim Player;
            public OfficeObject Cabinet;
            public Vector2 Spot;
            public bool StartedWalk;
        }

        sealed class DanceSession
        {
            public AgentSim Dancer;
            public OfficeObject Spot;
            public readonly HashSet<AgentSim> Partners = new HashSet<AgentSim>();
        }

        readonly Simulation _sim;
        readonly PlaceLines _place;
        readonly System.Random _rng;
        readonly List<MatchSlot> _matches = new List<MatchSlot>();
        readonly List<OfficeObject> _cabinets = new List<OfficeObject>();
        readonly List<OfficeObject> _danceSpots = new List<OfficeObject>();
        readonly Vector2 _danceCenter;
        readonly bool _hasDance;

        readonly Dictionary<string, float> _noSoloWaitUntil = new Dictionary<string, float>();
        readonly Dictionary<string, float> _shyDanceCooldownUntil = new Dictionary<string, float>();
        readonly Dictionary<string, float> _nextWatchAt = new Dictionary<string, float>();
        readonly Dictionary<AgentSim, int> _cabinetSessionIds = new Dictionary<AgentSim, int>();
        readonly HashSet<string> _commentedSessions = new HashSet<string>();
        readonly List<WatchIntent> _watches = new List<WatchIntent>();
        readonly List<DanceSession> _dancers = new List<DanceSession>();
        int _sessionCounter;

        public int MatchesCompleted { get; private set; }
        public int MatchesTimedOut { get; private set; }
        public int CabinetComments { get; private set; }
        public int SoloDances { get; private set; }
        public int SharedDances { get; private set; }
        public int ShyDanceDeclines { get; private set; }

        /// <summary>Short spoken remark outside a full conversation: speaker, line, tone ("hostile" or "").</summary>
        public event Action<AgentSim, string, string> Remarked;
        /// <summary>Two-player match finished: winner, loser, station.</summary>
        public event Action<AgentSim, AgentSim, OfficeObject> MatchFinished;
        /// <summary>Bystander watched and commented on a cabinet player: watcher, player, cabinet.</summary>
        public event Action<AgentSim, AgentSim, OfficeObject> CabinetWatched;
        /// <summary>Two people finished overlapping dances on the floor.</summary>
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
                    station.kind == OfficeObject.DanceFloor)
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
            _rng = new System.Random(unchecked(sim.Seed * 73856093 + 19349663));

            var byId = new Dictionary<string, OfficeObject>();
            foreach (var obj in sim.Office.Objects)
            {
                if (!string.IsNullOrEmpty(obj.Id))
                    byId[obj.Id] = obj;
                if (obj.Type == OfficeObject.Cabinet)
                    _cabinets.Add(obj);
                else if (obj.Type == OfficeObject.DanceFloor)
                    _danceSpots.Add(obj);
            }

            if (_danceSpots.Count > 0)
            {
                Vector2 sum = Vector2.zero;
                foreach (var spot in _danceSpots)
                    sum += spot.UsePoint;
                _danceCenter = sum / _danceSpots.Count;
                _hasDance = true;
            }

            if (set.matchPairs != null)
            {
                foreach (var pair in set.matchPairs)
                {
                    if (byId.TryGetValue(pair.a, out var a) && byId.TryGetValue(pair.b, out var b) && a != b)
                        _matches.Add(new MatchSlot { EndA = a, EndB = b });
                }
            }
        }

        void Wire()
        {
            _sim.InteractionStarted += OnInteractionStarted;
            _sim.InteractionFinished += OnInteractionFinished;
            _sim.InteractionCancelled += OnInteractionCancelled;

            Func<AgentSim, Decision> inner = _sim.Brain;
            _sim.Brain = agent => Decide(agent, inner);
        }

        /// <summary>True while this agent is waiting alone at a two-player table for an opponent.</summary>
        public bool IsWaiting(AgentSim agent)
        {
            for (int i = 0; i < _matches.Count; i++)
                if (_matches[i].Waiter == agent)
                    return true;
            return false;
        }

        /// <summary>How many non-confessing others are currently within viewing range of the dance floor.</summary>
        public int CountDanceWatchers(AgentSim self)
        {
            if (!_hasDance)
                return 0;
            int count = 0;
            var agents = _sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                var other = agents[i];
                if (other == self || _sim.Privacy.IsConfessing(other))
                    continue;
                if (Vector2.Distance(other.Position, _danceCenter) <= DanceWatchRadius)
                    count++;
            }
            return count;
        }

        /// <summary>Whether <paramref name="agent"/> is shy enough to mind a crowd on the dance floor.</summary>
        public static bool IsShy(AgentSim agent) => agent != null && agent.Personality.Extraversion < ShyExtraversionLimit;

        /// <summary>Whether <paramref name="agent"/> is currently on solo-wait cooldown after nobody joined air hockey.</summary>
        public bool IsOnSoloWaitCooldown(AgentSim agent) =>
            agent != null && _noSoloWaitUntil.TryGetValue(agent.Id, out float until) && _sim.Clock.GameMinutes < until;

        // --- Brain wrapper ---

        Decision Decide(AgentSim agent, Func<AgentSim, Decision> inner)
        {
            DropWatchIntent(agent);

            float now = _sim.Clock.GameMinutes;
            NeedType urgent = agent.Needs.MostUrgent();
            float urgentValue = agent.Needs.Get(urgent);
            bool criticalNeed = urgentValue <= 35f;

            // 1. If someone is waiting or walking to an air hockey end and the opposite end is open,
            //    give free agents a strong pull to meet them there so two-player matches happen reliably.
            if (!criticalNeed && !_sim.Privacy.IsConfessing(agent))
            {
                if (TryFindOpenMatchPartner(agent, out var waiter, out var openEnd))
                {
                    if (SocialMemory.KeepsAway(agent, waiter, now) == null)
                    {
                        float pull = urgentValue > 70f ? 0.65f : (urgent == NeedType.Social || urgent == NeedType.Productivity ? 0.60f : 0.25f);
                        if (Chance(pull))
                            return Decision.GoTo(openEnd).Because($"Joining {waiter.Personality.Name} at the air hockey table");
                    }
                }
            }

            Decision decision = inner(agent);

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

            // 5. Rewrite any office/work reasons into arcade-native phrasing (never altering memories).
            return FitArcadeReason(agent, decision);
        }

        Decision ResolveAirHockeyDecision(AgentSim agent, Decision decision, float now)
        {
            var slot = SlotOf(decision.Object);
            if (slot == null)
                return decision;

            // Someone already waiting or heading to one end: take the opposite end so they meet up.
            if (TryGetClaimedSide(slot, agent, out var other, out var openEnd))
            {
                if (openEnd != null && !_sim.Privacy.IsOffLimits(agent, openEnd.UsePoint) && SocialMemory.KeepsAway(agent, other, now) == null)
                    return Decision.GoTo(openEnd).Because($"Joining {other.Personality.Name} at the air hockey table");
                return FallbackArcadeActivity(agent, now, "Air hockey table is busy");
            }

            // Both ends already claimed: don't collide as a third player.
            if (BothEndsClaimed(slot, agent))
                return FallbackArcadeActivity(agent, now, "Air hockey table is full");

            // Solo-wait cooldown after nobody joined last time: do something else instead of coming straight back.
            if (IsOnSoloWaitCooldown(agent))
                return FallbackArcadeActivity(agent, now, "Giving air hockey a rest for now");

            return Decision.GoTo(decision.Object).Because("Up for air hockey: waiting at the table", decision.Memory);
        }

        Decision ResolveDanceDecision(AgentSim agent, Decision decision, float now)
        {
            if (IsShy(agent))
            {
                int watchers = CountDanceWatchers(agent);
                bool cooled = _shyDanceCooldownUntil.TryGetValue(agent.Id, out float until) && now < until;
                if (watchers > ShyMaxWatchers || cooled)
                {
                    if (watchers > ShyMaxWatchers)
                    {
                        ShyDanceDeclines++;
                        _shyDanceCooldownUntil[agent.Id] = now + ShyDanceCooldownMinutes;
                        ShyDeclinedDance?.Invoke(agent, watchers);
                    }
                    var alt = FindOpenCabinet(agent);
                    if (alt != null)
                        return Decision.GoTo(alt).Because("Too many people watching to dance: going to the arcade cabinet");
                    return Decision.Idle.Because("Too many people watching to dance right now");
                }
            }

            var dancing = FindOtherDancer(agent);
            if (dancing != null)
                return Decision.GoTo(decision.Object).Because($"Joining {dancing.Personality.Name} on the dance floor", decision.Memory);
            return Decision.GoTo(decision.Object).Because("In the mood to dance: heading to the dance floor", decision.Memory);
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
            if (roll < 0.50f && _hasDance)
            {
                var partner = FindOtherDancer(agent);
                var openSpot = FindOpenDanceSpot(agent);
                if (partner != null && openSpot != null && SocialMemory.KeepsAway(agent, partner, now) == null)
                {
                    if (!IsShy(agent) || (CountDanceWatchers(agent) <= ShyMaxWatchers && !IsShyDanceCooled(agent, now)))
                        return Decision.GoTo(openSpot).Because($"Joining {partner.Personality.Name} on the dance floor");
                }
            }

            // C. Start waiting at an open air hockey table (if not on solo-wait cooldown).
            if (roll < 0.65f && !IsOnSoloWaitCooldown(agent))
            {
                var openTable = FindEmptyMatchEnd(agent);
                if (openTable != null)
                    return Decision.GoTo(openTable).Because("Up for air hockey: waiting at the table");
            }

            // D. Dance solo on the dance floor (respecting shyness).
            if (roll < 0.80f && _hasDance)
            {
                var openSpot = FindOpenDanceSpot(agent);
                if (openSpot != null)
                {
                    if (IsShy(agent))
                    {
                        int watchers = CountDanceWatchers(agent);
                        if (watchers > ShyMaxWatchers)
                        {
                            ShyDanceDeclines++;
                            _shyDanceCooldownUntil[agent.Id] = now + ShyDanceCooldownMinutes;
                            ShyDeclinedDance?.Invoke(agent, watchers);
                            var cab = FindOpenCabinet(agent);
                            return cab != null
                                ? Decision.GoTo(cab).Because("Too many people watching to dance: going to the arcade cabinet")
                                : Decision.Idle.Because("Too many people watching to dance right now");
                        }
                        if (IsShyDanceCooled(agent, now))
                            return null;
                    }
                    return Decision.GoTo(openSpot).Because("In the mood to dance: heading to the dance floor");
                }
            }

            // E. Play a cabinet solo.
            if (roll < 0.92f)
            {
                var cab = FindOpenCabinet(agent);
                if (cab != null)
                    return Decision.GoTo(cab).Because("Fancy a round on the arcade cabinet");
            }

            return null;
        }

        Decision FallbackArcadeActivity(AgentSim agent, float now, string reason)
        {
            var cab = FindOpenCabinet(agent);
            if (cab != null)
                return Decision.GoTo(cab).Because(reason + ": going to the arcade cabinet");
            var dance = FindOpenDanceSpot(agent);
            if (dance != null && (!IsShy(agent) || (CountDanceWatchers(agent) <= ShyMaxWatchers && !IsShyDanceCooled(agent, now))))
                return Decision.GoTo(dance).Because(reason + ": heading to the dance floor");
            return Decision.Idle.Because(reason);
        }

        Decision FitArcadeReason(AgentSim agent, Decision decision)
        {
            string r = decision.Reason;
            if (string.IsNullOrEmpty(r))
                return decision;

            bool hasWork = r.IndexOf("work", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           r.IndexOf("desk", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!hasWork)
                return decision;

            bool badly = agent.Needs.Get(NeedType.Productivity) < 30f;
            if (decision.Action == ActionType.GoToObject && decision.Object != null)
            {
                switch (decision.Object.Type)
                {
                    case OfficeObject.Cabinet:
                        return decision.Because(badly
                            ? "Restless for a game: going to the arcade cabinet"
                            : "In the mood for a game: going to the arcade cabinet", decision.Memory);
                    case OfficeObject.AirHockey:
                        return decision.Because(badly
                            ? "Itching for a match: heading to the air hockey table"
                            : "Up for a match at the air hockey table", decision.Memory);
                    case OfficeObject.DanceFloor:
                        return decision.Because(badly
                            ? "Need to move around: heading to the dance floor"
                            : "In the mood to dance: heading to the dance floor", decision.Memory);
                    default:
                        return decision.Because($"Looking for something to do: going to the {decision.Object.DisplayName.ToLowerInvariant()}", decision.Memory);
                }
            }
            return decision.Because("Restless for something to do, but everything is busy", decision.Memory);
        }

        // --- Lifecycle hooks ---

        void OnInteractionStarted(AgentSim agent, OfficeObject obj)
        {
            if (obj == null)
                return;

            if (obj.Type == OfficeObject.Cabinet)
            {
                _cabinetSessionIds[agent] = ++_sessionCounter;
                return;
            }

            if (obj.Type == OfficeObject.DanceFloor)
            {
                var session = new DanceSession { Dancer = agent, Spot = obj };
                // Link with anyone already dancing on another tile right now.
                foreach (var other in _dancers)
                {
                    if (other.Dancer != agent)
                    {
                        other.Partners.Add(agent);
                        session.Partners.Add(other.Dancer);
                    }
                }
                _dancers.Add(session);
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
                slot.WaitedMinutes = 0f;
                slot.Resolved = false;
            }
            else if (!slot.HasActive && slot.Waiter == null)
            {
                // First player arrived: hold their timer until an opponent arrives or wait expires.
                slot.Waiter = agent;
                slot.WaitStation = obj;
                slot.WaitedMinutes = 0f;
                slot.Resolved = false;
            }
        }

        void OnInteractionFinished(AgentSim agent, OfficeObject obj)
        {
            if (obj == null)
                return;

            if (obj.Type == OfficeObject.Cabinet)
            {
                _cabinetSessionIds.Remove(agent);
                return;
            }

            if (obj.Type == OfficeObject.DanceFloor)
            {
                FinishDance(agent);
                return;
            }

            var slot = SlotOf(obj);
            if (slot == null || !slot.HasActive)
                return;
            if (slot.PlayerA != agent && slot.PlayerB != agent)
                return;

            if (!slot.Resolved)
            {
                slot.Resolved = true;
                AgentSim a = slot.PlayerA, b = slot.PlayerB;
                slot.PlayerA = null;
                slot.PlayerB = null;
                ResolveMatch(a, b, obj);
            }
        }

        void OnInteractionCancelled(AgentSim agent, OfficeObject obj)
        {
            if (obj == null)
                return;

            if (obj.Type == OfficeObject.Cabinet)
            {
                _cabinetSessionIds.Remove(agent);
                return;
            }

            if (obj.Type == OfficeObject.DanceFloor)
            {
                _dancers.RemoveAll(d => d.Dancer == agent);
                return;
            }

            var slot = SlotOf(obj);
            if (slot == null)
                return;

            if (slot.Waiter == agent)
            {
                slot.Waiter = null;
                slot.WaitStation = null;
                slot.WaitedMinutes = 0f;
            }
            else if (slot.HasActive && (slot.PlayerA == agent || slot.PlayerB == agent))
            {
                AgentSim partner = slot.PlayerA == agent ? slot.PlayerB : slot.PlayerA;
                slot.PlayerA = null;
                slot.PlayerB = null;
                slot.Resolved = true;
                if (partner != null && partner.UsingObject != null && slot.Contains(partner.UsingObject))
                    partner.Execute(Decision.Idle.Because("Air hockey cut short"));
            }
        }

        internal void Tick(float simDelta)
        {
            TickMatchWaits(simDelta);
            TickCabinetWatches();
        }

        void TickMatchWaits(float simDelta)
        {
            float now = _sim.Clock.GameMinutes;
            for (int i = 0; i < _matches.Count; i++)
            {
                var slot = _matches[i];
                if (slot.Waiter == null)
                    continue;
                var waiter = slot.Waiter;
                if (waiter.UsingObject != slot.WaitStation)
                {
                    slot.Waiter = null;
                    slot.WaitStation = null;
                    slot.WaitedMinutes = 0f;
                    continue;
                }
                slot.WaitedMinutes += simDelta;
                if (slot.WaitedMinutes < AirHockeyWaitMinutes)
                    continue;

                // Wait timed out: say something, leave, and cool down so they do not come straight back.
                slot.Waiter = null;
                slot.WaitStation = null;
                slot.WaitedMinutes = 0f;
                MatchesTimedOut++;
                _noSoloWaitUntil[waiter.Id] = now + SoloWaitCooldownMinutes;
                Say(waiter, "airHockeyNoShow", "", "");
                waiter.Execute(Decision.Idle.Because("Nobody came for air hockey"));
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
                    if (!CanWatchSession(watcher, player, cabinet, now))
                        continue;
                    CompleteCabinetWatch(watcher, player, cabinet, now);
                }
            }
        }

        void CompleteCabinetWatch(AgentSim watcher, AgentSim player, OfficeObject cabinet, float now)
        {
            if (!CanWatchSession(watcher, player, cabinet, now))
                return;
            string key = SessionKey(watcher, player, cabinet);
            _commentedSessions.Add(key);
            _nextWatchAt[watcher.Id] = now + WatchCommentCooldownMinutes;
            watcher.FaceToward(player.Position);
            watcher.Needs.Restore(NeedType.Social, WatchSocialBonus);
            player.Needs.Restore(NeedType.Social, WatchSocialBonus);
            CabinetComments++;
            Say(watcher, "watch", player.Personality.Name, "");
            CabinetWatched?.Invoke(watcher, player, cabinet);
        }

        void FinishDance(AgentSim agent)
        {
            var session = _dancers.Find(d => d.Dancer == agent);
            if (session == null)
                return;
            _dancers.Remove(session);

            if (session.Partners.Count == 0)
            {
                SoloDances++;
                if (Chance(0.25f))
                    Say(agent, "dance", "", "");
                return;
            }

            SharedDances++;
            agent.Needs.Restore(NeedType.Social, SharedDanceSocialBonus);
            float now = _sim.Clock.GameMinutes;
            AgentSim firstPartner = null;
            foreach (var partner in session.Partners)
            {
                firstPartner ??= partner;
                var rel = agent.Relationships.With(partner.Name);
                rel.Interactions++;
                rel.LastInteractionMinutes = now;
                rel.Affinity = Mathf.Clamp(rel.Affinity + 2f, -100f, 100f);
                rel.Trust = Mathf.Clamp(rel.Trust + 0.5f, 0f, 100f);
                rel.Familiarity = Mathf.Clamp(rel.Familiarity + 1.5f, 0f, 100f);
                DancedTogether?.Invoke(agent, partner);
            }
            if (firstPartner != null && Chance(0.45f))
                Say(agent, "dance", firstPartner.Personality.Name, "");
        }

        void ResolveMatch(AgentSim a, AgentSim b, OfficeObject station)
        {
            MatchesCompleted++;
            float now = _sim.Clock.GameMinutes;

            float aChance = Mathf.Clamp(0.5f + (a.Personality.Conscientiousness - b.Personality.Conscientiousness) * 0.15f, 0.35f, 0.65f);
            bool aWins = Chance(aChance);
            AgentSim winner = aWins ? a : b;
            AgentSim loser = aWins ? b : a;

            var loserRel = loser.Relationships.With(winner.Name);
            float loserWarmth = SocialMemory.Warmth(loser, winner, now);
            bool isRival = loserWarmth < -10f || loserRel.Affinity < -5f;
            bool isFriend = !isRival && (loserWarmth > 20f || loserRel.Affinity > 15f);
            bool blunt = loser.Personality.Agreeableness < 0.45f;
            bool isSoreLoser = blunt || isRival || (loser.Personality.Neuroticism > 0.65f && Chance(0.5f));

            // Replace any prior air-hockey score memory against the same opponent so memory never floods.
            float winStrength = isRival ? 3.5f : 2.5f;
            float loseStrength = isRival
                ? (blunt ? -5.5f : -4.5f)
                : isFriend
                    ? (blunt ? -1.8f : -1.0f)
                    : (blunt ? -3.0f : -2.0f);

            var winMem = new Memory(MemoryKind.WonMatch, loser.Id, winStrength, now, "air hockey");
            winner.Memories.Replace(m => m.Who == loser.Id && (m.Kind == MemoryKind.WonMatch || m.Kind == MemoryKind.LostMatch), winMem);
            _sim.RaiseRemembered(winner, winMem);

            var loseMem = new Memory(MemoryKind.LostMatch, winner.Id, loseStrength, now, "air hockey");
            loser.Memories.Replace(m => m.Who == winner.Id && (m.Kind == MemoryKind.WonMatch || m.Kind == MemoryKind.LostMatch), loseMem);
            _sim.RaiseRemembered(loser, loseMem);

            // Relationship balance: friends stay friends over a week; losing to a rival stings.
            var winRel = winner.Relationships.With(loser.Name);
            winRel.Interactions++;
            winRel.LastInteractionMinutes = now;
            winRel.Affinity = Mathf.Clamp(winRel.Affinity + (isRival ? 0.5f : 2.0f), -100f, 100f);
            winRel.Trust = Mathf.Clamp(winRel.Trust + (isRival ? -0.5f : 1.0f), 0f, 100f);
            winRel.Familiarity = Mathf.Clamp(winRel.Familiarity + 2.0f, 0f, 100f);

            loserRel.Interactions++;
            loserRel.LastInteractionMinutes = now;
            float loserAffinityDelta = isRival ? -2.5f : isFriend ? 2.0f : (blunt ? -0.5f : 1.0f);
            float loserTrustDelta = isRival ? -1.5f : isFriend ? 1.0f : 0.5f;
            loserRel.Affinity = Mathf.Clamp(loserRel.Affinity + loserAffinityDelta, -100f, 100f);
            loserRel.Trust = Mathf.Clamp(loserRel.Trust + loserTrustDelta, 0f, 100f);
            loserRel.Familiarity = Mathf.Clamp(loserRel.Familiarity + 2.0f, 0f, 100f);

            winner.Reasons.Add(new Reason($"Beat {loser.Personality.Name} at air hockey", now, winMem));
            loser.Reasons.Add(new Reason($"Lost to {winner.Personality.Name} at air hockey", now, loseMem));

            Say(winner, "airHockeyWin", loser.Personality.Name, "");
            Say(loser, isSoreLoser ? "airHockeyLossSore" : "airHockeyLossFriend", winner.Personality.Name, isRival ? "hostile" : "");

            MatchFinished?.Invoke(winner, loser, station);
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

        OfficeObject FindOpenCabinet(AgentSim self)
        {
            var open = new List<OfficeObject>();
            for (int i = 0; i < _cabinets.Count; i++)
            {
                var cab = _cabinets[i];
                if (cab.IsAvailable && !_sim.Privacy.IsOffLimits(self, cab.UsePoint) && !IsEndClaimed(cab, self, out _))
                    open.Add(cab);
            }
            return open.Count > 0 ? open[_rng.Next(open.Count)] : null;
        }

        OfficeObject FindOpenDanceSpot(AgentSim self)
        {
            var open = new List<OfficeObject>();
            for (int i = 0; i < _danceSpots.Count; i++)
            {
                var spot = _danceSpots[i];
                if (spot.IsAvailable && !_sim.Privacy.IsOffLimits(self, spot.UsePoint) && !IsEndClaimed(spot, self, out _))
                    open.Add(spot);
            }
            return open.Count > 0 ? open[_rng.Next(open.Count)] : null;
        }

        AgentSim FindOtherDancer(AgentSim self)
        {
            for (int i = 0; i < _dancers.Count; i++)
                if (_dancers[i].Dancer != self && _dancers[i].Dancer.UsingObject == _dancers[i].Spot)
                    return _dancers[i].Dancer;
            return null;
        }

        bool IsShyDanceCooled(AgentSim agent, float now) =>
            _shyDanceCooldownUntil.TryGetValue(agent.Id, out float until) && now < until;

        bool TryStartCabinetWatch(AgentSim watcher, float now, out Decision decision)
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
                if (player == watcher || cabinet == null || cabinet.Type != OfficeObject.Cabinet)
                    continue;
                if (SocialMemory.KeepsAway(watcher, player, now) != null)
                    continue;
                if (!CanWatchSession(watcher, player, cabinet, now))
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
            decision = Decision.Idle.Because($"Watching {pick.player.Personality.Name} at the arcade cabinet");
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

        bool CanWatchSession(AgentSim watcher, AgentSim player, OfficeObject cabinet, float now)
        {
            if (_nextWatchAt.TryGetValue(watcher.Id, out float ready) && now < ready)
                return false;
            return !_commentedSessions.Contains(SessionKey(watcher, player, cabinet));
        }

        string SessionKey(AgentSim watcher, AgentSim player, OfficeObject cabinet)
        {
            _cabinetSessionIds.TryGetValue(player, out int sessionId);
            return $"{watcher.Id}>{player.Id}@{cabinet.Id}#{sessionId}";
        }

        void DropWatchIntent(AgentSim watcher) => _watches.RemoveAll(w => w.Watcher == watcher);

        float NextFloat() => (float)_rng.NextDouble();
        bool Chance(float probability) => NextFloat() < probability;
    }
}
