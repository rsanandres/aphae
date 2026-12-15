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
    static class SeatTurns
    {
        public static void Add(Simulation sim, int passOver)
        {
            var recent = new Dictionary<string, List<OfficeObject>>(); // by kind, the latest last
            sim.InteractionStarted += (agent, obj) =>
            {
                if (!recent.TryGetValue(obj.Type, out var used))
                    recent[obj.Type] = used = new List<OfficeObject>();
                used.Remove(obj);
                used.Add(obj);
                if (used.Count > passOver)
                    used.RemoveAt(0);
            };

            Func<AgentSim, Decision> brain = sim.Brain;
            sim.Brain = agent =>
            {
                Decision decision = brain(agent);
                if (decision.Action != ActionType.GoToObject || decision.Object == null ||
                    !recent.TryGetValue(decision.Object.Type, out var used) || !used.Contains(decision.Object))
                    return decision;
                var others = new List<OfficeObject>();
                foreach (var obj in sim.Privacy.Open(agent, sim.Office.Objects))
                    if (!used.Contains(obj))
                        others.Add(obj);
                var other = HeuristicBrain.FindAvailable(agent, others, decision.Object.Type);
                return other == null ? decision : Decision.GoTo(other).Because(decision.Reason, decision.Memory);
            };
        }
    }
}
