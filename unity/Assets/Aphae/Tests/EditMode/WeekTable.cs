using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>
    /// What a week in each set leaves behind: feelings, friends, confessions, secrets, talks.
    /// The pull request that adds a set shows this table. It runs only by name.
    /// </summary>
    public class WeekTable
    {
        const float Frame = 1f / 60f;
        const int Day = 60 * 1440;

        public sealed class Week
        {
            public double Mean, Low = 100, High = -100, Friends, Rivals, Close, Confessions, Out, Talks, LowestNeed = 100;
        }

        static Simulation Open(string set, int seed) => PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(set), seed);

        /// <summary>Each seed is played twice: as it comes, and with Boo and Dot starting at 40 and Boo and Mona at -30.</summary>
        public static Week Of(string set, int seeds, int days = 7)
        {
            var week = new Week();
            for (int seed = 1; seed <= seeds; seed++)
            {
                var sim = Open(set, seed);
                int confessions = 0, secrets = 0, talks = 0;
                sim.Secrets.Admitted += _ => confessions++;
                sim.Secrets.Exposed += _ => secrets++;
                sim.Conversations.Started += _ => talks++;
                for (int step = 0; step < Day * days; step++)
                {
                    sim.Tick(Frame);
                    if (step % 600 == 0)
                        week.LowestNeed = Math.Min(week.LowestNeed, sim.Agents.Min(a => NeedTypes.Core.Min(n => a.Needs.Get(n))));
                }
                var all = sim.Agents.SelectMany(a => sim.Agents.Where(b => b != a).Select(b => a.Relationships.With(b.Name).Affinity)).ToList();
                week.Mean += all.Average() / seeds;
                week.Low = Math.Min(week.Low, all.Min());
                week.High = Math.Max(week.High, all.Max());
                week.Friends += all.Count(v => v > 30f) / (double)seeds;
                week.Confessions += confessions / (double)(seeds * days);
                week.Out += secrets / (double)(seeds * days);
                week.Talks += talks / (double)(seeds * days);

                sim = Open(set, seed);
                AgentSim boo = sim.Agents[0], dot = sim.Agents[1], mona = sim.Agents[3];
                boo.Relationships.With(dot.Name).Affinity = dot.Relationships.With(boo.Name).Affinity = 40f;
                boo.Relationships.With(mona.Name).Affinity = mona.Relationships.With(boo.Name).Affinity = -30f;
                for (int step = 0; step < Day * days; step++)
                    sim.Tick(Frame);
                week.Close += (boo.Relationships.With(dot.Name).Affinity + dot.Relationships.With(boo.Name).Affinity) / 2.0 / seeds;
                week.Rivals += (boo.Relationships.With(mona.Name).Affinity + mona.Relationships.With(boo.Name).Affinity) / 2.0 / seeds;
            }
            return week;
        }

        [Test, Explicit("Prints the table for every set. Takes a minute or two.")]
        public void Print()
        {
            string only = Environment.GetEnvironmentVariable("APHAE_WEEK_SETS");
            string[] sets = string.IsNullOrEmpty(only) ? new[] { "story_room", "pool", "arcade", "studio", "velvet" } : only.Split(',');
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("APHAE_WEEK_SEEDS"), out int n) ? n : 30;
            var weeks = new Dictionary<string, Week>();
            Parallel.ForEach(sets, set =>
            {
                var week = Of(set, seeds);
                lock (weeks) weeks[set] = week;
            });
            void Row(string name, Func<Week, string> cell) => Console.WriteLine($"| {name} | {string.Join(" | ", sets.Select(s => cell(weeks[s])))} |");
            Console.WriteLine("| | " + string.Join(" | ", sets) + " |");
            Row("Mean feeling between two people", w => w.Mean.ToString("0.0"));
            Row("Lowest and highest", w => $"{w.Low:0.0}, {w.High:0.0}");
            Row("Friends, of 20 one-way feelings", w => w.Friends.ToString("0.0"));
            Row("A pair that starts at -30 ends at", w => w.Rivals.ToString("+0.0;-0.0"));
            Row("A pair that starts at +40 ends at", w => w.Close.ToString("0.0"));
            Row("Confessions a day", w => w.Confessions.ToString("0.0"));
            Row("Secrets that get out a day", w => w.Out.ToString("0.0"));
            Row("Talks a day", w => w.Talks.ToString("0.0"));
            Row("Lowest any need got", w => w.LowestNeed.ToString("0.0"));
        }

        /// <summary>Splashes a game day at the Pool, all five together, as it comes.</summary>
        public static (double All, double Annoying, SortedDictionary<string, int> Lines) SplashesOf(int seeds, int days = 7)
        {
            int all = 0, annoying = 0;
            var pairs = new SortedDictionary<string, int>();
            Parallel.For(1, seeds + 1, seed =>
            {
                var sim = Open("pool", seed);
                sim.Activities.Splashed += (from, to, funny) =>
                {
                    lock (pairs)
                    {
                        all++;
                        if (funny)
                            return;
                        annoying++;
                        string key = $"{CastNames.Of(from)} splashes {CastNames.Of(to)}";
                        pairs[key] = pairs.TryGetValue(key, out int n) ? n + 1 : 1;
                    }
                };
                for (int step = 0; step < Day * days; step++)
                    sim.Tick(Frame);
            });
            return (all / (double)(seeds * days), annoying / (double)(seeds * days), pairs);
        }

        [Test, Explicit("Prints how often somebody is splashed at the Pool, and how often that is annoying.")]
        public void PrintSplashes()
        {
            var (all, annoying, pairs) = SplashesOf(120);
            Console.WriteLine($"splashes a day {all:0.00}, annoying {annoying:0.000}, one in {1 / annoying:0.0} days");
            foreach (var pair in pairs)
                Console.WriteLine($"  {pair.Key}: {pair.Value}");
        }

        [Test, Explicit("Prints how much each place at the Pool is used, and by whom.")]
        public void PrintPoolUse()
        {
            const int seeds = 30, days = 7;
            var uses = new SortedDictionary<string, int>();
            double swims = 0, shared = 0, dips = 0, drinks = 0, chats = 0, splashes = 0, sour = 0, declines = 0;
            for (int seed = 1; seed <= seeds; seed++)
            {
                var sim = Open("pool", seed);
                sim.InteractionFinished += (a, o) =>
                {
                    foreach (string key in new[] { o.Id, $"{o.Type} by {CastNames.Of(a)}" })
                        uses[key] = uses.TryGetValue(key, out int n) ? n + 1 : 1;
                };
                sim.Activities.Splashed += (_, __, funny) => sour += funny ? 0 : 1;
                for (int step = 0; step < Day * days; step++)
                    sim.Tick(Frame);
                var act = sim.Activities;
                swims += act.Swims; shared += act.SharedSwims; dips += act.Dips; drinks += act.TableDrinks;
                chats += act.PoolChats; splashes += act.Splashes; declines += act.ShyDanceDeclines;
            }
            double all = seeds * days;
            Console.WriteLine($"a day: swims {swims / all:0.0} (shared {shared / all:0.0}), edge {dips / all:0.0}, table {drinks / all:0.0}, chats {chats / all:0.0}, splashes {splashes / all:0.00} (annoying {sour / all:0.00}), too shy {declines / all:0.0}");
            foreach (var use in uses)
                Console.WriteLine($"  {use.Key}: {use.Value / all:0.00}");
        }

        /// <summary>What happens at the round table and the card wall in a game day, all five together, as it comes.</summary>
        public static SortedDictionary<string, double> PitchesOf(int seeds, int days = 7)
        {
            var count = new SortedDictionary<string, double>();
            Parallel.For(1, seeds + 1, seed =>
            {
                var mine = new SortedDictionary<string, double>();
                void One(string key, double n = 1) => mine[key] = mine.TryGetValue(key, out double had) ? had + n : n;
                var sim = Open("story_room", seed);
                sim.Activities.Pitched += _ => One("pitches");
                sim.Activities.PitchAnswered += (pitcher, from, how) =>
                {
                    One("answer " + how);
                    if (how == PitchAnswer.ShootsDown)
                        One($"  {CastNames.Of(from)} shoots down {CastNames.Of(pitcher)}");
                };
                sim.Activities.CardMissed += (owner, by, minds) => One(minds ? "card grudges" : "card shrugs");
                sim.InteractionFinished += (_, obj) => One("use " + obj.Id);
                for (int step = 0; step < Day * days; step++)
                    sim.Tick(Frame);
                One("nobody came", sim.Activities.PitchesNobodyCameFor);
                One("stuck", sim.Activities.TimesStuck);
                lock (count)
                    foreach (var pair in mine)
                        count[pair.Key] = (count.TryGetValue(pair.Key, out double had) ? had : 0) + pair.Value / (seeds * days);
            });
            return count;
        }

        [Test, Explicit("Prints how often an idea is pitched and shot down in the Story room, and how often a moved card is held against somebody.")]
        public void PrintPitches()
        {
            var count = PitchesOf(120);
            foreach (string key in new[] { "answer ShootsDown", "card grudges" })
                if (count.TryGetValue(key, out double a))
                    Console.WriteLine($"{key}: one in {1 / a:0.0} days");
            foreach (var pair in count)
                Console.WriteLine($"{pair.Key}: {pair.Value:0.000} a day");
        }
    }
}
