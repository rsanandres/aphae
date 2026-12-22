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
        internal const float DriftApart = 50f;
        internal const float MovePause = 150f, TurnPause = 3000f; // game minutes
        const float TalkScale = .5f;
        const float LostPerPoint = 10f;
        const float AngerRetention = .99f, AffectionRetention = .9996f;
        const float TalkCeiling = 85f;

        // A finished conversation can still leave someone upset. Give
        // credit only as far as they feel ready to warm to this person.
        internal static float TalkGain(AgentSim self, AgentSim other, float now, float affinity, float gain) =>
            self.Memories.FeelingAbout(other.Id, now) <= -SocialMemory.Threshold
                ? 0f : gain * TalkScale * Mathf.Clamp01(1 - affinity / TalkCeiling);

        internal static Memory Grudge(AgentSim owner, AgentSim other, float now)
        {
            foreach (var memory in owner.Memories.All)
                if (memory.CornerFrom > 0 && memory.Who == other.Id && memory.StrengthAt(now) <= -SocialMemory.Threshold)
                    return memory;
            return null;
        }

        internal static void Attach(Simulation sim, float since)
        {
            if (sim.InCorner) return;
            sim.InCorner = true;
            // Resume the original decay curve without charging the leak twice.
            foreach (var agent in sim.Agents)
                foreach (var memory in agent.Memories.All)
                    if (memory.Kind == MemoryKind.LeakedMine) memory.CornerFrom = since;

            sim.Remembered += (owner, memory) =>
            {
                if (memory.Kind != MemoryKind.LeakedMine) return;
                memory.CornerFrom = since;
                foreach (var other in sim.Agents)
                {
                    if (other.Id != memory.Who) continue;
                    var tie = owner.Relationships.With(other.Name);
                    tie.Affinity = Mathf.Max(-100f, tie.Affinity + LostPerPoint * memory.Strength);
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
                        tie.Affinity *= tie.Affinity < 0 ? AngerRetention : AffectionRetention;
            };
        }
    }
}
