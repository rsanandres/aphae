using System;
using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>
    /// People take the nearest free seat, so in a long room the same one is
    /// used all day. A set can ask for the last few of a kind to be passed
    /// over: whoever picked one of those takes the nearest other of that
    /// kind instead, or keeps the first pick when no other is free.
    /// </summary>
    sealed class SeatTurns
    {
        readonly Simulation _sim;
        readonly int _passOver;
        readonly Func<AgentSim, Decision> _brain;
        readonly Dictionary<string, List<OfficeObject>> _recent = new Dictionary<string, List<OfficeObject>>(); // by kind, the latest last

        SeatTurns(Simulation sim, int passOver)
        {
            _sim = sim;
            _passOver = passOver;
            _brain = sim.Brain;
            sim.InteractionStarted += OnSatDown;
            sim.Brain = Decide;
        }

        public static void Add(Simulation sim, int passOver) => sim.Seats = new SeatTurns(sim, passOver);

        void OnSatDown(AgentSim agent, OfficeObject obj)
        {
            if (!_recent.TryGetValue(obj.Type, out var used))
                _recent[obj.Type] = used = new List<OfficeObject>();
            used.Remove(obj);
            used.Add(obj);
            if (used.Count > _passOver)
                used.RemoveAt(0);
        }

        Decision Decide(AgentSim agent)
        {
            Decision decision = _brain(agent);
            if (decision.Action != ActionType.GoToObject || decision.Object == null ||
                !_recent.TryGetValue(decision.Object.Type, out var used) || !used.Contains(decision.Object))
                return decision;
            var others = new List<OfficeObject>();
            foreach (var obj in _sim.Privacy.Open(agent, _sim.Office.Objects))
                if (!used.Contains(obj))
                    others.Add(obj);
            var other = HeuristicBrain.FindAvailable(agent, others, decision.Object.Type);
            return other == null ? decision : Decision.GoTo(other).Because(decision.Reason, decision.Memory);
        }
    }
}
