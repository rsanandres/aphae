using System;
using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>
    /// Not a check but a measurement, run by name: what there is to cut from
    /// on a hundred days, and what every possible cut of them gets. The
    /// results are kept in unity/CUT_PACING.md.
    /// </summary>
    public class CutPacing
    {
        const int Seeds = 100;
        const string Letters = "ABCDF";
        static readonly EpisodeChoice[] Choices = { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn };

        sealed class Day
        {
            public int Seed;
            public EpisodeChoice Choice;
            public List<FootageClip> Offer;
            public int Recorded;
            public Episode Episode;
        }

        static List<Day> Days(int first, bool moves)
        {
            var days = new List<Day>();
            for (int seed = first; seed < first + Seeds; seed++)
                foreach (var choice in Choices)
                {
                    var episode = EpisodeStage.Play(moves ? EpisodePacing.WithMoves(seed) : EpisodeStage.New(seed), choice);
                    episode.StartCut();
                    days.Add(new Day { Episode = episode, Seed = seed, Choice = episode.Choice, Offer = episode.Cut.footage, Recorded = episode.Footage.Count });
                }
            return days;
        }

        internal static IEnumerable<FootageClip[]> Cuts(List<FootageClip> offer)
        {
            foreach (var a in offer)
                foreach (var b in offer)
                    foreach (var c in offer)
                        if (a != b && b != c && a != c)
                            yield return new[] { a, b, c };
        }

        static string Share(double part, double of) => $"{100 * part / of:0.0}%";

        [Test, Explicit("a measurement; run it by name")]
        public void Measure()
        {
            foreach (int first in new[] { 1, 1001 })
                foreach (bool moves in new[] { false, true })
                    Table(first, moves);
        }

        /// <summary>The footage of every day, one line each, to try other numbers on.</summary>
        [Test, Explicit("a print; run it by name")]
        public void Footage()
        {
            foreach (int first in new[] { 1, 1001 })
                foreach (bool moves in new[] { false, true })
                    foreach (var day in Days(first, moves))
                        Console.WriteLine($"DAY {day.Seed} {moves} {day.Choice} " + string.Join(" ", day.Offer.Select(c => $"{c.id},{c.kind},{c.who},{c.other},{c.about}")));
        }

        /// <summary>
        /// How much a secret that gets out through the cut moves what the cast feel about each other, next to one
        /// that is aired at 15:00. For every two people: the size of what comes of memories about it.
        /// </summary>
        [Test, Explicit("a measurement; run it by name")]
        public void WhatASecretCosts()
        {
            var after = new[] { 10, 420 };
            var cutFeel = after.Select(_ => new List<float>()).ToArray();
            var airFeel = after.Select(_ => new List<float>()).ToArray();
            var cutTrust = new List<float>();
            var airTrust = new List<float>();
            int days = 0;
            float Feel(Simulation sim, Secret secret)
            {
                float now = sim.Clock.GameMinutes, sum = 0f;
                int pairs = 0;
                foreach (var a in sim.Agents)
                    foreach (var b in sim.Agents)
                        if (a != b)
                        {
                            pairs++;
                            sum += Math.Abs(a.Memories.FeelingAbout(b.Id, now) - a.Memories.FeelingAbout(b.Id, now, m => m.Over == secret));
                        }
                return sum / pairs;
            }
            void Later(Episode episode, Secret secret, List<float>[] into)
            {
                float from = episode.Sim.Clock.GameMinutes;
                for (int i = 0; i < after.Length; i++)
                {
                    while (episode.Sim.Clock.GameMinutes < from + after[i])
                    {
                        if (!episode.IsRunning) episode.Sim.Tick(1f / 60f);
                        else if (episode.Card != null) episode.Answer(0);
                        else episode.Step();
                        if (EpisodeStage.AtWrap(episode)) break;
                    }
                    into[i].Add(Feel(episode.Sim, secret));
                }
            }
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var air = EpisodeStage.New(seed);
                EpisodeStage.Until(air, () => EpisodeStage.AtChoice(air), "the choice");
                if (!air.Tape.Secret.Exposed)
                {
                    float had = air.Sim.Producer.TrustOf(air.Owner);
                    air.Answer(0);
                    airTrust.Add(had - air.Sim.Producer.TrustOf(air.Owner));
                    Later(air, air.Tape.Secret, airFeel);
                }
                var episode = EpisodeStage.Play(EpisodeStage.New(seed), EpisodeChoice.Bury);
                episode.StartCut();
                Confession Said(FootageClip c) => episode.Sim.Secrets.Admissions.Single(a => a.Agent.Id == c.who && a.Minutes == c.minutes);
                var clip = episode.Cut.footage.Find(c => c.kind == "confession" && !Said(c).Secret.Exposed);
                if (clip == null)
                    continue;
                days++;
                episode.PickMoment(clip.id);
                foreach (var other in episode.Cut.footage.Where(c => c.secret == "").Take(2).ToList())
                    episode.PickMoment(other.id);
                episode.ShowCut();
                episode.KeepWatching();
                float before = 0f;
                var owner = Said(clip).Agent;
                while (episode.RunNight(1))
                    before = episode.Sim.Producer.TrustOf(owner);
                cutTrust.Add(before - episode.Sim.Producer.TrustOf(owner));
                Later(episode, Said(clip).Secret, cutFeel);
            }
            Console.WriteLine($"a booth secret that is still in is on offer on {days} of {Seeds} days");
            Console.WriteLine($"aired at 15:00, {airTrust.Count} days: " + string.Join(", ", after.Select((m, i) => $"after {m} minutes {airFeel[i].Average():0.00}")) + $"; the owner's trust in the producer {-airTrust.Average():0.0}");
            Console.WriteLine($"out through the cut, {days} days: " + string.Join(", ", after.Select((m, i) => $"after {m} minutes {cutFeel[i].Average():0.00}")) + $"; the owner's trust in the producer {-cutTrust.Average():0.0}");
        }

        /// <summary>Cuts of real days, as the player would read them.</summary>
        [Test, Explicit("a print; run it by name")]
        public void Samples()
        {
            var data = CutData.Load();

            void Print(Episode episode, FootageClip[] cut)
            {
                if (episode.Card.Kind == EpisodeCardKind.Grades)
                    episode.StartCut();
                foreach (int id in episode.Cut.picks.Where(p => p >= 0).ToList())
                    episode.PickMoment(id);
                foreach (var clip in cut)
                    episode.PickMoment(clip.id);
                episode.ShowCut();
                var card = episode.Card;
                for (int i = 0; i < 3; i++)
                {
                    var moment = card.Moments.Single(m => m.Place == i);
                    Console.WriteLine($"  {card.Places[i]}: {moment.TagWord} {moment.Time} {moment.Caption}. \"{moment.Line}\"");
                }
                foreach (var audience in card.Audiences)
                    Console.WriteLine($"  {audience.Name}: {audience.Letter}. {audience.Summary}\n    " + string.Join("\n    ", audience.Comments));
                foreach (var line in card.Lines.Concat(card.Warnings))
                    Console.WriteLine("  " + line.Text);
            }
            var wanted = new (string title, Func<string, bool> is_, int seed)[]
            {
                ("THE BLANKETS LOVE IT", g => g[0] == 'A' && g[1] >= 'D', 3), ("THE KEYHOLES LOVE IT", g => g[1] == 'A' && g[0] >= 'D', 11),
                ("BOTH LOVE IT", g => g == "AA", 20), ("A BAD ONE", g => g == "FF", 31), ("A BAD ONE FOR THE KEYHOLES", g => g[1] == 'F', 31),
            };
            foreach (var (title, wants, from) in wanted)
                for (int seed = from; ; seed++)
                {
                    var episode = EpisodeStage.Play(seed % 2 == 0 ? EpisodePacing.WithMoves(seed) : EpisodeStage.New(seed), Choices[seed % 3]);
                    episode.StartCut();
                    var cuts = Cuts(episode.Cut.footage.ToList()).Where(c => wants(Pair(episode, data, c))).ToList();
                    if (cuts.Count == 0)
                        continue;
                    Console.WriteLine($"\n{title} (seed {seed}, {Choices[seed % 3]})");
                    if (title == "BOTH LOVE IT")
                        foreach (var moment in episode.Card.Moments)
                            Console.WriteLine($"  on offer: {moment.TagWord} {moment.Time} {moment.Caption}. \"{moment.Line}\"");
                    Print(episode, cuts[cuts.Count / 2]);
                    break;
                }
            // Day 42, the same three in two orders.
            {
                var episode = EpisodeStage.Play(EpisodeStage.New(42), EpisodeChoice.Air);
                episode.StartCut();
                FootageClip Find(string kind, string who) => episode.Cut.footage.Find(c => c.kind == kind && c.who == who);
                var cut = new[] { Find("visit_unkind", "bob"), Find("confession", "bob"), Find("side_kind", "dave") };
                Console.WriteLine("\nTHE SAME THREE, TWO ORDERS (seed 42, Air)");
                Print(episode, cut);
                Console.WriteLine("  and the other way round");
                Print(episode, cut.Reverse().ToArray());
            }
            // Day 31, the bad cut that was sent first.
            {
                var episode = EpisodeStage.Play(EpisodeStage.New(31), EpisodeChoice.Bury);
                episode.StartCut();
                Console.WriteLine("\nTWO SECRETS AND A THANK YOU (seed 31, Bury)");
                Print(episode, new[] { episode.Cut.footage.Find(c => c.kind == "thanks"), episode.Cut.footage.Find(c => c.kind == "confession"), episode.Cut.footage.Find(c => c.kind == "booth_sore") });
            }
        }

        /// <summary>The night on every set with a booth, over many seeds: how long anybody stands still, and how long it takes to run.</summary>
        [Test, Explicit("a measurement; run it by name")]
        public void Night()
        {
            foreach (string set in new[] { "studio", "velvet", "arcade", "pool", "story_room" })
            {
                int most = 0;
                string who = "";
                double slowest = 0, all = 0;
                int alone = 0, offered = 0, ended = 0, could = 0;
                var which = new List<string>();
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    var sim = EpisodeStage.Set(seed, set);
                    var still = sim.Agents.ToDictionary(a => a.Id, _ => 0);
                    var brain = sim.Brain;
                    sim.Brain = agent => { still[agent.Id] = 0; return brain(agent); };
                    var episode = EpisodeStage.Play(new Episode(sim), Choices[seed % 3]);
                    episode.StartCut();
                    foreach (int id in episode.Cut.footage.Take(3).Select(c => c.id).ToList())
                        episode.PickMoment(id);
                    episode.ShowCut();
                    var at = sim.Agents.ToDictionary(a => a.Id, a => a.Position);
                    sim.Clock.TimeTick += _ =>
                    {
                        foreach (var agent in sim.Agents)
                        {
                            still[agent.Id] = agent.State == AgentState.Interacting || agent.State == AgentState.Talking || agent.Position != at[agent.Id] ? 0 : still[agent.Id] + 1;
                            at[agent.Id] = agent.Position;
                            if (still[agent.Id] > most)
                            {
                                most = still[agent.Id];
                                who = $"seed {seed} {agent.Id} {agent.State} {sim.Clock.TimeString}";
                            }
                        }
                    };
                    // What is in a cut changes nothing before the cast has watched it, so this is the same night for every cut of the day.
                    var clips = episode.Cut.footage.Where(c => c.secret != "").ToList();
                    var stillIn = sim.Secrets.All.Where(s => !s.Exposed && clips.Any(c => c.secret == s.Id && c.owner == s.Owner && c.since == s.Minutes)).ToList();
                    var inCut = stillIn.Where(s => clips.Any(c => episode.Cut.PlaceOf(c.id) >= 0 && c.secret == s.Id && c.owner == s.Owner && c.since == s.Minutes)).ToList();
                    var outAlone = new List<Secret>();
                    sim.Secrets.Exposed += s => { if (sim.Clock.GameMinutes < episode.Cut.due) outAlone.Add(s); };
                    could += stillIn.Count > 0 ? 1 : 0;
                    ended += inCut.Count > 0 ? 1 : 0;
                    episode.KeepWatching();
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    while (episode.RunNight(100000)) { }
                    slowest = Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
                    all += watch.Elapsed.TotalMilliseconds;
                    alone += outAlone.Intersect(inCut).Any() ? 1 : 0;
                    if (outAlone.Intersect(stillIn).Any())
                    {
                        offered++;
                        which.Add($"{seed} {Choices[seed % 3]}");
                    }
                }
                Console.WriteLine($"{set}, {Seeds} nights: the longest anybody stood still without making up their mind was {most} minutes ({who}); {all / Seeds:0} ms a night, slowest {slowest:0} ms");
                Console.WriteLine($"  a secret the player could have been warned about got out by itself before 08:00 on {offered} nights, of {could} with such a secret on the desk: {string.Join(", ", which)}; with the first three moments as the cut, {alone} of {ended}");
            }
        }

        static string Pair(Episode episode, CutData data, FootageClip[] clips)
        {
            var cut = new EpisodeCut { seed = episode.Cut.seed, footage = episode.Cut.footage, picks = clips.Select(c => c.id).ToArray() };
            return string.Concat(CutScreening.Grade(data, cut, episode).Select(g => g.letter));
        }

        [Test, Explicit("compare orders and desk cues")]
        public void DeskChoices()
        {
            var data = CutData.Load();
            var random = new List<string>();
            var guided = new List<string>();
            var winners = new List<string>();
            int changed = 0, triples = 0;
            string Tag(FootageClip c) => data.Of(c.kind).tag;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var episode = EpisodeStage.Play(EpisodeStage.New(seed), EpisodeChoice.Warn);
                episode.StartCut();
                var cut = episode.Cut;
                var offer = cut.footage;
                var opening = offer.First(c => Tag(c) == CutScreening.Request(data, cut, "keyholes"));
                var ending = offer.First(c => Tag(c) == CutScreening.Request(data, cut, "blankets"));
                var middle = offer.Where(c => c != opening && c != ending)
                    .OrderByDescending(c => c.Has(opening.who) || c.Has(ending.who))
                    .ThenByDescending(c => Tag(c) != Tag(opening) && Tag(c) != Tag(ending)).First();
                var orders = new Dictionary<string, HashSet<string>>();
                float best = float.NegativeInfinity;
                string winner = "";
                foreach (var clips in Cuts(offer))
                {
                    cut.picks = clips.Select(c => c.id).ToArray();
                    var grades = CutScreening.Grade(data, cut, episode);
                    string pair = string.Concat(grades.Select(g => g.letter));
                    random.Add(pair);
                    if (clips[0] == opening && clips[1] == middle && clips[2] == ending) guided.Add(pair);
                    string trio = string.Join(",", cut.picks.OrderBy(i => i));
                    if (!orders.ContainsKey(trio)) orders[trio] = new HashSet<string>();
                    orders[trio].Add(pair);
                    float score = grades.Sum(g => g.score);
                    if (score <= best) continue;
                    best = score;
                    winner = string.Join("/", clips.Select(Tag));
                }
                winners.Add(winner);
                triples += orders.Count;
                changed += orders.Values.Count(o => o.Count > 1);
            }
            foreach (var sample in new[] { random, guided })
                for (int i = 0; i < 2; i++)
                    Console.WriteLine($"{sample.Count} audience {i}: " + string.Join(" ", Letters.Select(l => Share(sample.Count(p => p[i] == l), sample.Count))));
            var top = winners.GroupBy(w => w).OrderByDescending(g => g.Count()).First();
            Console.WriteLine($"{top.Key} {top.Count()} of {Seeds}, swaps {Share(changed, triples)}");
        }

        static void Table(int first, bool moves)
        {
            var data = CutData.Load();
            var days = Days(first, moves);
            Console.WriteLine($"\n== seeds {first} to {first + Seeds - 1}, every choice, {(moves ? "two moves" : "no moves")}: {days.Count} days");
            var counts = days.Select(d => d.Offer.Count).OrderBy(n => n).ToList();
            var recorded = days.Select(d => d.Recorded).OrderBy(n => n).ToList();
            Console.WriteLine($"offered: lowest {counts[0]}, middle {counts[counts.Count / 2]}, highest {counts[counts.Count - 1]}, under six on {counts.Count(n => n < 6)} days. Written down: lowest {recorded[0]}, middle {recorded[recorded.Count / 2]}, highest {recorded[recorded.Count - 1]}");
            int person = days.Count(d => d.Offer.GroupBy(c => c.who).Max(g => g.Count()) * 2 > d.Offer.Count), kind = days.Count(d => d.Offer.GroupBy(c => c.kind).Max(g => g.Count()) * 2 > d.Offer.Count),
                tag = days.Count(d => d.Offer.GroupBy(c => data.Of(c.kind).tag).Max(g => g.Count()) * 2 > d.Offer.Count);
            Console.WriteLine($"more than half spoken by one person on {person} days, of one kind on {kind}, with one tag on {tag}; intro or last word on {days.Count(d => d.Offer.Any(c => c.kind == "intro" || c.kind.StartsWith("last_word")))}");
            Console.WriteLine("kinds offered: " + string.Join(", ", days.SelectMany(d => d.Offer).GroupBy(c => c.kind).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count() / (double)days.Count:0.00}")));

            int names = data.audiences.Length;
            var letters = new int[names, 5];
            long cuts = 0, bothA = 0, bothB = 0, trios = 0, turned = 0;
            int daysBoth = 0, daysA0 = 0, daysA1 = 0, daysF = 0, daysBothB = 0;
            var same = new int[5, 5];
            var recipes = new Dictionary<string, (int days, double a0, double a1, double both, double bothB)>();
            foreach (var day in days)
            {
                var byTags = new Dictionary<string, List<string>>();
                var trio = new Dictionary<string, HashSet<string>>();
                foreach (var cut in Cuts(day.Offer))
                {
                    string got = Pair(day.Episode, data, cut);
                    cuts++;
                    for (int i = 0; i < names; i++)
                        letters[i, Letters.IndexOf(got[i])]++;
                    same[Letters.IndexOf(got[0]), Letters.IndexOf(got[1])]++;
                    string tags = string.Join(" ", cut.Select(c => data.Of(c.kind).tag));
                    if (!byTags.TryGetValue(tags, out var these)) byTags[tags] = these = new List<string>();
                    these.Add(got);
                    string three = string.Join(",", cut.Select(c => c.id).OrderBy(x => x));
                    if (!trio.TryGetValue(three, out var orders)) trio[three] = orders = new HashSet<string>();
                    orders.Add(got);
                }
                trios += trio.Count;
                turned += trio.Values.Count(o => o.Count > 1);
                var all = byTags.Values.SelectMany(x => x).ToList();
                bothA += all.Count(g => g == "AA");
                bothB += all.Count(g => g[0] <= 'B' && g[1] <= 'B');
                daysBoth += all.Contains("AA") ? 1 : 0;
                daysBothB += all.Any(g => g[0] <= 'B' && g[1] <= 'B') ? 1 : 0;
                daysA0 += all.Any(g => g[0] == 'A') ? 1 : 0;
                daysA1 += all.Any(g => g[1] == 'A') ? 1 : 0;
                daysF += all.Any(g => g == "FF" || g == "DF" || g == "FD" || g == "DD") ? 1 : 0;
                foreach (var entry in byTags)
                {
                    recipes.TryGetValue(entry.Key, out var r);
                    double n = entry.Value.Count;
                    recipes[entry.Key] = (r.days + 1, r.a0 + entry.Value.Count(g => g[0] == 'A') / n, r.a1 + entry.Value.Count(g => g[1] == 'A') / n, r.both + entry.Value.Count(g => g == "AA") / n, r.bothB + entry.Value.Count(g => g[0] <= 'B' && g[1] <= 'B') / n);
                }
            }
            for (int i = 0; i < names; i++)
                Console.WriteLine($"{data.audiences[i].id}: " + string.Join(", ", Letters.Select((l, n) => $"{l} {Share(letters[i, n], cuts)}")));
            Console.WriteLine($"{cuts} cuts. A from both: {Share(bothA, cuts)} of cuts, and some cut can on {Share(daysBoth, days.Count)} of days. B or better from both: {Share(bothB, cuts)} of cuts, {Share(daysBothB, days.Count)} of days");
            Console.WriteLine($"an A to be had from each: {Share(daysA0, days.Count)} and {Share(daysA1, days.Count)} of days. D or worse from both to be had: {Share(daysF, days.Count)} of days");
            Console.WriteLine($"order alone changes a grade for {Share(turned, trios)} of threes");
            Console.WriteLine("first audience down, second across, % of cuts\n" + string.Join("\n", Enumerable.Range(0, 5).Select(a => $"  {Letters[a]} " + string.Join(" ", Enumerable.Range(0, 5).Select(b => $"{100.0 * same[a, b] / cuts,5:0.0}")))));
            void Best(string what, Func<(int days, double a0, double a1, double both, double bothB), double> by) => Console.WriteLine($"best recipes for {what} (tags in order; share of all days it can be made and wins): " +
                string.Join("; ", recipes.OrderByDescending(r => by(r.Value)).Take(4).Select(r => $"{r.Key} {Share(by(r.Value), days.Count)} (can be made on {Share(r.Value.days, days.Count)})")));
            Best("A from " + data.audiences[0].id, r => r.a0);
            Best("A from " + data.audiences[1].id, r => r.a1);
            Best("A from both", r => r.both);
            Best("B from both", r => r.bothB);
        }
    }
}
