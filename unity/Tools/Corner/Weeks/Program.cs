using Aphae.Core;
using System.Globalization;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

const int fps = 12, hour = 3600 * fps;
Console.WriteLine("seed,day,close,middle,cold,changed,top,bottom,talks,poolChats,out,formed,leaks,ended,hours,repeat,samePair,sameLine,splash,snub,volley,crush,party,drench,lastDrink,spill,minutes,affinities,avoided,startingOut,leakSnub");
Parallel.For(1, 1 + (args.Length > 0 ? int.Parse(args[0]) : 20),
    new ParallelOptions { MaxDegreeOfParallelism = 6 }, seed =>
{
    var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), seed);
    var room = new CornerRhythm(sim);
    var pairs = (from a in sim.Agents from b in sim.Agents where string.CompareOrdinal(a.Id, b.Id) < 0
                 select (a, b)).ToArray();
    var groups = new int[pairs.Length];
    int frame = 0, talks = 0, leaks = 0;
    var active = new List<(AgentSim owner, Memory leak, int start)>();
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
        var counts = new int[Enum.GetValues<CornerMoment>().Length];
        for (int i = 0; i < 8 * hour; i++)
        {
            frame++;
            room.Tick(1f / fps, false);
            if (frame % (60 * fps) == 0)
            {
                for (int k = active.Count - 1; k >= 0; k--)
                {
                    var (owner, leak, start) = active[k];
                    if (owner.Memories.All.Contains(leak) && leak.StrengthAt(sim.Clock.GameMinutes) <= -SocialMemory.Threshold) continue;
                    active.RemoveAt(k);
                    ended++;
                    hours += (frame - start) / (double)hour;
                }
            }
            if (room.Time.age != 0) continue;
            counts[(int)room.Moment]++;
            if (room.Moment == CornerMoment.Snub && active.Any(g =>
                ((g.owner == room.First && g.leak.Who == room.Second.Id) ||
                 (g.owner == room.Second && g.leak.Who == room.First.Id)) &&
                g.owner.Memories.All.Contains(g.leak) && g.leak.StrengthAt(sim.Clock.GameMinutes) <= -SocialMemory.Threshold))
                leakSnub++;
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
        Console.WriteLine($"{seed},{day},{close},{pairs.Length - close - cold},{cold},{changed}," +
            $"{scores.Count(x => x == 100)},{scores.Count(x => x == -100)},{talks},{sim.Activities.PoolChats - pool}," +
            $"{sim.Secrets.All.Count(s => s.Exposed) - exposed},{sim.Secrets.All.Count - formed}," +
            $"{leaks},{ended},{hours:F3},{repeat},{same},{sameLine},{string.Join(",", counts.Skip(1))}," +
            $"{sim.Clock.GameMinutes},{affinities},{avoided},{initial},{leakSnub}");
    }
});
