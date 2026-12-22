using Aphae.Core;
using System.Globalization;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

if (args.Length == 1 && args[0] == "--grudges")
{
    Grudges.Run();
    return;
}

const int fps = 12, hour = 3600 * fps;
Console.WriteLine("seed,day,close,middle,cold,changed,top,bottom,talks,poolChats,out,formed,leaks,ended,hours,repeat,samePair,sameLine,splash,snub,volley,crush,party,drench,lastDrink,spill,turnAway,minutes,affinities,avoided,startingOut,leakSnub,hearts");
Parallel.For(1, 1 + (args.Length > 0 ? int.Parse(args[0]) : 20),
    new ParallelOptions { MaxDegreeOfParallelism = 6 }, seed =>
{
    var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), seed);
    var room = new CornerRhythm(sim);
    var pairs = (from a in sim.Agents from b in sim.Agents where string.CompareOrdinal(a.Id, b.Id) < 0
                 select (a, b)).ToArray();
    var groups = new int[pairs.Length];
    int frame = 0, talks = 0, leaks = 0;
    int Pair(AgentSim owner, Memory leak) => Array.FindIndex(pairs,
        p => (owner == p.a && p.b.Id == leak.Who) || (owner == p.b && p.a.Id == leak.Who));
    bool Live(AgentSim owner, Memory leak) => owner.Memories.All.Contains(leak) &&
        leak.StrengthAt(sim.Clock.GameMinutes) <= -SocialMemory.Threshold;
    var active = new List<(AgentSim owner, Memory leak, int start)>();
    var shown = new HashSet<Memory>();
    var endedByPair = new int[pairs.Length];
    var missed = new int[pairs.Length];
    var apart = new double[2];
    var samples = new int[2];
    sim.Remembered += (owner, memory) =>
    {
        if (memory.Kind == MemoryKind.LeakedMine)
        {
            leaks++;
            active.Add((owner, memory, frame));
        }
    };
    sim.Conversations.Ended += (_, _, completed) => { if (completed) talks++; };
    int avoided = 0;
    var decide = sim.Brain;
    sim.Brain = agent =>
    {
        var choice = decide(agent);
        if (choice.Memory?.Kind == MemoryKind.LeakedMine && choice.Reason?.StartsWith("Avoiding ", StringComparison.Ordinal) == true)
            avoided++;
        return choice;
    };
    var previous = CornerMoment.None;
    int first = -1, second = -1;
    string line = "";
    for (int day = 1; day <= 30; day++)
    {
        int pool = sim.Activities.PoolChats, exposed = sim.Secrets.All.Count(s => s.Exposed);
        int formed = sim.Secrets.All.Count, ended = 0, repeat = 0, same = 0, sameLine = 0;
        double hours = 0;
        talks = leaks = avoided = 0;
        int leakSnub = 0;
        var counts = new int[10]; // None and the nine visible moments, including TurnAway on newer builds
        for (int i = 0; i < 8 * hour; i++)
        {
            frame++;
            room.Tick(1f / fps, false);
            if (frame % (60 * fps) == 0)
            {
                foreach (var (a, b) in pairs)
                {
                    int bin = active.Any(g => Live(g.owner, g.leak) &&
                        ((g.owner == a && g.leak.Who == b.Id) || (g.owner == b && g.leak.Who == a.Id))) ? 1 : 0;
                    samples[bin]++;
                    apart[bin] += UnityEngine.Vector2.Distance(a.Position, b.Position);
                }
                for (int k = active.Count - 1; k >= 0; k--)
                {
                    var (owner, leak, start) = active[k];
                    if (Live(owner, leak)) continue;
                    int index = Pair(owner, leak);
                    endedByPair[index]++;
                    if (!shown.Remove(leak)) missed[index]++;
                    active.RemoveAt(k);
                    ended++;
                    hours += (frame - start) / (double)hour;
                }
            }
            if (room.Time.age != 0) continue;
            counts[(int)room.Moment]++;
            bool snub = false;
            foreach (var (owner, leak, _) in active)
            {
                if (!Live(owner, leak)) continue;
                bool turned = owner == room.Second && leak.Who == room.First.Id;
                if (!turned && !(owner == room.First && leak.Who == room.Second.Id)) continue;
                if (room.Moment == CornerMoment.Snub) snub = true;
#if BASELINE
                if (snub) shown.Add(leak);
#else
                if (snub || (turned && room.Moment == CornerMoment.TurnAway)) shown.Add(leak);
                if (room.Moment is CornerMoment.Volley or CornerMoment.Crush)
                    throw new Exception("Friendly moment during a grudge");
#endif
            }
            if (snub) leakSnub++;
            if (previous == room.Moment)
            {
                repeat++;
                if (first == room.Time.first && second == room.Time.second) same++;
            }
            previous = room.Moment;
            first = room.Time.first;
            second = room.Time.second;
            if (room.Time.line == "") continue;
            if (line == room.Time.line) sameLine++;
            line = room.Time.line;
        }
        var scores = pairs.Select(p => Math.Min(p.a.Relationships.With(p.b.Name).Affinity,
                                                p.b.Relationships.With(p.a.Name).Affinity)).ToArray();
        var today = scores.Select(x => x >= 60 ? 1 : x < -5 ? -1 : 0).ToArray();
        int changed = today.Where((g, i) => g != groups[i]).Count();
        groups = today;
        int close = groups.Count(g => g == 1), cold = groups.Count(g => g == -1);
        int initial = sim.Secrets.All.Count(s => s.Exposed && s.Source == null);
        string affinities = string.Join(" ", scores);
#if BASELINE
        string hearts = "";
#else
        string hearts = string.Concat(pairs.Select(p => room.Close(p.a, p.b) ? "1" : "0"));
#endif
        Console.WriteLine($"{seed},{day},{close},{pairs.Length - close - cold},{cold},{changed}," +
            $"{scores.Count(x => x == 100)},{scores.Count(x => x == -100)},{talks},{sim.Activities.PoolChats - pool}," +
            $"{sim.Secrets.All.Count(s => s.Exposed) - exposed},{sim.Secrets.All.Count - formed}," +
            $"{leaks},{ended},{hours:F3},{repeat},{same},{sameLine},{string.Join(",", counts.Skip(1))}," +
            $"{sim.Clock.GameMinutes},{affinities},{avoided},{initial},{leakSnub},{hearts}");
    }
    for (int i = 0; i < pairs.Length; i++)
    {
        var open = active.Where(g => Pair(g.owner, g.leak) == i).ToArray();
        Console.Error.WriteLine($"{seed},{pairs[i].a.Id}-{pairs[i].b.Id},{endedByPair[i]},{missed[i]}," +
            $"{open.Length},{open.Count(g => !shown.Contains(g.leak))}");
    }
    Console.Error.WriteLine($"{seed},distance,{apart[0]},{samples[0]},{apart[1]},{samples[1]}");
});
