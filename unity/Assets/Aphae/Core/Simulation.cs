using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// The whole office sim, free of scene objects so it can run headless in
    /// tests. Views read from it; they never drive it. A run is fixed by its
    /// seed and its ticks: the same seed stepped the same way replays
    /// identically (<see cref="Advance"/> makes the steps the same on any machine).
    /// </summary>
    public sealed class Simulation
    {
        readonly List<AgentSim> _agents = new List<AgentSim>();
        readonly StartingTrust _startingTrust = StartingTrust.Load();
        RunRandom _rng;
        float _thinkTimer;
        int _thinkIndex;

        public int Seed { get; }
        public string SetId { get; internal set; }
        public GameClock Clock { get; } = new GameClock();
        public Office Office { get; }
        public NavGrid Nav { get; }
        public IPathfinder Pathfinder { get; }
        public ConversationManager Conversations { get; }
        /// <summary>Where there is room to stand.</summary>
        public PersonalSpace Space { get; }
        /// <summary>Who is confessing, and the floor others keep off meanwhile.</summary>
        public BoothPrivacy Privacy { get; }
        /// <summary>Who is hiding what, who has been told, and the confession booth.</summary>
        public Secrets Secrets { get; }
        public WitnessLog Witnesses { get; internal set; } = new WitnessLog();
        /// <summary>The player's moves. Null only in a test that asked for the sim without them. Its own random numbers; it never draws from <see cref="Value"/>.</summary>
        public Producer Producer { get; }
        /// <summary>Optional room activities (cabinets, two-player matches, dance floor). Null on sets without them.</summary>
        public RoomActivities Activities { get; internal set; }
        public VelvetDuet Duet { get; internal set; }
        /// <summary>Which seats were used last, on sets that have people take turns. Null on the others.</summary>
        internal SeatTurns Seats;
        public IReadOnlyList<AgentSim> Agents => _agents;
        /// <summary>How many think ticks have been handed out so far.</summary>
        public int ThinkCount { get; private set; }

        /// <summary>Decides what a free agent does next. The heuristic brain by default.</summary>
        public Func<AgentSim, Decision> Brain;
        /// <summary>Keeps an episode from going quiet. Null in free play.</summary>
        internal EpisodePace Pace;
        internal bool InCorner;
        /// <summary>
        /// In the first round of thinks, each agent who is still idle at
        /// their turn seeks out the colleague least like them who is not
        /// already talking, so the office opens with people meeting. With
        /// the default cast of three that is Alice walking over to Clara.
        /// </summary>
        public bool EarlySocialHook = true;

        public event Action<AgentSim, AgentState, AgentState> AgentStateChanged;
        public event Action<AgentSim, Decision> ActionStarted;
        public event Action<AgentSim, OfficeObject> InteractionStarted;
        public event Action<AgentSim, OfficeObject> InteractionFinished;
        /// <summary>
        /// An agent left an object before finishing with it (something
        /// else came up). Nothing is restored; views that show the object
        /// in use should stop.
        /// </summary>
        public event Action<AgentSim, OfficeObject> InteractionCancelled;
        /// <summary>Someone has something new to remember about somebody else.</summary>
        public event Action<AgentSim, Memory> Remembered;

        /// <summary>Where the default cast starts, as scenes/world/office.tscn places them.</summary>
        public static readonly (string id, Vector2 position)[] DefaultCast =
        {
            ("alice", new Vector2(90f, 120f)),
            ("bob", new Vector2(160f, 130f)),
            ("clara", new Vector2(240f, 110f)),
        };

        public Simulation(int seed, Office office = null, bool spawnCast = true, SecretPool secrets = null, bool withProducer = true)
        {
            Seed = seed;
            _rng = new RunRandom(seed);
            Office = office ?? Office.CreateDefault();

            Nav = new NavGrid(Office.Bounds);
            Pathfinder = new GridPathfinder(Nav);
            Space = new PersonalSpace(this);
            Privacy = new BoothPrivacy(this);
            RebuildNav();
            Office.ObjectAdded += _ => RebuildNav();
            Office.ObjectMoved += _ => RebuildNav();
            Office.ObjectRemoved += obj =>
            {
                foreach (var agent in _agents)
                    agent.OnObjectRemoved(obj);
                RebuildNav();
            };

            Office.PeoplePositions = AgentPositions;

            Clock.TimeTick += _ =>
            {
                foreach (var agent in _agents)
                {
                    agent.Needs.Tick();
                    agent.Memories.Fade(Clock.GameMinutes);
                }
            };

            Brain = new HeuristicBrain(this).Decide;
            Conversations = new ConversationManager(this, DialogueLines.Load());
            Secrets = new Secrets(this, secrets ?? SecretPool.Load());
            if (withProducer)
                Producer = new Producer(this);
            if (spawnCast)
            {
                foreach (var (id, position) in DefaultCast)
                    AddAgent(PersonalityProfile.Load(id) ?? new PersonalityProfile { Id = id, Name = id }, position);
            }
        }

        void RebuildNav() => Nav.Rebuild(Office.Obstacles(), Office.StaticBlockedCells);

        IEnumerable<Vector2> AgentPositions()
        {
            foreach (var agent in _agents)
                yield return agent.Position;
        }

        /// <summary>Someone joins at a position, or at the nearest place with room if it is taken.</summary>
        public AgentSim AddAgent(PersonalityProfile personality, Vector2 position)
        {
            var agent = new AgentSim(this, personality, Space.ClearSpot(null, position));
            foreach (var other in _agents)
            {
                _startingTrust.Apply(agent, other);
                _startingTrust.Apply(other, agent);
            }
            _agents.Add(agent);
            Secrets.Join(agent);
            Producer?.Join(agent);
            return agent;
        }

        public AgentSim AgentNamed(string name) => _agents.Find(a => a.Name == name);

        /// <summary>Everyone within a radius of a point, in cast order.</summary>
        public List<AgentSim> AgentsNear(Vector2 position, float radius, AgentSim exclude = null)
        {
            var result = new List<AgentSim>();
            foreach (var agent in _agents)
            {
                if (agent != exclude && Vector2.Distance(agent.Position, position) <= radius)
                    result.Add(agent);
            }
            return result;
        }

        /// <summary>The step <see cref="Advance"/> uses: sixty a second.</summary>
        public const float FixedStep = 1f / 60f;
        const int MaxStepsPerAdvance = 8;
        float _stepRemainder;

        /// <summary>
        /// Advance by real seconds in fixed steps, carrying the remainder to
        /// the next call. Every step is the same size whatever the frame
        /// times were, so a seed replays the same run on any machine. After
        /// a long hitch the whole steps still owed are dropped rather than
        /// caught up; the part of a step left over is always kept.
        /// </summary>
        public void Advance(float realDelta)
        {
            if (realDelta <= 0f)
                return;
            _stepRemainder += realDelta;
            int steps = 0;
            while (_stepRemainder >= FixedStep && steps < MaxStepsPerAdvance)
            {
                _stepRemainder -= FixedStep;
                Tick(FixedStep);
                steps++;
            }
            // Still a whole step or more behind after the most one call may take: that is a hitch.
            // Running the most steps allowed is not one by itself, and a fraction is never backlog.
            if (_stepRemainder >= FixedStep)
                _stepRemainder -= Mathf.Floor(_stepRemainder / FixedStep) * FixedStep;
        }

        /// <summary>Advance the sim by real seconds (scaled by the clock speed).</summary>
        public void Tick(float realDelta)
        {
            IsStepping = true;
            try
            {
                Clock.Advance(realDelta);
                if (Clock.IsPaused || realDelta <= 0f)
                    return;
                // Everything in there runs on game time, so pacing per game day holds at any speed.
                Run(realDelta * Clock.CurrentSpeed);
            }
            finally
            {
                IsStepping = false;
            }
        }

        /// <summary>
        /// Advance by game time, whatever the speed or a pause says. An episode
        /// takes equal steps of these at every speed, so its length in steps is
        /// the same however it was watched.
        /// </summary>
        internal void Step(float gameDelta)
        {
            IsStepping = true;
            try
            {
                Clock.AdvanceGame(gameDelta);
                Run(gameDelta);
            }
            finally
            {
                IsStepping = false;
            }
        }

        /// <summary>A step is under way, so half of it has happened and half has not. No time to save.</summary>
        internal bool IsStepping { get; private set; }
        internal bool HasSoundTurns => _thinkIndex >= 0 && ThinkCount >= 0;

        /// <summary>Everything in here has just been filled in from a save.</summary>
        internal void Loaded(bool sameLayout)
        {
            Witnesses.Restore(Secrets);
            Nav.RebuildAsLoaded(Office.Obstacles(), Office.StaticBlockedCells);
            if (!sameLayout)
                foreach (var agent in _agents)
                    agent.StandUp();
        }

        void Run(float simDelta)
        {
            _thinkTimer += simDelta;
            while (_thinkTimer >= Config.AgentThinkInterval)
            {
                _thinkTimer -= Config.AgentThinkInterval;
                TriggerNextThink();
            }

            foreach (var agent in _agents)
            {
                agent.Tick(simDelta);
                if (Pace != null && agent.IdleFor >= Pace.IdleMinutes)
                    agent.RequestThink();
            }
            Conversations.Tick(simDelta);
            Secrets.Tick(simDelta);
            Producer?.Tick(simDelta);
            Activities?.Tick(simDelta);
            Duet?.Tick(simDelta);
        }

        // One agent thinks per interval, in turn.
        void TriggerNextThink()
        {
            if (_agents.Count == 0)
                return;
            ThinkCount++;
            if (EarlySocialHook && _agents.Count >= 2 && ThinkCount <= _agents.Count)
            {
                ForceEarlySocial(_agents[(ThinkCount - 1) % _agents.Count]);
                return;
            }
            var agent = _agents[_thinkIndex % _agents.Count];
            _thinkIndex = (_thinkIndex + 1) % _agents.Count;
            agent.RequestThink();
        }

        void ForceEarlySocial(AgentSim agent)
        {
            if (agent.State != AgentState.Idle)
                return;
            AgentSim target = null;
            float mostDifferent = -1f;
            foreach (var other in _agents)
            {
                if (other == agent || other.State == AgentState.Talking || Privacy.IsConfessing(other))
                    continue;
                float difference = Relationships.Difference(agent.Personality, other.Personality);
                if (difference > mostDifferent)
                {
                    mostDifferent = difference;
                    target = other;
                }
            }
            if (target != null)
                agent.Execute(Decision.TalkTo(target).Because($"Curious about {CastNames.Of(target)}: we are nothing alike"));
            else
                agent.RequestThink();
        }

        internal bool TryStartConversation(AgentSim a, AgentSim b) => Conversations.TryStart(a, b);

        // --- Seeded randomness ---

        public float Value() => (float)_rng.NextDouble();
        public float Range(float min, float max) => min + (max - min) * Value();
        public int Index(int count) => count <= 0 ? 0 : _rng.Next(count);
        public bool Chance(float probability) => Value() < probability;
        public T Pick<T>(IReadOnlyList<T> items) => items[Index(items.Count)];

        internal void RaiseStateChanged(AgentSim agent, AgentState old, AgentState now) => AgentStateChanged?.Invoke(agent, old, now);
        internal void RaiseActionStarted(AgentSim agent, Decision decision) => ActionStarted?.Invoke(agent, decision);
        internal void RaiseInteractionStarted(AgentSim agent, OfficeObject obj) => InteractionStarted?.Invoke(agent, obj);
        internal void RaiseInteractionFinished(AgentSim agent, OfficeObject obj) => InteractionFinished?.Invoke(agent, obj);
        internal void RaiseRemembered(AgentSim agent, Memory memory) => Remembered?.Invoke(agent, memory);
        internal void RaiseInteractionCancelled(AgentSim agent, OfficeObject obj) => InteractionCancelled?.Invoke(agent, obj);
    }
}
