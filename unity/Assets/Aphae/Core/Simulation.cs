using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// The whole office sim, free of scene objects so it can run headless in
    /// tests. Views read from it; they never drive it. A run is fixed by its
    /// seed: the same seed and the same ticks replay identically.
    /// </summary>
    public sealed class Simulation
    {
        readonly List<AgentSim> _agents = new List<AgentSim>();
        System.Random _rng;
        float _thinkTimer;
        int _thinkIndex;

        public int Seed { get; }
        public GameClock Clock { get; } = new GameClock();
        public Office Office { get; }
        public NavGrid Nav { get; }
        public IPathfinder Pathfinder { get; }
        public IReadOnlyList<AgentSim> Agents => _agents;
        /// <summary>How many think ticks have been handed out so far.</summary>
        public int ThinkCount { get; private set; }

        /// <summary>Decides what a free agent does next. The heuristic brain by default.</summary>
        public Func<AgentSim, Decision> Brain;
        /// <summary>
        /// In the first round of thinks, each agent seeks out the colleague
        /// least like them, so the office opens with people meeting.
        /// </summary>
        public bool EarlySocialHook = true;
        /// <summary>Starts a conversation between two agents; returns false if it could not start.</summary>
        public Func<AgentSim, AgentSim, bool> ConversationStarter;

        public event Action<AgentSim, AgentState, AgentState> AgentStateChanged;
        public event Action<AgentSim, Decision> ActionStarted;
        public event Action<AgentSim, OfficeObject> InteractionStarted;
        public event Action<AgentSim, OfficeObject> InteractionFinished;

        /// <summary>Where the default cast starts, as scenes/world/office.tscn places them.</summary>
        public static readonly (string id, Vector2 position)[] DefaultCast =
        {
            ("alice", new Vector2(90f, 120f)),
            ("bob", new Vector2(160f, 130f)),
            ("clara", new Vector2(240f, 110f)),
        };

        public Simulation(int seed, Office office = null, bool spawnCast = true)
        {
            Seed = seed;
            _rng = new System.Random(seed);
            Office = office ?? Office.CreateDefault();

            Nav = new NavGrid(Office.Bounds);
            Pathfinder = new GridPathfinder(Nav);
            RebuildNav();
            Office.ObjectAdded += _ => RebuildNav();
            Office.ObjectMoved += _ => RebuildNav();
            Office.ObjectRemoved += obj =>
            {
                foreach (var agent in _agents)
                    agent.OnObjectRemoved(obj);
                RebuildNav();
            };

            Clock.TimeTick += _ =>
            {
                foreach (var agent in _agents)
                    agent.Needs.Tick();
            };

            Brain = new HeuristicBrain(this).Decide;
            if (spawnCast)
            {
                foreach (var (id, position) in DefaultCast)
                    AddAgent(PersonalityProfile.Load(id) ?? new PersonalityProfile { Id = id, Name = id }, position);
            }
        }

        void RebuildNav() => Nav.Rebuild(Office.Obstacles());

        public AgentSim AddAgent(PersonalityProfile personality, Vector2 position)
        {
            var agent = new AgentSim(this, personality, position);
            _agents.Add(agent);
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

        /// <summary>Advance the sim by real seconds (scaled by the clock speed).</summary>
        public void Tick(float realDelta)
        {
            Clock.Advance(realDelta);
            if (Clock.IsPaused || realDelta <= 0f)
                return;
            // Everything below runs on game time, so pacing per game day holds at any speed.
            float simDelta = realDelta * Clock.CurrentSpeed;

            _thinkTimer += simDelta;
            while (_thinkTimer >= Config.AgentThinkInterval)
            {
                _thinkTimer -= Config.AgentThinkInterval;
                TriggerNextThink();
            }

            foreach (var agent in _agents)
                agent.Tick(simDelta);
            SteppedBy?.Invoke(simDelta);
        }

        /// <summary>Raised after agents step, with the game-scaled seconds (conversations advance on this).</summary>
        public event Action<float> SteppedBy;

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
                if (other == agent || other.State == AgentState.Talking)
                    continue;
                float difference = Relationships.Difference(agent.Personality, other.Personality);
                if (difference > mostDifferent)
                {
                    mostDifferent = difference;
                    target = other;
                }
            }
            if (target != null)
                agent.Execute(Decision.TalkTo(target));
            else
                agent.RequestThink();
        }

        internal bool TryStartConversation(AgentSim a, AgentSim b) => ConversationStarter != null && ConversationStarter(a, b);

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
    }
}
