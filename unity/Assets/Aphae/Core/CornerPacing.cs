using UnityEngine;

namespace Aphae.Core
{
    // Daylight runs about 1,480 game minutes per open hour, less at night.
    // Use the saved clock and existing memories so closing pauses everything.
    internal static class CornerPacing
    {
        internal const float TellingRate = .12f;
        internal const float LeakLifetime = 24f;
        internal const float Close = 60f;
        const float TalkCeiling = 85f;

        // A finished conversation can still leave someone upset. Give
        // credit only as far as they feel ready to warm to this person.
        internal static float TalkGain(AgentSim self, AgentSim other, float now, float affinity, float gain) =>
            self.Memories.FeelingAbout(other.Id, now) <= -SocialMemory.Threshold
                ? 0f : gain * .5f * Mathf.Clamp01(1 - affinity / TalkCeiling);

        internal static void Attach(Simulation sim)
        {
            if (sim.InCorner) return;
            sim.InCorner = true;
            // Resume the original decay curve without charging the leak twice.
            foreach (var agent in sim.Agents)
                foreach (var memory in agent.Memories.All)
                    memory.CornerLeak = memory.Kind == MemoryKind.LeakedMine;

            sim.Remembered += (owner, memory) =>
            {
                if (memory.Kind != MemoryKind.LeakedMine) return;
                memory.CornerLeak = true;
                foreach (var other in sim.Agents)
                {
                    if (other.Id != memory.Who) continue;
                    var tie = owner.Relationships.With(other.Name);
                    tie.Affinity = Mathf.Max(-100f, tie.Affinity + 10 * memory.Strength);
                    break;
                }
            };

            // Cool between meetings. A friendship takes about nine workdays
            // to halve without company, anger just a few open hours.
            sim.Clock.TimeTick += now =>
            {
                if (now % 60 != 0) return;
                foreach (var agent in sim.Agents)
                    foreach (var tie in agent.Relationships.All.Values)
                        tie.Affinity *= tie.Affinity < 0 ? .99f : .9996f;
            };
        }
    }
}
