using Aphae.Core;
using UnityEngine;

// Compare the same ten workdays at different revisions without changing the sim.
static class Grudges
{
    const int Fps = 12, Minute = 60 * Fps, Days = 10;

    sealed class Row(AgentSim owner, AgentSim other, Memory leak, int start)
    {
        public readonly AgentSim Owner = owner, Other = other;
        public readonly int Start = start;
        public bool Live(float now) => Owner.Memories.All.Contains(leak) &&
            leak.StrengthAt(now) <= -SocialMemory.Threshold;
        public int Moves, Streak, Longest, Last = -3 * Minute, Low, Seats, Turns, Snubs, Samples;
        public double Distance;
        public void Move(int frame)
        {
            Moves++;
            Streak = frame - Last < 3 * Minute ? Streak + 1 : 1;
            Longest = Math.Max(Longest, Streak);
            Last = frame;
        }
    }

    public static void Run()
    {
        Console.WriteLine("seed,owner,other,startMinute,open,hours,moves,movesPerHour,longest,lowMinutes,seats,seatsPerDay,apart,turns,snubs");
        Parallel.ForEach(Enumerable.Range(1, 20).Concat(Enumerable.Range(1001, 10)),
            new ParallelOptions { MaxDegreeOfParallelism = 6 }, Watch);
    }

    static void Watch(int seed)
    {
        var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), seed);
        var room = new CornerRhythm(sim);
        int frame = 0, seats = 0, samples = 0;
        double distance = 0;
        var active = new List<Row>();
        sim.Remembered += (owner, memory) =>
        {
            if (memory.Kind == MemoryKind.LeakedMine)
                active.Add(new Row(owner, sim.Agents.Single(a => a.Id == memory.Who), memory, frame));
            if (memory.Kind != MemoryKind.SeatTaken) return;
            seats++;
            foreach (var row in active)
                if (row.Owner == owner && row.Live(sim.Clock.GameMinutes)) row.Seats++;
        };
        // MakeSpace orders an unlabelled walk after the clock advances and spread resets.
        float before = 0;
        sim.ActionStarted += (who, decision) =>
        {
            if (decision.Object == null || decision.Reason != null || room.Time.spread <= before) return;
            foreach (var row in active)
                if (row.Owner == who && row.Live(sim.Clock.GameMinutes)) row.Move(frame);
        };
        void Report(Row r, bool open)
        {
            double hours = (frame - r.Start) / (60.0 * Minute);
            Console.WriteLine($"{seed},{r.Owner.Id},{r.Other.Id},{r.Start / (double)Minute:F3},{(open ? 1 : 0)}," +
                $"{hours:F5},{r.Moves},{r.Moves / hours:F3},{r.Longest},{r.Low / 6.0:F3},{r.Seats},{8 * r.Seats / hours:F3}," +
                $"{r.Distance / r.Samples:F3},{r.Turns},{r.Snubs}");
        }
        while (frame < Days * 8 * 60 * Minute)
        {
            frame++;
            before = room.Time.spread;
            room.Tick(1f / Fps, false);
            if (room.Time.age == 0)
                foreach (var r in active)
                {
                    if (!r.Live(sim.Clock.GameMinutes)) continue;
                    bool refused = room.Second == r.Owner && room.First == r.Other;
                    if (refused && room.Moment.ToString() == "TurnAway") r.Turns++;
                    if (room.Moment == CornerMoment.Snub && (refused || (room.First == r.Owner && room.Second == r.Other))) r.Snubs++;
                }
            if (frame % (10 * Fps) != 0) continue;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var r = active[i];
                if (!r.Live(sim.Clock.GameMinutes)) { Report(r, false); active.RemoveAt(i); continue; }
                var needs = r.Owner.Needs;
                if (needs.Get(NeedType.Hunger) < 5 || needs.Get(NeedType.Energy) < 5) r.Low++;
                r.Distance += Vector2.Distance(r.Owner.Position, r.Other.Position);
                r.Samples++;
            }
            if (frame % Minute != 0) continue;
            foreach (var a in sim.Agents)
            foreach (var b in sim.Agents)
            {
                if (string.CompareOrdinal(a.Id, b.Id) >= 0 || active.Any(r =>
                    (r.Owner == a && r.Other == b) || (r.Owner == b && r.Other == a))) continue;
                distance += Vector2.Distance(a.Position, b.Position);
                samples++;
            }
        }
        foreach (var r in active) Report(r, true);
        Console.Error.WriteLine($"{seed},{seats},{distance},{samples}");
    }
}
