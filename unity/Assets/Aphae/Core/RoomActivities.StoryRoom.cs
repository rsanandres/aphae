using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>How somebody at the round table takes an idea.</summary>
    public enum PitchAnswer { Builds, ShootsDown, Reacts }

    /// <summary>
    /// What people do in the Story room, where they make up the show. At the
    /// round table one pitches and the others answer one at a time: a friend
    /// builds on it, a rival shoots it down. On the wall they pin cards and
    /// move each other's, which the owner may notice. At a desk they write,
    /// or get stuck and go to look at the wall or sit with the others.
    /// </summary>
    public sealed partial class RoomActivities
    {
        const float SharedPitchSocialBonus = 8f;
        const float SharedWallSocialBonus = 4f;
        const float PitchWarmth = 0.05f;
        /// <summary>How long somebody sits at the round table on their own before they give up, in game minutes.</summary>
        public const float PitchWaitMinutes = 15f;
        /// <summary>From one line at the table to the next. A bubble stays up for three minutes.</summary>
        public const float TableLineGap = 3.5f;
        /// <summary>Once two are at the table a third has this long to sit down before somebody starts.</summary>
        const float PitchAfter = 2f;
        /// <summary>How long it takes somebody to think of another idea worth pitching, in game minutes.</summary>
        const float NextIdeaAfter = 780f;
        const float FriendBuilds = 0.75f, OthersBuild = 0.3f;
        const float RivalShoots = 0.85f, CrossShoots = 0.6f;
        /// <summary>It takes less than anywhere else to say no to an idea: this much left of a bad memory, in how it feels now.</summary>
        const float SoreAtTheTable = -2.5f;
        const float RivalShot = -1.5f, RivalShotTrust = -1f, CrossShot = -0.75f;
        const float RivalShotFelt = -4.5f;    // enough to bring up in the booth
        const float CrossShotFelt = -3f;
        const float ShotTheirsFelt = -1.2f;   // whoever does it thinks less about it
        const float BuiltFelt = 1.6f, BuiltTheirsFelt = 1.1f;

        /// <summary>How long after getting to the wall somebody does what they came for, in game minutes.</summary>
        const float CardAfter = 5f;
        const float NoticeAfter = 1.5f;
        const float NoticeAtTheWall = 0.8f, NoticeFromTheTable = 0.4f;
        const float PutsBack = 0.12f, Pins = 0.45f, Moves = 0.18f; // what is left of it they stare
        const float CardGrudge = -0.5f;
        const float CardGrudgeFelt = -2.8f;

        /// <summary>How often a piece of writing gets stuck, and when, in game minutes.</summary>
        const float StuckChance = 0.3f;
        const float StuckAfter = 25f;
        /// <summary>Somebody who got stuck looks for help for this long. After that, or after one try, they have let go of it.</summary>
        const float StuckMinutes = 30f;
        const float ProudOfIt = 0.3f;

        /// <summary>Somebody with only one thing to say about their own card or page keeps it to themselves for this long, in game minutes.</summary>
        const float OnlyLineAgainAfter = 720f;

        internal sealed class Pitch
        {
            public AgentSim Who;
            public readonly List<AgentSim> ToAnswer = new List<AgentSim>();
            public float NextAt;
        }

        internal sealed class Writing
        {
            public float StuckAt = float.PositiveInfinity;
            public bool IsStuck;
        }

        readonly Circle _pitches, _wall;
        readonly HashSet<Session> _heardPitch = new HashSet<Session>(), _hasPitched = new HashSet<Session>(), _lookedUp = new HashSet<Session>(), _didTheirCard = new HashSet<Session>();
        readonly Dictionary<Session, float> _atTheWallSince = new Dictionary<Session, float>();
        readonly Dictionary<AgentSim, Writing> _writing = new Dictionary<AgentSim, Writing>();
        readonly Dictionary<string, float> _nextIdeaAt = new Dictionary<string, float>();
        readonly Dictionary<string, float> _stuckUntil = new Dictionary<string, float>();
        readonly Dictionary<(string, string), string> _lastSaid = new Dictionary<(string, string), string>();
        readonly Dictionary<(string, string), float> _saidAt = new Dictionary<(string, string), float>();
        readonly List<Session> _atTable = new List<Session>();
        readonly Dictionary<string, List<string>> _ideasLeft = new Dictionary<string, List<string>>();
        Pitch _pitch;
        AgentSim _waitsToPitch;
        float _waitedToPitch, _nextPitchInvite, _tableFreeAt, _wallFreeAt;

        bool IsStoryRoom => _pitches != null || _wall != null;

        /// <summary>The cards on the wall, or null in a room without one. A view only draws them.</summary>
        public CardWall Cards { get; private set; }

        public int Pitches { get; private set; }
        public int PitchesNobodyCameFor { get; private set; }
        public int PitchesShotDown { get; private set; }
        public int CardGrudges { get; private set; }
        public bool IsStuck(AgentSim agent) => _writing.TryGetValue(agent, out var writing) && writing.IsStuck;
        public event Action<AgentSim, Card, bool> CardPlaced;
        public int TimesStuck { get; private set; }

        /// <summary>Somebody at the round table said an idea.</summary>
        public event Action<AgentSim> Pitched;
        /// <summary>One answer to it: who pitched, who answered, and how.</summary>
        public event Action<AgentSim, AgentSim, PitchAnswer> PitchAnswered;
        /// <summary>Somebody found their card moved: the owner, who moved it, and whether they mind.</summary>
        public event Action<AgentSim, AgentSim, bool> CardMissed;

        /// <summary>Everybody is in. Each of them has one card up already.</summary>
        internal void OpenTheRoom()
        {
            if (_wall == null || Cards != null)
                return;
            Cards = new CardWall();
            foreach (var agent in _sim.Agents)
                Cards.Pin(agent.Id, _rng);
        }

        // --- Deciding ---

        Decision DecideInTheStoryRoom(AgentSim agent, Func<AgentSim, Decision> inner)
        {
            float now = _sim.Clock.GameMinutes;
            float urgent = agent.Needs.Get(agent.Needs.MostUrgent());

            // One try, and only with nothing that needs seeing to. Then they have let go of it.
            bool stuck = _stuckUntil.TryGetValue(agent.Id, out float until) && now < until;
            _stuckUntil.Remove(agent.Id);
            if (stuck && urgent > 55f && !_sim.Privacy.IsConfessing(agent))
            {
                var help = LookForHelp(agent, now);
                if (help.HasValue)
                    return help.Value;
            }

            Decision decision = inner(agent);

            // Nobody at the table or the wall gets up for a chat, so go and share what they are doing.
            if (decision.Action == ActionType.TalkToAgent && decision.Agent != null)
            {
                decision = JoinAtThePool(agent, decision, now);
                if (decision.Action == ActionType.TalkToAgent && decision.Memory == null && urgent > 70f && Chance(agent.Relationships.With(decision.Agent.Name).Affinity > OldFriends ? WorkOverOldFriends : WorkOverChat))
                    decision = PickInTheStoryRoom(agent, decision, now) ?? decision;
            }

            if (decision.Action == ActionType.GoToObject && decision.Object != null && CircleOf(decision.Object) == _pitches && !WorthPitching(agent, now))
            {
                var spot = FindOpen(agent, _wall?.Spots);
                decision = spot != null ? Decision.GoTo(spot).Because("Nobody is free for a pitch: looking at the card wall", decision.Memory) : Decision.Idle.Because("Nobody is free for a pitch");
            }

            if ((decision.Action == ActionType.Idle || decision.Action == ActionType.Wander) && urgent > 55f && !_sim.Privacy.IsConfessing(agent) && Chance(FancySomething))
                decision = PickInTheStoryRoom(agent, decision, now) ?? decision;
            return decision;
        }

        /// <summary>How often someone who only fancied a chat does something for the show instead, and with a close friend.</summary>
        const float WorkOverChat = 0.42f, WorkOverOldFriends = 0.6f;

        Decision? LookForHelp(AgentSim agent, float now)
        {
            var partner = FindOtherAt(agent, _pitches);
            if (partner != null && SocialMemory.KeepsAway(agent, partner, now) == null && Chance(0.5f))
            {
                var seat = FindOpen(agent, _pitches.Spots);
                if (seat != null)
                    return Decision.GoTo(seat).Because("Stuck: sitting with the others for ideas");
            }
            var spot = FindOpen(agent, _wall?.Spots);
            return spot != null ? Decision.GoTo(spot).Because("Stuck: going to stare at the card wall") : (Decision?)null;
        }

        bool HasAnIdea(AgentSim agent, float now) => !_nextIdeaAt.TryGetValue(agent.Id, out float at) || now >= at;

        // Somebody is there, or has an idea and would be heard.
        bool WorthPitching(AgentSim agent, float now)
        {
            foreach (var spot in _pitches.Spots)
                if (IsEndClaimed(spot, agent, out _))
                    return true;
            return HasAnIdea(agent, now) && !IsOnSoloWaitCooldown(agent) && SomeoneMightPlay(agent, now);
        }

        Decision? PickInTheStoryRoom(AgentSim agent, Decision current, float now)
        {
            // Keep avoidance reasons intact when someone was specifically avoiding another person.
            if (current.Memory != null)
                return null;

            float roll = NextFloat();

            // Go where somebody already is.
            if (roll < 0.4f)
            {
                foreach (var circle in _circles)
                {
                    var partner = FindOtherAt(agent, circle);
                    if (partner == null || SocialMemory.KeepsAway(agent, partner, now) != null)
                        continue;
                    var beside = FindFancied(agent, circle, now);
                    if (beside != null)
                        return Decision.GoTo(beside).Because($"Joining {CastNames.Of(partner)} {Where(circle)}");
                }
            }
            if (roll < 0.65f && _pitches != null && WorthPitching(agent, now))
            {
                var seat = FindFancied(agent, _pitches, now);
                if (seat != null)
                    return Decision.GoTo(seat).Because("Got an idea: going to the round table");
            }
            if (roll < 0.8f)
            {
                var spot = FindFancied(agent, _wall, now);
                if (spot != null)
                    return Decision.GoTo(spot).Because("Having a look at the card wall");
            }
            if (roll < 0.9f)
            {
                var pouf = FindFancied(agent, _table, now);
                if (pouf != null)
                    return Decision.GoTo(pouf).Because("A drink at the low table");
            }
            return null;
        }

        // --- Being there ---

        void TickTheStoryRoom(float simDelta)
        {
            if (!IsStoryRoom)
                return;
            float now = _sim.Clock.GameMinutes;
            if (_pitches != null)
                TickTheTable(simDelta, now);
            if (Cards != null)
                TickTheWall(now);
            // In cast order: the order of a dictionary is not the same again after a load.
            foreach (var agent in _sim.Agents)
            {
                if (!_writing.TryGetValue(agent, out var writing) || writing.IsStuck || now < writing.StuckAt)
                    continue;
                writing.IsStuck = true;
                TimesStuck++;
                SayFresh(agent, "stuck", "", "");
            }
        }

        void SayFresh(AgentSim speaker, string key, string otherName, string tone)
        {
            // Not what they said the last time, where there is anything else to say.
            var pool = _place?.Activity(speaker.Id, key);
            _lastSaid.TryGetValue((speaker.Id, key), out string last);
            string line = pool != null && pool.Count > 0 ? pool[_rng.Next(pool.Count)] : FallbackLine(key);
            if (line == last && pool != null && pool.Count > 1)
            {
                int i = 0;
                while (pool[i] != line)
                    i++;
                line = pool[(i + 1 + _rng.Next(pool.Count - 1)) % pool.Count];
            }
            float now = _sim.Clock.GameMinutes;
            bool isToThemselves = string.IsNullOrEmpty(otherName) && key != "pitchNoShow";
            if (isToThemselves && line == last && now - _saidAt[(speaker.Id, key)] < OnlyLineAgainAfter)
                return;
            _lastSaid[(speaker.Id, key)] = line;
            _saidAt[(speaker.Id, key)] = now;
            Remarked?.Invoke(speaker, string.IsNullOrEmpty(otherName) ? line : line.Replace("{other}", otherName), tone);
        }

        // --- The round table ---

        static bool IsSitting(Session session) => session.Who.UsingObject == session.Spot;

        // Waiting for somebody to come, or with a pitch still going round when they would have got up.
        bool IsKeptAtTheTable(AgentSim agent)
        {
            if (_waitsToPitch == agent)
                return true;
            return _pitch != null && (_pitch.Who == agent || _pitch.ToAnswer.Contains(agent)) && agent.InteractTimer >= agent.InteractDuration - 0.25f;
        }

        void TickTheTable(float simDelta, float now)
        {
            _atTable.Clear();
            foreach (var session in _sessions)
                if (session.Circle == _pitches && IsSitting(session))
                    _atTable.Add(session);

            if (_pitch != null)
            {
                GoRoundTheTable(now);
                return;
            }
            if (_atTable.Count != 1 || _heardPitch.Contains(_atTable[0]) || !HasAnIdea(_atTable[0].Who, now))
                _waitsToPitch = null;
            else
            {
                WaitForSomebody(_atTable[0].Who, simDelta, now);
                return;
            }
            if (_atTable.Count < 2 || now < _tableFreeAt)
                return;

            foreach (var session in _atTable)
            {
                if (!_lookedUp.Add(session) || !Chance(NoticeFromTheTable) || !MissACard(session.Who, now))
                    continue;
                _tableFreeAt = now + TableLineGap;
                return;
            }
            // Whoever has been there longest, has an idea and has not had a turn. Nobody starts just as they are getting up.
            var next = _atTable.Find(s => !_hasPitched.Contains(s) && HasAnIdea(s.Who, now) && s.Who.InteractTimer < s.Who.InteractDuration - 1f);
            if (next == null)
                return;
            _hasPitched.Add(next);
            _pitch = new Pitch { Who = next.Who, NextAt = now + TableLineGap };
            foreach (var session in _atTable)
            {
                _heardPitch.Add(session);
                if (session != next)
                    _pitch.ToAnswer.Add(session.Who);
            }
            _nextIdeaAt[next.Who.Id] = now + NextIdeaAfter;
            Pitches++;
            next.Who.Reasons.Add(new Reason("Pitching an idea at the round table", now));
            Remarked?.Invoke(next.Who, NextIdea(next.Who), "");
            Pitched?.Invoke(next.Who);
        }

        // All of somebody's ideas once, in an order of their own, before one comes back. Never the same one twice running.
        string NextIdea(AgentSim who)
        {
            if (!_ideasLeft.TryGetValue(who.Id, out var left))
                _ideasLeft[who.Id] = left = new List<string>();
            _lastSaid.TryGetValue((who.Id, "pitch"), out string last);
            if (left.Count == 0)
            {
                left.AddRange(_place?.Activity(who.Id, "pitch") ?? Array.Empty<string>());
                if (left.Count == 0)
                    return FallbackLine("pitch");
                for (int i = left.Count - 1; i > 0; i--)
                {
                    int j = _rng.Next(i + 1);
                    (left[i], left[j]) = (left[j], left[i]);
                }
                if (left.Count > 1 && left[0] == last)
                    (left[0], left[left.Count - 1]) = (left[left.Count - 1], left[0]);
            }
            string idea = left[0];
            left.RemoveAt(0);
            _lastSaid[(who.Id, "pitch")] = idea;
            return idea;
        }

        void WaitForSomebody(AgentSim who, float simDelta, float now)
        {
            if (_waitsToPitch != who)
            {
                _waitsToPitch = who;
                _waitedToPitch = 0f;
                _nextPitchInvite = InviteEveryMinutes;
            }
            _tableFreeAt = now + PitchAfter;
            _waitedToPitch += simDelta;
            // Somebody is on their way over: nobody walks off just before they get here.
            foreach (var spot in _pitches.Spots)
                if (IsEndClaimed(spot, who, out _))
                    return;
            if (_waitedToPitch >= PitchWaitMinutes)
            {
                _waitsToPitch = null;
                PitchesNobodyCameFor++;
                _noSoloWaitUntil[who.Id] = now + SoloWaitCooldownMinutes;
                SayFresh(who, "pitchNoShow", "", "");
                who.Execute(Decision.Idle.Because("Nobody came to hear a pitch"));
            }
            else if (_waitedToPitch >= _nextPitchInvite)
            {
                _nextPitchInvite += InviteEveryMinutes;
                var free = FindSomeoneIdle(who, now);
                var seat = free != null && !HadEnough(free, _pitches, now) && Chance(InviteChance) ? FindOpen(free, _pitches.Spots) : null;
                if (seat != null)
                    free.Execute(Decision.GoTo(seat).Because($"Joining {CastNames.Of(who)} at the round table"));
            }
        }

        bool IsAtTheTable(AgentSim agent) => _atTable.Exists(s => s.Who == agent);

        // One answer at a time. Whoever was called away gives none, and with the one who pitched gone nobody does.
        void GoRoundTheTable(float now)
        {
            if (!IsAtTheTable(_pitch.Who))
            {
                _pitch = null;
                return;
            }
            _pitch.ToAnswer.RemoveAll(who => !IsAtTheTable(who));
            if (now < _pitch.NextAt)
                return;
            if (_pitch.ToAnswer.Count == 0)
            {
                _pitch = null;
                _tableFreeAt = now + 1f;
                return;
            }
            var next = _pitch.ToAnswer[0];
            _pitch.ToAnswer.RemoveAt(0);
            _pitch.NextAt = now + TableLineGap;
            _tableFreeAt = now + TableLineGap;
            Answer(next, _pitch.Who, now);
        }

        void Answer(AgentSim from, AgentSim pitcher, float now)
        {
            var theirs = from.Relationships.With(pitcher.Name);
            var feeling = pitcher.Relationships.With(from.Name);
            bool isRival = SocialMemory.Warmth(from, pitcher, now, IsOnlyPlay) < -10f || theirs.Affinity < RivalAffinity;
            bool isCross = isRival || IsCross(from, pitcher, now, SoreAtTheTable);
            PitchAnswer answer = isCross
                ? Chance(isRival ? RivalShoots : CrossShoots) ? PitchAnswer.ShootsDown : PitchAnswer.Reacts
                : Chance(theirs.Affinity > 15f ? FriendBuilds : OthersBuild) ? PitchAnswer.Builds : PitchAnswer.Reacts;

            foreach (var one in new[] { theirs, feeling })
            {
                one.Interactions++;
                one.LastInteractionMinutes = now;
                one.Familiarity = Mathf.Clamp(one.Familiarity + 1f, 0f, 100f);
            }
            string pitcherName = CastNames.Of(pitcher), name = CastNames.Of(from);
            switch (answer)
            {
                case PitchAnswer.Builds:
                    foreach (var one in new[] { theirs, feeling })
                        if (one.Affinity >= RivalAffinity)
                            one.Affinity = Mathf.Clamp(one.Affinity + PitchWarmth, -100f, 100f);
                    pitcher.Reasons.Add(new Reason($"{name} built on my idea", now, KeepScore(pitcher, new Memory(MemoryKind.BuiltOnMine, from.Id, BuiltFelt, now))));
                    from.Reasons.Add(new Reason($"Built on {pitcherName}'s idea", now, KeepScore(from, new Memory(MemoryKind.BuiltOnTheirs, pitcher.Id, BuiltTheirsFelt, now))));
                    SayFresh(from, "build", pitcherName, "");
                    break;
                case PitchAnswer.ShootsDown:
                    PitchesShotDown++;
                    feeling.Affinity = Mathf.Clamp(feeling.Affinity + (isRival ? RivalShot : CrossShot), -100f, 100f);
                    if (isRival)
                        feeling.Trust = Mathf.Clamp(feeling.Trust + RivalShotTrust, 0f, 100f);
                    pitcher.Reasons.Add(new Reason($"{name} shot my idea down", now, KeepScore(pitcher, new Memory(MemoryKind.ShotMineDown, from.Id, isRival ? RivalShotFelt : CrossShotFelt, now))));
                    from.Reasons.Add(new Reason($"Shot {pitcherName}'s idea down", now, KeepScore(from, new Memory(MemoryKind.ShotTheirsDown, pitcher.Id, ShotTheirsFelt, now))));
                    SayFresh(from, "shootDown", pitcherName, "hostile");
                    break;
                default:
                    SayFresh(from, "react", pitcherName, "");
                    break;
            }
            PitchAnswered?.Invoke(pitcher, from, answer);
        }

        // --- The card wall ---

        void TickTheWall(float now)
        {
            for (int i = 0; i < _sessions.Count; i++)
            {
                var session = _sessions[i];
                if (session.Circle != _wall || !IsSitting(session) || now < _wallFreeAt)
                    continue;
                if (!_atTheWallSince.TryGetValue(session, out float since))
                    _atTheWallSince[session] = since = now;
                if (now >= since + NoticeAfter && _lookedUp.Add(session) && Chance(NoticeAtTheWall) && MissACard(session.Who, now))
                    _wallFreeAt = now + TableLineGap;
                else if (now >= since + CardAfter && _didTheirCard.Add(session))
                {
                    _wallFreeAt = now + TableLineGap;
                    DoACard(session.Who, now);
                }
            }
        }

        void DoACard(AgentSim agent, float now)
        {
            float roll = NextFloat();
            if (roll < PutsBack)
            {
                var astray = Cards.Pick(_rng, card => card.Owner != agent.Id && card.MovedBy != null && Cards.IsFree(card.Home));
                if (astray != null)
                {
                    PutRight(astray);
                    Cards.PutBack(astray);
                    CardPlaced?.Invoke(agent, astray, false);
                    agent.Reasons.Add(new Reason($"Put {NameOf(astray.Owner)}'s card back", now));
                    SayFresh(agent, "putBack", NameOf(astray.Owner), "");
                    return;
                }
            }
            else if (roll < PutsBack + Pins)
            {
                var old = Cards.OldestOver(agent.Id);
                if (old != null)
                {
                    PutRight(old);
                    Cards.TakeDown(old);
                }
                var pinned = Cards.Pin(agent.Id, _rng);
                CardPlaced?.Invoke(agent, pinned, true);
                agent.Reasons.Add(new Reason("Pinned a card on the wall", now));
                SayFresh(agent, "pin", "", "");
                return;
            }
            else if (roll < PutsBack + Pins + Moves)
            {
                var card = Cards.Pick(_rng, c => c.Owner != agent.Id && c.MovedBy == null);
                if (card != null)
                {
                    Cards.Move(card, agent.Id, _rng);
                    CardPlaced?.Invoke(agent, card, false);
                    agent.Reasons.Add(new Reason($"Moved {NameOf(card.Owner)}'s card", now));
                    SayFresh(agent, "moveCard", NameOf(card.Owner), "");
                    return;
                }
            }
            agent.Reasons.Add(new Reason("Staring at the card wall", now));
            SayFresh(agent, "stare", "", "");
        }

        AgentSim Person(string id)
        {
            foreach (var agent in _sim.Agents)
                if (agent.Id == id)
                    return agent;
            return null;
        }

        string NameOf(string id) => CastNames.Of(Person(id));

        // Back where it was, or gone: nobody stays cross about it.
        void PutRight(Card card)
        {
            if (card.Grudge != null)
                Person(card.Owner).Memories.Forget(card.Grudge);
            card.Grudge = null;
        }

        // Somebody's own card is not where they put it. False when all of them are.
        bool MissACard(AgentSim owner, float now)
        {
            var card = Cards?.Missing(owner.Id);
            if (card == null)
                return false;
            card.Noticed = true;
            var mover = Person(card.MovedBy);
            var feeling = owner.Relationships.With(mover.Name);
            bool minds = SocialMemory.Warmth(owner, mover, now, IsOnlyPlay) < -10f || feeling.Affinity < RivalAffinity || IsCross(owner, mover, now);
            if (minds)
            {
                CardGrudges++;
                feeling.Affinity = Mathf.Clamp(feeling.Affinity + CardGrudge, -100f, 100f);
                card.Grudge = KeepScore(owner, new Memory(MemoryKind.MovedMyCard, mover.Id, CardGrudgeFelt, now));
            }
            owner.Reasons.Add(new Reason($"{CastNames.Of(mover)} moved my card", now, card.Grudge));
            SayFresh(owner, minds ? "cardMovedRival" : "cardMovedFriend", CastNames.Of(mover), minds ? "hostile" : "");
            CardMissed?.Invoke(owner, mover, minds);
            return true;
        }

        // --- The desks ---

        void SitDownToWrite(AgentSim agent)
        {
            var writing = new Writing();
            if (Chance(StuckChance))
                writing.StuckAt = _sim.Clock.GameMinutes + StuckAfter;
            _writing[agent] = writing;
        }

        void GetUpFromWriting(AgentSim agent, bool finished)
        {
            if (!_writing.TryGetValue(agent, out var writing))
                return;
            _writing.Remove(agent);
            if (!finished)
                return;
            if (writing.IsStuck)
                _stuckUntil[agent.Id] = _sim.Clock.GameMinutes + StuckMinutes;
            else if (Chance(ProudOfIt))
                SayFresh(agent, "wrote", "", "");
        }

        // They got up, so nothing of this visit is kept.
        void ForgetVisit(Session session)
        {
            _heardPitch.Remove(session);
            _hasPitched.Remove(session);
            _lookedUp.Remove(session);
            _didTheirCard.Remove(session);
            _atTheWallSince.Remove(session);
            if (_waitsToPitch == session.Who)
                _waitsToPitch = null;
        }
    }
}
