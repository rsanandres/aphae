using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>What an agent has decided to do next.</summary>
    public readonly struct Decision
    {
        public readonly ActionType Action;
        public readonly OfficeObject Object;
        public readonly AgentSim Agent;
        /// <summary>Why, in a few plain words. Null if whoever decided did not say.</summary>
        public readonly string Reason;
        /// <summary>The memory without which the choice would have been different, or null when there is no such single one.</summary>
        public readonly Memory Memory;

        Decision(ActionType action, OfficeObject obj, AgentSim agent, string reason = null, Memory memory = null)
        {
            Action = action;
            Object = obj;
            Agent = agent;
            Reason = reason;
            Memory = memory;
        }

        /// <summary>The same decision, with its reason.</summary>
        public Decision Because(string reason, Memory memory = null) => new Decision(Action, Object, Agent, reason, memory);

        public static Decision Idle => new Decision(ActionType.Idle, null, null);
        public static Decision Wander => new Decision(ActionType.Wander, null, null);
        public static Decision GoTo(OfficeObject obj) => new Decision(ActionType.GoToObject, obj, null);
        public static Decision TalkTo(AgentSim agent) => new Decision(ActionType.TalkToAgent, null, agent);
    }

    /// <summary>
    /// One office worker in the sim: where they are, what they need, and a
    /// small state machine (idle, walking, using an object, talking).
    /// Port of the behaviour in scenes/agents/agent.gd, without the scene.
    /// </summary>
    public sealed class AgentSim
    {
        const float RetargetInterval = 0.5f; // seconds between checks on a moving conversation partner

        readonly Simulation _sim;
        List<Vector2> _path;
        int _waypoint;
        Vector2 _destination;
        int _navVersion;
        float _retargetTimer;
        float _walkedUpFor; // game minutes since they set off to the person they want to talk to
        AgentSim _letsCatchUp; // they gave up walking in a ring, and stand still until this person has got to them
        Vector2 _partnerAt; // where the person to talk to was when the way there was planned
        Vector2 _position;
        OfficeObject _wayObject; // whose way in they are on, or at the end of. It stays theirs until they are back on the floor
        float _along; // how far along that way, in world pixels
        bool _onTheMove; // on the way right now, so nobody else may be where it goes

        public string Id { get; }
        public string Name { get; }
        public PersonalityProfile Personality { get; }
        public Needs Needs { get; } = new Needs();
        public Relationships Relationships { get; internal set; } = new Relationships();
        /// <summary>What the others have done to them lately.</summary>
        public Memories Memories { get; internal set; } = new Memories();
        internal bool InCorner => _sim.InCorner;
        /// <summary>The day it is for them, from 1.</summary>
        public int Day => _sim.Clock.Day;
        /// <summary>Why they did the last few things they did.</summary>
        public ReasonLog Reasons { get; } = new ReasonLog();

        /// <summary>Position on the floor in world pixels.</summary>
        public Vector2 Position
        {
            get => _position;
            set
            {
                bool noPath = OffTheFloor && State == AgentState.Walking && _path == null;
                LetGoOfWay();
                _position = value;
                if (noPath)
                    SetState(AgentState.Idle); // the way was all there was left to walk
            }
        }
        /// <summary>How far above the floor they are, in world units. Only someone on a <see cref="WayIn"/> is.</summary>
        public float Height => OffTheFloor ? _wayObject.Way.HeightAt(_along) : 0f;
        /// <summary>In the water or up on its edge, or on the way there or back.</summary>
        public bool OffTheFloor => _wayObject != null;
        /// <summary>Over the side and down in the water, not on the ladder or the edge.</summary>
        public bool InTheWater => OffTheFloor && _wayObject.Way.OverTheTop(_along);
        /// <summary>Unit direction the agent faces (y is down the screen).</summary>
        public Vector2 Facing { get; private set; } = Vector2.up;
        public AgentState State { get; private set; } = AgentState.Idle;
        public ActionType Action { get; private set; } = ActionType.Idle;
        public OfficeObject TargetObject { get; private set; }
        public AgentSim TargetAgent { get; private set; }
        /// <summary>The object being used right now, if any.</summary>
        public OfficeObject UsingObject => State == AgentState.Interacting ? TargetObject : null;
        public AgentSim TalkingTo { get; private set; }
        public float InteractTimer { get; private set; }
        public float InteractDuration { get; private set; }
        public IReadOnlyList<Vector2> Path => _path;
        /// <summary>Where the current walk ends. Only means something while walking.</summary>
        internal Vector2 Destination => _destination;

        internal AgentSim(Simulation sim, PersonalityProfile personality, Vector2 position)
        {
            _sim = sim;
            Personality = personality;
            Id = personality.Id;
            Name = personality.Name;
            _position = position;
            foreach (var need in NeedTypes.Core)
                Needs.SetDecayRate(need, Config.NeedDecayBase(need) * personality.DecayMultiplier(need));
        }

        /// <summary>How long they have been standing idle, in game minutes.</summary>
        internal float IdleFor { get; private set; }

        float _strolledAt = float.NegativeInfinity;

        /// <summary>Until then, in game minutes, they turn down every chat. Only an episode sets it.</summary>
        internal float QuietUntil;
        public bool KeepsToThemselves => _sim.Clock.GameMinutes < QuietUntil;

        /// <summary>Free to make a new decision (not walking, busy or talking).</summary>
        public bool CanThink => State == AgentState.Idle || State == AgentState.Deciding;

        /// <summary>Ask the brain what to do, if the agent is free to decide.</summary>
        public void RequestThink()
        {
            if (!CanThink)
                return;
            // Setting off again at once would only close the ring again.
            if (_letsCatchUp != null && _letsCatchUp.IsWalkingUpToSomeone && _letsCatchUp.TargetAgent == this)
                return;
            _letsCatchUp = null;
            IdleFor = 0f;
            SetState(AgentState.Deciding);
            var decision = _sim.Brain != null ? _sim.Brain(this) : Decision.Idle;
            if (_sim.Pace != null && decision.Action == ActionType.Wander)
            {
                if (_sim.Clock.GameMinutes < _strolledAt + _sim.Pace.StrollMinutes)
                    decision = Decision.Idle.Because(decision.Memory == null ? decision.Reason?.Split(':')[0] : decision.Reason, decision.Memory); // not "stretching my legs"
                else
                    _strolledAt = _sim.Clock.GameMinutes;
            }
            Execute(decision);
        }

        public void Execute(Decision decision)
        {
            // Whatever was in use is given up first, or its seat would stay taken for good.
            LeaveObjectInUse();
            decision = _sim.Privacy.Allow(this, decision);
            Action = decision.Action;
            TargetObject = decision.Object;
            TargetAgent = decision.Agent;
            _walkedUpFor = 0f;
            _letsCatchUp = null;
            Reasons.Add(new Reason(decision.Reason ?? "No particular reason", _sim.Clock.GameMinutes, decision.Memory));

            switch (decision.Action)
            {
                case ActionType.Wander:
                    var offset = new Vector2(_sim.Range(-Config.WanderRange, Config.WanderRange), _sim.Range(-Config.WanderRange, Config.WanderRange));
                    NavigateTo(_sim.Space.ClearSpot(this, _sim.Office.ClampInside(Position + offset)));
                    break;
                case ActionType.GoToObject when TargetObject != null:
                    NavigateTo(TargetObject.UsePoint);
                    _sim.RaiseActionStarted(this, decision);
                    break;
                case ActionType.TalkToAgent when TargetAgent != null:
                    WalkUpToPartner();
                    _sim.RaiseActionStarted(this, decision);
                    break;
                default:
                    BeIdle();
                    break;
            }
        }

        // Nobody stays in the water with nothing to do there: first they get out.
        void BeIdle()
        {
            if (OffTheFloor)
            {
                _path = null;
                _destination = _wayObject.Way.Floor;
                SetState(AgentState.Walking);
            }
            else
                SetState(AgentState.Idle);
        }

        void NavigateTo(Vector2 destination)
        {
            _destination = destination;
            _path = _sim.Space.WayTo(this, OffTheFloor ? _wayObject.Way.Floor : Position, destination);
            _navVersion = _sim.Pathfinder.Version;
            _waypoint = 0;
            _retargetTimer = 0f;
            if (_path == null || _path.Count == 0)
            {
                _path = null;
                BeIdle();
                return;
            }
            SetState(AgentState.Walking);
        }

        bool IsWalkingUpToSomeone => State == AgentState.Walking && Action == ActionType.TalkToAgent && TargetAgent != null;

        // Whoever they are walking up to is walking up to someone else, and so on, back to them: nobody in
        // there would ever arrive. Who is after them in that ring, or null if they are in none.
        AgentSim AfterThemInARing()
        {
            var last = this;
            for (int i = 0; i < _sim.Agents.Count && last.IsWalkingUpToSomeone; i++)
            {
                if (last.TargetAgent == this)
                    return last;
                last = last.TargetAgent;
            }
            return null;
        }

        // Head for a free place beside them. With no room around them there is no point in going.
        void WalkUpToPartner()
        {
            _partnerAt = TargetAgent.Position;
            Vector2? spot = _sim.Space.TalkSpot(this, TargetAgent);
            // Two who walk up to each other where there is no room would go round each other for good: the first to get there gives up.
            bool there = Vector2.Distance(Position, _partnerAt) < Config.AgentArriveDistance;
            if (spot.HasValue || (TargetAgent.State == AgentState.Walking && !there))
            {
                NavigateTo(spot ?? _partnerAt);
                return;
            }
            TargetAgent = null;
            _path = null;
            BeIdle();
        }

        // Someone set off to confess after this walk began. True when there is nothing left to walk to.
        bool MakeWayForAConfession()
        {
            bool talk = Action == ActionType.TalkToAgent && TargetAgent != null;
            if (talk ? !_sim.Privacy.IsConfessing(TargetAgent) : !_sim.Privacy.IsOffLimits(this, _destination))
                return false;
            if (Action == ActionType.Wander)
                NavigateTo(_sim.Space.ClearSpot(this, _destination));
            else
            {
                Halt();
                BeIdle();
            }
            return State != AgentState.Walking;
        }

        // Nobody stays standing on someone or on a use point, however they came to stop there.
        void StepAsideIfCrowded()
        {
            if (!_sim.Space.IsCrowded(this, Position) && !_sim.Space.IsInTheWay(this))
                return;
            Vector2 spot = _sim.Space.ClearSpot(this, Position);
            if (spot == Position)
                return; // no room anywhere
            Action = ActionType.Wander;
            NavigateTo(spot);
        }

        /// <summary>Advance by game-scaled seconds.</summary>
        public void Tick(float simDelta)
        {
            IdleFor = State == AgentState.Idle ? IdleFor + simDelta : 0f;
            switch (State)
            {
                case AgentState.Idle:
                    StepAsideIfCrowded();
                    break;
                case AgentState.Walking:
                    Walk(simDelta);
                    break;
                case AgentState.Interacting:
                    if (_sim.Activities == null || !_sim.Activities.IsWaiting(this))
                    {
                        InteractTimer += simDelta;
                        if (InteractTimer >= InteractDuration)
                            FinishInteraction();
                    }
                    break;
            }
        }

        void Walk(float simDelta)
        {
            if (OffTheFloor)
            {
                MoveAlongWay(simDelta);
                return;
            }
            if (MakeWayForAConfession())
                return;
            if (Action == ActionType.TalkToAgent && TargetAgent != null)
            {
                // The other person may be walking too: stop when close with room for both, and keep heading for where they are now.
                if (_sim.Space.CanTalkHere(this, TargetAgent))
                {
                    Arrive();
                    return;
                }
                _walkedUpFor += simDelta;
                if (_walkedUpFor >= Config.RingGiveUpAfter)
                {
                    _letsCatchUp = AfterThemInARing();
                    if (_letsCatchUp != null)
                    {
                        Halt();
                        return;
                    }
                }
                _retargetTimer += simDelta;
                bool partnerMoved = _retargetTimer >= RetargetInterval && Vector2.Distance(_partnerAt, TargetAgent.Position) > 8f;
                // Furniture moving changes the way there just as it does for any other walk.
                if (partnerMoved || _navVersion != _sim.Pathfinder.Version)
                {
                    WalkUpToPartner();
                    if (State != AgentState.Walking)
                        return;
                }
            }
            else if (_navVersion != _sim.Pathfinder.Version)
            {
                // Furniture moved: find a new way, to the object's new spot if that is where we were going.
                NavigateTo(Action == ActionType.GoToObject && TargetObject != null ? TargetObject.UsePoint : _destination);
                if (State != AgentState.Walking)
                    return;
            }

            // Someone got there first: stop beside them, not on them.
            // A seat reserved for this person is not someone else getting there first.
            if (Action == ActionType.GoToObject && TargetObject != null && !TargetObject.IsAvailable &&
                !TargetObject.IsOccupiedBy(this) &&
                Vector2.Distance(Position, TargetObject.UsePoint) <= _sim.Space.Settle)
            {
                Arrive();
                return;
            }

            float remaining = Config.AgentMoveSpeed * simDelta;
            while (remaining > 0f && _waypoint < _path.Count)
            {
                Vector2 toNext = _path[_waypoint] - Position;
                float distance = toNext.magnitude;
                if (distance > 1e-4f)
                    Facing = toNext / distance;
                if (distance <= remaining)
                {
                    _position = _path[_waypoint];
                    remaining -= distance;
                    _waypoint++;
                }
                else
                {
                    _position += toNext / distance * remaining;
                    remaining = 0f;
                }
            }

            if (_waypoint >= _path.Count || Vector2.Distance(Position, _path[_path.Count - 1]) <= Config.AgentArriveDistance * 0.25f)
                Arrive();
        }

        // In or out, as far as this step goes. Whoever is going out goes before whoever is going in.
        void MoveAlongWay(float simDelta)
        {
            var way = _wayObject.Way;
            bool goingIn = Action == ActionType.GoToObject && TargetObject == _wayObject;
            if (!_onTheMove && (goingIn ? _along < way.Length : _along > 0f))
            {
                if (!WayIsFree(_wayObject))
                    return;
                _onTheMove = true;
            }
            float step = Config.AgentMoveSpeed * simDelta;
            _along = Mathf.Clamp(_along + (goingIn ? step : -step), 0f, way.Length);
            Vector2 next = way.PointAt(_along);
            Face(next);
            _position = next;
            if (goingIn ? _along < way.Length : _along > 0f)
                return;
            _onTheMove = false;
            if (goingIn)
            {
                StartInteraction();
                return;
            }
            LetGoOfWay();
            if (_path == null)
                SetState(AgentState.Idle);
        }

        // Asked before someone moves on a way. Nobody goes in while somebody wants to come out.
        bool WayIsFree(OfficeObject obj)
        {
            if (obj.Way.Through == "")
                return true;
            var agents = _sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                var other = agents[i];
                if (other == this || !other.OffTheFloor || other._wayObject.Way.Through != obj.Way.Through)
                    continue;
                if (other._onTheMove || (!OffTheFloor && other.State == AgentState.Walking))
                    return false;
            }
            return true;
        }

        void LetGoOfWay()
        {
            if (!OffTheFloor)
                return;
            var obj = _wayObject;
            _wayObject = null;
            _along = 0f;
            _onTheMove = false;
            if (UsingObject != obj)
                obj.Release(this);
        }

        void Arrive()
        {
            // Wait on the floor until the way in is free. It is theirs from the first step on.
            if (Action == ActionType.GoToObject && TargetObject?.Way != null && CanStartOn(TargetObject))
            {
                if (!WayIsFree(TargetObject))
                    return;
                TargetObject.Occupy(this);
                _wayObject = TargetObject;
                _along = 0f;
                _onTheMove = true;
                _path = null;
                return;
            }
            _path = null;
            if (Action == ActionType.GoToObject && TargetObject != null)
            {
                StartInteraction();
            }
            else if (Action == ActionType.TalkToAgent && TargetAgent != null)
            {
                if (!_sim.Space.CanTalkHere(this, TargetAgent))
                {
                    WalkUpToPartner(); // they moved on, or someone took the place beside them
                    return;
                }
                var partner = TargetAgent;
                TargetAgent = null;
                if (!_sim.TryStartConversation(this, partner))
                {
                    if (State != AgentState.Talking)
                        SetState(AgentState.Idle);
                }
            }
            else
            {
                SetState(AgentState.Idle);
            }
        }

        // Someone may have taken the seat, or the furniture may have moved away, while we walked.
        bool CanStartOn(OfficeObject obj) =>
            _sim.Office.Contains(obj) && (obj.IsAvailable || obj.IsOccupiedBy(this)) &&
            (_wayObject == obj || Vector2.Distance(Position, obj.UsePoint) <= Config.AgentArriveDistance * 2f);

        void StartInteraction()
        {
            // A producer move reserves the seat for this person while they walk. That is still their seat.
            bool mine = TargetObject != null && TargetObject.IsOccupiedBy(this);
            if (!CanStartOn(TargetObject))
            {
                if (_sim.Office.Contains(TargetObject) && !TargetObject.IsAvailable && !mine)
                    SocialMemory.SeatLost(_sim, this, TargetObject);
                TargetObject = null;
                SetState(AgentState.Idle);
                return;
            }
            if (!mine)
                TargetObject.Occupy(this);
            InteractDuration = TargetObject.InteractionDuration;
            InteractTimer = 0f;
            Face(TargetObject.Position);
            SetState(AgentState.Interacting);
            _sim.RaiseInteractionStarted(this, TargetObject);
        }

        void FinishInteraction()
        {
            var obj = TargetObject;
            if (obj != null)
            {
                foreach (var effect in obj.NeedEffects)
                    Needs.Restore(effect.Key, effect.Value);
                if (obj != _wayObject)
                    obj.Release(this);
            }
            TargetObject = null;
            SetState(AgentState.Idle);
            if (obj != null)
                _sim.RaiseInteractionFinished(this, obj);
            if (OffTheFloor && State == AgentState.Idle)
            {
                Action = ActionType.Idle;
                BeIdle();
            }
        }

        /// <summary>The object this agent was using or heading for has gone.</summary>
        internal void OnObjectRemoved(OfficeObject obj)
        {
            if (TargetObject != obj)
                return;
            obj.Release(this);
            TargetObject = null;
            _path = null;
            LetGoOfWay();
            if (State == AgentState.Walking || State == AgentState.Interacting)
                SetState(AgentState.Idle);
        }

        public void EnterTalking(AgentSim partner)
        {
            _path = null;
            TalkingTo = partner;
            if (partner != null)
                Face(partner.Position);
            SetState(AgentState.Talking);
        }

        public void ExitTalking()
        {
            TalkingTo = null;
            if (State == AgentState.Talking)
                SetState(AgentState.Idle);
        }

        /// <summary>Walk to a floor point and stop there, without using anything.</summary>
        public bool WalkTo(Vector2 destination)
        {
            LeaveObjectInUse();
            Action = ActionType.Wander;
            TargetObject = null;
            TargetAgent = null;
            NavigateTo(destination);
            return State == AgentState.Walking;
        }

        /// <summary>Stop whatever the agent is doing and stand idle (a conversation interrupts a walk).</summary>
        internal void Halt()
        {
            LeaveObjectInUse();
            TargetObject = null;
            TargetAgent = null;
            _path = null;
            Action = ActionType.Idle;
            if (State == AgentState.Walking || State == AgentState.Interacting)
                BeIdle();
        }

        // Free the seat of an object left before its time, and say so: the view lit its screen
        // when the use began and only hears of the end from here. Nothing is restored.
        void LeaveObjectInUse()
        {
            if (State != AgentState.Interacting || TargetObject == null)
                return;
            var obj = TargetObject;
            if (obj != _wayObject)
                obj.Release(this);
            _sim.RaiseInteractionCancelled(this, obj);
        }

        /// <summary>
        /// The room is not the one they were saved in: whoever was on their way or busy
        /// with something stops, and nobody is left standing in the furniture.
        /// </summary>
        internal void StandUp()
        {
            if (State != AgentState.Talking)
            {
                Halt();
                if (OffTheFloor)
                    _position = _wayObject.Way.Floor;
                LetGoOfWay();
                SetState(AgentState.Idle);
            }
            if (!_sim.Nav.IsWalkable(_position))
                _position = _sim.Space.ClearSpot(this, _sim.Nav.CentreOf(_sim.Nav.NearestFree(_position)));
        }

        internal void FaceToward(Vector2 point) => Face(point);

        void Face(Vector2 point)
        {
            Vector2 to = point - Position;
            if (to.sqrMagnitude > 1e-6f)
                Facing = to.normalized;
        }

        void SetState(AgentState state)
        {
            if (State == state)
                return;
            var old = State;
            State = state;
            _sim.RaiseStateChanged(this, old, state);
        }
    }
}
