using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>
    /// Not a check but a measurement, run by name: how a hundred episodes end
    /// with each of the three choices. The results are kept in
    /// unity/EPISODE_PACING.md.
    /// </summary>
    public class EpisodePacing
    {
        const int Seeds = 100;

        // With somebody listening, as in the game. What is said as someone sits down or whispers is only drawn then.
        static Episode New(int seed, EpisodeData data = null)
        {
            var episode = EpisodeStage.New(seed, data);
            episode.Sim.Secrets.BoothLine += (_, __, ___) => { };
            episode.Sim.Secrets.Whispered += (_, __, ___) => { };
            return episode;
        }

        [Test, Explicit("a measurement; run it by name")]
        public void Measure()
        {
            foreach (int first in new[] { 1, 101, 1001 })
                Table(first);
        }

        [Test, Explicit("a measurement; run it by name")]
        public void WhoseTape()
        {
            foreach (int first in new[] { 1, 101, 1001 })
            {
                var owners = new List<string>();
                int sent = 0;
                for (int seed = first; seed < first + Seeds; seed++)
                {
                    var episode = New(seed);
                    EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
                    owners.Add(episode.Owner.Id);
                    sent += episode.TimesSent > 0 ? 1 : 0;
                }
                TestContext.WriteLine($"seeds {first} to {first + Seeds - 1}: " + string.Join(", ", owners.GroupBy(o => o).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")) + $"; sent {sent}");
            }
        }

        [Test, Explicit("a measurement; run it by name")]
        public void MeasureWithMoves()
        {
            foreach (int first in new[] { 1, 101, 1001 })
                Table(first, moves: true);
        }

        // Both moves, of any kind and on anyone, at any two times between the tape and the choice. The same for all three choices.
        internal static Episode WithMoves(int seed) => WithMoves(seed, Midday.Moves);

        static Episode WithMoves(int seed, Midday midday) => WithMoves(New(seed), seed, midday);

        static Episode WithMoves(Episode episode, int seed, Midday midday)
        {
            if (midday == Midday.Nothing)
                return episode;
            if (midday == Midday.RumoursAboutOwner || midday == Midday.OwnerPutOffAFriend || midday == Midday.StarForOwner)
                return WithAPlan(episode, midday);
            var rng = new System.Random(seed * 31 + 17);
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            var sim = episode.Sim;
            float now = sim.Clock.GameMinutes, left = EpisodeData.Minutes(episode.Data.choice) - now - 1f;
            foreach (float at in new[] { now + (float)rng.NextDouble() * left, now + (float)rng.NextDouble() * left }.OrderBy(t => t))
            {
                EpisodeStage.Until(episode, () => sim.Clock.GameMinutes >= Mathf.Floor(at), "the next move");
                if (midday == Midday.Nudge)
                {
                    sim.Value();
                    return episode;
                }
                var cast = sim.Agents.ToList();
                if (midday == Midday.MovesOnOthers)
                    cast.Remove(episode.Owner);
                int a = rng.Next(cast.Count), b = (a + 1 + rng.Next(cast.Count - 1)) % cast.Count;
                var move = (ProducerMove)rng.Next(3);
                if (midday == Midday.MovesOnOwner && cast[a] != episode.Owner && (move == ProducerMove.PickStar || cast[b] != episode.Owner))
                    a = cast.IndexOf(episode.Owner); // told the rumour, given the star, or sat with whoever it was
                if (a == b)
                    b = (a + 1) % cast.Count;
                sim.Producer.Issue(move, cast[a], cast[b]);
            }
            return episode;
        }

        enum Midday { Nothing, Nudge, Moves, MovesOnOwner, MovesOnOthers, RumoursAboutOwner, OwnerPutOffAFriend, StarForOwner }

        // Two rumours with a plan behind them, at 14:00 and 14:15. One of them believed is enough to see it work.
        static Episode WithAPlan(Episode episode, Midday midday)
        {
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            var sim = episode.Sim;
            var owner = episode.Owner;
            var others = sim.Agents.Where(a => a != owner).ToList();
            var targets = midday == Midday.RumoursAboutOwner
                ? others.OrderByDescending(a => a.Personality.Agreeableness + a.Relationships.With(owner.Name).Affinity * 0.004f) // likeliest to be kind
                : others.OrderByDescending(a => owner.Relationships.With(a.Name).Trust); // likeliest to be told
            string[] at = { "14:00", "14:15" };
            var two = targets.Take(2).ToList();
            for (int i = 0; i < 2; i++)
            {
                EpisodeStage.Until(episode, () => EpisodeStage.AtChoice(episode) || sim.Clock.GameMinutes >= EpisodeData.Minutes(at[i]), at[i]);
                if (EpisodeStage.AtChoice(episode))
                    break;
                if (midday == Midday.StarForOwner)
                {
                    sim.Producer.Issue(ProducerMove.PickStar, owner, null);
                    break;
                }
                if (midday == Midday.RumoursAboutOwner)
                    sim.Producer.Issue(ProducerMove.PlantRumour, two[i], owner);
                else
                    sim.Producer.Issue(ProducerMove.PlantRumour, owner, two[i]);
            }
            return episode;
        }

        /// <summary>
        /// How much the moves change, against the same seed and choice without
        /// them. Any small thing sends the rest of a day another way, so the
        /// same is asked of one extra draw from the cast's random numbers.
        /// </summary>
        [Test, Explicit("a measurement; run it by name")]
        public void DoTheMovesMatter()
        {
            var plain = Outcomes(Midday.Nothing);
            foreach (var midday in new[] { Midday.Nothing, Midday.Nudge, Midday.Moves, Midday.MovesOnOwner, Midday.MovesOnOthers, Midday.RumoursAboutOwner, Midday.OwnerPutOffAFriend })
            {
                var other = midday == Midday.Nothing ? Outcomes(Midday.Nothing) : Outcomes(midday);
                int endings = 0, stands = 0;
                int[] each = new int[3], eachStands = new int[3], named = new int[3], mentioned = new int[3];
                for (int i = 0; i < plain.Count; i++)
                {
                    if (plain[i].ending != other[i].ending) { endings++; each[i / Seeds]++; }
                    if (plain[i].stands != other[i].stands) { stands++; eachStands[i / Seeds]++; }
                    named[i / Seeds] += other[i].named ? 1 : 0;
                    mentioned[i / Seeds] += other[i].mentioned ? 1 : 0;
                }
                TestContext.WriteLine($"{midday}: another ending in {endings} of {plain.Count} (Air {each[0]}, Bury {each[1]}, Warn {each[2]}), someone stands differently in {stands} (Air {eachStands[0]}, Bury {eachStands[1]}, Warn {eachStands[2]}); " +
                    $"the wrap names a move in {named.Sum()} (Air {named[0]}, Bury {named[1]}, Warn {named[2]}); the choice card spoke of one in {mentioned[0]} of {Seeds}");
                TestContext.WriteLine("    " + string.Join(", ", other.GroupBy(o => o.ending).OrderBy(g => g.Key).Select(g => $"{g.Key} {100f * g.Count() / other.Count:0}%")));
            }
        }

        /// <summary>
        /// Whether rumours about the owner make an evening harsher, on average.
        /// The seeds, the measure and the pass mark were settled before the one
        /// run there was: not to be run again on other seeds until it passes.
        /// </summary>
        [Test, Explicit("a measurement; run it by name")]
        public void DoRumoursMakeItHarsher() => Direction(3001, 500);

        static void Direction(int first, int seeds)
        {
            var choices = new[] { EpisodeChoice.Air, EpisodeChoice.Bury };
            bool Harsh(EpisodeEnding ending) => ending == EpisodeEnding.OutAndAlone || ending == EpisodeEnding.InAndFellOut;
            var harsh = new Dictionary<Midday, double[]>(); // the share of a seed's two episodes
            foreach (var midday in new[] { Midday.Nothing, Midday.Nudge, Midday.RumoursAboutOwner, Midday.StarForOwner })
            {
                var all = Outcomes(midday, first, seeds, choices);
                harsh[midday] = Enumerable.Range(0, seeds).Select(i => choices.Select((_, c) => Harsh(all[c * seeds + i].ending) ? 1.0 : 0.0).Average()).ToArray();
                for (int c = 0; c < choices.Length; c++)
                {
                    var these = all.Skip(c * seeds).Take(seeds).ToList();
                    int Stands(string how) => these.Sum(o => o.stands.Split(',').Count(x => x.EndsWith(" " + how)));
                    TestContext.WriteLine($"{midday}, {choices[c]}: " + string.Join(", ", these.GroupBy(o => o.ending).OrderBy(g => g.Key).Select(g => $"{g.Key} {100.0 * g.Count() / seeds:0.0}%")) +
                        $"; of the four others, for {Stands("for") / (double)seeds:0.00}, against {Stands("against") / (double)seeds:0.00}");
                }
                TestContext.WriteLine($"{midday}: harsh {100 * harsh[midday].Average():0.0}%");
            }
            var rng = new System.Random(20261215);
            (double mean, double low, double high) Against(Midday what, Midday than)
            {
                var difference = harsh[what].Zip(harsh[than], (a, b) => 100 * (a - b)).ToArray();
                var means = Enumerable.Range(0, 10000).Select(_ => Enumerable.Range(0, seeds).Sum(__ => difference[rng.Next(seeds)]) / seeds).OrderBy(x => x).ToArray();
                return (difference.Average(), means[250], means[9749]);
            }
            var nothing = Against(Midday.RumoursAboutOwner, Midday.Nothing);
            var draw = Against(Midday.RumoursAboutOwner, Midday.Nudge);
            TestContext.WriteLine($"rumours against nothing: {nothing.mean:+0.0;-0.0} points, 95% from {nothing.low:0.0} to {nothing.high:0.0}");
            TestContext.WriteLine($"rumours against one extra draw: {draw.mean:+0.0;-0.0} points, 95% from {draw.low:0.0} to {draw.high:0.0}");
            foreach (var (what, than) in new[] { (Midday.Nudge, Midday.Nothing), (Midday.StarForOwner, Midday.Nothing) })
            {
                var other = Against(what, than);
                TestContext.WriteLine($"for information, {what} against {than}: {other.mean:+0.0;-0.0} points, 95% from {other.low:0.0} to {other.high:0.0}");
            }
            TestContext.WriteLine(nothing.mean >= 5 && nothing.low > 0 && draw.low > 0 ? "PASSES" : "DOES NOT PASS");
        }

        static readonly (string from, string to)[] PartsOfTheDay = { ("08:00", "11:00"), ("11:00", "15:00"), ("15:00", "19:00"), ("19:00", "22:00") };

        /// <summary>How long nobody says anything, in four parts of the day, and what everyone is doing and deciding meanwhile.</summary>
        [Test, Explicit("a measurement; run it by name")]
        public void Silence()
        {
            foreach (bool moves in new[] { false, true })
            {
                foreach (var choice in new[] { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn })
                    Silence(moves, choice);
            }
        }

        static void Silence(bool moves, EpisodeChoice choice)
        {
            int parts = PartsOfTheDay.Length;
            var longest = Enumerable.Range(0, parts).Select(_ => new List<float>()).ToArray();
            var silent = Enumerable.Range(0, parts).Select(_ => new List<int>()).ToArray();
            var doing = Enumerable.Range(0, parts).Select(_ => new Dictionary<string, int>()).ToArray();
            var deciding = Enumerable.Range(0, parts).Select(_ => new Dictionary<string, int>()).ToArray();
            var needs = Enumerable.Range(0, parts).Select(_ => new Dictionary<string, List<float>>()).ToArray();
            int Part(float minutes) => System.Array.FindIndex(PartsOfTheDay, p => minutes >= EpisodeData.Minutes(p.from) && minutes < EpisodeData.Minutes(p.to));
            void Count(Dictionary<string, int> into, string what) => into[what] = into.TryGetValue(what, out int n) ? n + 1 : 1;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var episode = New(seed);
                var sim = episode.Sim;
                var spoken = new List<float>();
                void Spoke() => spoken.Add(sim.Clock.GameMinutes);
                sim.Conversations.LineSpoken += (_, __, ___, ____, _____, ______) => Spoke();
                sim.Secrets.BoothLine += (_, __, ___) => Spoke();
                sim.Secrets.Whispered += (_, __, ___) => Spoke();
                episode.Said += (_, __, ___) => Spoke();
                var brain = sim.Brain;
                sim.Brain = agent =>
                {
                    var decision = brain(agent);
                    int part = Part(sim.Clock.GameMinutes);
                    if (part < 0)
                        return decision;
                    var urgent = agent.Needs.MostUrgent();
                    string why = agent.Needs.Get(urgent) > 70f ? "nothing pressing" : "wants " + urgent.ToString().ToLowerInvariant();
                    string what = decision.Action == ActionType.TalkToAgent ? "goes to talk" : decision.Object != null ? "goes to " + decision.Object.Type : decision.Action.ToString().ToLowerInvariant();
                    string extra = decision.Memory != null && decision.Action != ActionType.TalkToAgent ? ", avoiding someone" : "";
                    Count(deciding[part], why + ": " + what + extra);
                    return decision;
                };
                sim.Clock.TimeTick += _ =>
                {
                    int part = Part(sim.Clock.GameMinutes);
                    if (part < 0 || (spoken.Count > 0 && sim.Clock.GameMinutes - spoken[spoken.Count - 1] < 10f))
                        return; // only once it has been quiet for ten minutes
                    foreach (var agent in sim.Agents)
                    {
                        Count(doing[part], agent.State == AgentState.Interacting ? "at " + agent.UsingObject.Type : agent.State.ToString().ToLowerInvariant());
                        foreach (var need in new[] { NeedType.Energy, NeedType.Hunger, NeedType.Productivity, NeedType.Social })
                        {
                            if (!needs[part].TryGetValue(need.ToString(), out var all))
                                needs[part][need.ToString()] = all = new List<float>();
                            all.Add(agent.Needs.Get(need));
                        }
                    }
                };
                EpisodeStage.Play(moves ? WithMoves(episode, seed, Midday.Moves) : episode, choice);
                for (int part = 0; part < parts; part++)
                {
                    float from = EpisodeData.Minutes(PartsOfTheDay[part].from), to = EpisodeData.Minutes(PartsOfTheDay[part].to);
                    var inside = spoken.Where(m => m >= from && m < to).OrderBy(m => m).Prepend(from).Append(to).ToList();
                    longest[part].Add(inside.Zip(inside.Skip(1), (a, b) => b - a).Max());
                    silent[part].Add((int)(to - from) - spoken.Where(m => m >= from && m < to).Select(m => (int)m).Distinct().Count());
                }
            }
            TestContext.WriteLine($"\n{choice}, {(moves ? "both moves" : "no moves")}, {Seeds} seeds");
            TestContext.WriteLine("| Part | Longest silence: median | one in ten over | worst | Minutes with no line: average | share |\n|---|---|---|---|---|---|");
            for (int part = 0; part < parts; part++)
            {
                var sorted = longest[part].OrderBy(x => x).ToList();
                float length = EpisodeData.Minutes(PartsOfTheDay[part].to) - EpisodeData.Minutes(PartsOfTheDay[part].from);
                TestContext.WriteLine($"| {PartsOfTheDay[part].from} to {PartsOfTheDay[part].to} | {sorted[Seeds / 2]:0} | {sorted[Seeds * 9 / 10]:0} | {sorted[Seeds - 1]:0} | {silent[part].Average():0} | {100 * silent[part].Average() / length:0}% |");
            }
            string Top(Dictionary<string, int> of) => string.Join(", ", of.OrderByDescending(x => x.Value).Take(9).Select(x => $"{x.Key} {100f * x.Value / of.Values.Sum():0}%"));
            for (int part = 0; part < parts; part++)
            {
                TestContext.WriteLine($"{PartsOfTheDay[part].from} while quiet: {Top(doing[part])}; " + string.Join(", ", needs[part].Select(n => $"{n.Key} {n.Value.Average():0}")));
                TestContext.WriteLine($"   decisions ({deciding[part].Values.Sum() / Seeds} a day): {Top(deciding[part])}");
            }
        }

        /// <summary>Every decision, line and memory of two days of free play, as one number a seed: the same here and on main if free play is as it was.</summary>
        [Test, Explicit("a measurement; run it by name")]
        public void FreePlayPrint()
        {
            foreach (string set in new[] { "studio", "velvet" })
                for (int seed = 1; seed <= 40; seed++)
                {
                    var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(set), seed);
                    ulong print = 14695981039346656037;
                    int events = 0;
                    void Note(string what)
                    {
                        events++;
                        foreach (char c in sim.Clock.GameMinutes.ToString("R") + what)
                            print = (print ^ c) * 1099511628211;
                    }
                    sim.ActionStarted += (a, d) => Note($"{a.Id} {a.Position.x:R} {a.Position.y:R} {d.Reason}");
                    sim.InteractionFinished += (a, o) => Note($"{a.Id} used {o.Type} {a.Needs.Get(NeedType.Energy):R}");
                    sim.Conversations.LineSpoken += (_, who, to, line, kind, tone) => Note($"{who.Id} {to.Id} {line} {kind} {tone}");
                    sim.Remembered += (a, m) => Note($"{a.Id} {m.Who} {m.Kind} {m.Strength:R}");
                    sim.Secrets.BoothLine += (c, line, _) => Note(c.Agent.Id + line);
                    sim.Secrets.Whispered += (a, b, line) => Note(a.Id + b.Id + line);
                    while (sim.Clock.GameMinutes < 2 * 1440f)
                        sim.Tick(1f / 60f);
                    TestContext.WriteLine($"PRINT {set} {seed} {events} {print:x}");
                }
        }

        /// <summary>Everything that has to stay true with more talk in the day: first without what keeps it from going quiet, then with it.</summary>
        [Test, Explicit("a measurement; run it by name")]
        public void Chats()
        {
            foreach (int first in new[] { 1, 101, 1001 })
                foreach (bool moves in new[] { false, true })
                {
                    Dictionary<string, (float middle, float worst)> without = null;
                    Chats(first, paced: false, moves, ref without);
                    Chats(first, paced: true, moves, ref without);
                }
        }

        static void Chats(int first, bool paced, bool moves, ref Dictionary<string, (float middle, float worst)> without)
        {
            var choices = new[] { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn };
            int parts = PartsOfTheDay.Length;
            var runs = new List<Episode>();
            var lows = new Dictionary<string, List<float>>();
            var text = new System.Text.StringBuilder($"\n=== {(paced ? "as it is" : "without")}, {(moves ? "both moves" : "no moves")}, seeds {first} to {first + Seeds - 1}\n");
            float talks = 0f, repeats = 0f, lines = 0f;
            int alreadyOut = 0, byThemselves = 0;
            foreach (var choice in choices)
            {
                var longest = Enumerable.Range(0, parts).Select(_ => new List<float>()).ToArray();
                var started = new int[parts];
                for (int seed = first; seed < first + Seeds; seed++)
                {
                    var data = EpisodeData.Load();
                    if (!paced)
                        data.pace.from = "23:00";
                    var episode = New(seed, data);
                    var sim = episode.Sim;
                    var spoken = new List<float>();
                    var said = new List<string>();
                    var low = new Dictionary<string, float>();
                    void Spoke() => spoken.Add(sim.Clock.GameMinutes);
                    sim.Conversations.Started += _ => { for (int p = 0; p < parts; p++) if (sim.Clock.GameMinutes >= EpisodeData.Minutes(PartsOfTheDay[p].from) && sim.Clock.GameMinutes < EpisodeData.Minutes(PartsOfTheDay[p].to)) started[p]++; };
                    sim.Conversations.LineSpoken += (_, who, __, line, ____, _____) => { Spoke(); said.Add(line); };
                    sim.Secrets.BoothLine += (_, __, ___) => Spoke();
                    sim.Secrets.Whispered += (_, __, ___) => Spoke();
                    episode.Said += (_, __, ___) => Spoke();
                    sim.Clock.TimeTick += _ =>
                    {
                        if (sim.Clock.GameMinutes >= EpisodeData.Minutes("22:00"))
                            return;
                        foreach (var agent in sim.Agents)
                            foreach (var need in NeedTypes.Core)
                            {
                                string key = agent.Id + " " + need;
                                float now = agent.Needs.Get(need);
                                if (!low.TryGetValue(key, out float was) || now < was)
                                    low[key] = now;
                            }
                    };
                    EpisodeStage.Play(moves ? WithMoves(episode, seed, Midday.Moves) : episode, choice);
                    runs.Add(episode);
                    foreach (var l in low)
                    {
                        if (!lows.TryGetValue(l.Key, out var all))
                            lows[l.Key] = all = new List<float>();
                        all.Add(l.Value);
                    }
                    lines += said.Count;
                    repeats += said.Count - said.Distinct().Count();
                    for (int p = 0; p < parts; p++)
                    {
                        float from = EpisodeData.Minutes(PartsOfTheDay[p].from), to = EpisodeData.Minutes(PartsOfTheDay[p].to);
                        var inside = spoken.Where(m => m >= from && m < to).OrderBy(m => m).Prepend(from).Append(to).ToList();
                        longest[p].Add(inside.Zip(inside.Skip(1), (a, b) => b - a).Max());
                    }
                }
                text.AppendLine($"{choice}: longest silence, middle/one in ten/worst: " + string.Join("  ", longest.Select(l => { var s = l.OrderBy(x => x).ToList(); return $"{s[Seeds / 2]:0}/{s[Seeds * 9 / 10]:0}/{s[Seeds - 1]:0}"; }))
                    + "; talks " + string.Join(" ", started.Select(n => $"{n / (float)Seeds:0.0}")));
                talks += started.Sum();
            }
            var once = runs.Take(Seeds).ToList(); // up to the choice the day is the same for all three
            string Share(IEnumerable<Episode> of) => string.Join(" ", new[] { EpisodeEnding.OutAndStoodBy, EpisodeEnding.OutAndAlone, EpisodeEnding.InAndFine, EpisodeEnding.InAndFellOut, EpisodeEnding.NoTape }.Select(e => $"{100f * of.Count(r => r.Ending == e) / of.Count():0}"));
            text.AppendLine($"endings (stood by, alone, fine, fell out, no tape): all {Share(runs)}; " + string.Join("; ", choices.Select(c => $"{c} {Share(runs.Where(r => r.Choice == c))}")));
            text.AppendLine("tapes: " + string.Join(", ", once.GroupBy(r => r.Owner?.Id).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
            foreach (var r in once)
            {
                alreadyOut += FirstWasOut(r) ? 1 : 0;
                byThemselves += r.TimesSent == 0 ? 1 : 0;
            }
            text.AppendLine($"first tape still in at the choice {Seeds - alreadyOut}, every tape out {once.Count(r => r.SentAgain)}, choice about a known one {once.Count(r => r.WasKnown)}; nobody had to be sent {byThemselves}, most times sent {once.Max(r => r.TimesSent)}, latest choice {EpisodeData.Time(once.Max(r => r.ChoiceMinutes))}; knew at the choice " + string.Join(" ", Enumerable.Range(0, 5).Select(n => $"{n}:{once.Count(r => KnewAtChoice(r) == n)}")));
            text.AppendLine($"talks a day {talks / runs.Count:0.0}, lines a day {lines / runs.Count:0}, of which said before that day {repeats / runs.Count:0.0} ({100 * repeats / lines:0}%)");
            var here = lows.ToDictionary(l => l.Key, l => { var s = l.Value.OrderBy(x => x).ToList(); return (middle: s[s.Count / 2], worst: s[0]); });
            without ??= here;
            foreach (var l in here.OrderBy(x => x.Key))
            {
                var was = without[l.Key];
                text.AppendLine($"  lowest {l.Key}: middle {l.Value.middle:0.0} ({l.Value.middle - was.middle:+0.0;-0.0;0}), worst {l.Value.worst:0.0} ({l.Value.worst - was.worst:+0.0;-0.0;0})");
            }
            TestContext.WriteLine(text.ToString());
        }

        static List<(EpisodeEnding ending, string stands, bool named, bool mentioned)> Outcomes(Midday midday, int first = 1, int seeds = Seeds, EpisodeChoice[] choices = null)
        {
            var all = new List<(EpisodeEnding, string, bool, bool)>();
            foreach (var choice in choices ?? new[] { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn })
                for (int seed = first; seed < first + seeds; seed++)
                {
                    var episode = New(seed);
                    var memories = new List<(AgentSim who, Memory memory)>();
                    episode.Sim.Remembered += (who, memory) => { if (episode.Choice != EpisodeChoice.None) memories.Add((who, memory)); };
                    string body = "";
                    episode.CardChanged += () => { if (EpisodeStage.AtChoice(episode)) body = string.Join(" ", episode.Card.Options.Select(o => o.Body)); };
                    EpisodeStage.Play(WithMoves(episode, seed, midday), choice);
                    var owner = episode.Owner;
                    string stands = "";
                    foreach (var other in episode.Sim.Agents.Where(a => a != owner)) // the way the closing cards add it up
                    {
                        float stand = memories.Where(m => m.memory.Over == episode.Tape.Secret && ((m.who == owner && m.memory.Who == other.Id) || (m.who == other && m.memory.Who == owner.Id))).Sum(m => m.memory.Strength)
                            + episode.Records.Where(r => r.Kind == RecordKind.Trust && ((r.Who == owner && r.Other == other) || (r.Who == other && r.Other == owner))).Sum(r => r.Amount) * episode.Data.trustWeight;
                        stands += other.Id + (stand > 0.01f ? " for, " : stand < -0.01f ? " against, " : " neither, ");
                    }
                    all.Add((episode.Ending, stands, episode.Card.Lines.Any(l => l.From.Any(r => r.Kind == RecordKind.Tipped)),
                        body.Contains("After your move today") || body.Contains("heard something about")));
                }
            return all;
        }

        static void Table(int first, bool moves = false)
        {
            var endings = new[] { EpisodeEnding.OutAndStoodBy, EpisodeEnding.OutAndAlone, EpisodeEnding.InAndFine, EpisodeEnding.InAndFellOut, EpisodeEnding.NoTape };
            var choices = new[] { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn };
            var runs = new List<Episode>();
            foreach (var choice in choices)
                for (int seed = first; seed < first + Seeds; seed++)
                    runs.Add(EpisodeStage.Play(moves ? WithMoves(seed) : New(seed), choice));
            string Share(IEnumerable<Episode> of, System.Func<Episode, bool> that) => $"{100f * of.Count(that) / of.Count():0}%";
            string Times(IEnumerable<float> of)
            {
                var sorted = of.OrderBy(m => m).ToList();
                return sorted.Count == 0 ? "none" : $"{EpisodeData.Time(sorted[sorted.Count / 2])} ({EpisodeData.Time(sorted[0])} to {EpisodeData.Time(sorted[sorted.Count - 1])})";
            }

            TestContext.WriteLine($"\nSeeds {first} to {first + Seeds - 1}, {runs.Count} episodes, all of them got to the end{(moves ? ", both moves used before the choice" : "")}");
            TestContext.WriteLine("| Ending | All | Air | Bury | Warn |\n|---|---|---|---|---|");
            foreach (var ending in endings)
                TestContext.WriteLine($"| {ending} | {Share(runs, r => r.Ending == ending)} | " +
                    string.Join(" | ", choices.Select(c => Share(runs.Where(r => r.Choice == c).DefaultIfEmpty(runs[0]), r => r.Ending == ending))) + " |");

            var once = runs.Take(Seeds).ToList(); // the day up to the choice is the same for all three
            TestContext.WriteLine($"first admission of a secret: {Times(once.Where(r => r.Records.Any(x => x.Kind == RecordKind.Admission)).Select(r => r.Records.First(x => x.Kind == RecordKind.Admission).Minutes))}");
            TestContext.WriteLine($"someone had to be sent: {once.Count(r => r.TimesSent > 0)}, the tape came from someone sent: {once.Count(r => r.TapeWasSent)}, most times sent: {once.Max(r => r.TimesSent)}");
            TestContext.WriteLine($"the first tape had got out by the choice: {once.Count(r => FirstWasOut(r))}");
            TestContext.WriteLine($"every tape was out, so one more was sent: {once.Count(r => r.SentAgain)}, and the choice was about a known secret: {once.Count(r => r.WasKnown)}");
            TestContext.WriteLine($"choice at: {Times(once.Where(r => r.Choice != EpisodeChoice.None).Select(r => r.ChoiceMinutes))}");
            TestContext.WriteLine($"knew at the choice: " + string.Join(", ", Enumerable.Range(0, 5).Select(n => $"{n}: {once.Count(r => KnewAtChoice(r) == n)}")));
            TestContext.WriteLine($"length: {runs.Min(r => r.Steps) * Episode.StepMinutes / 60f:0.00} to {runs.Max(r => r.Steps) * Episode.StepMinutes / 60f:0.00} real minutes at 1x, without the cards");
            TestContext.WriteLine("cards: " + string.Join(", ", runs.SelectMany(r => r.Records).GroupBy(r => r.Memory?.Kind.ToString() ?? r.Kind.ToString()).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count() / (float)runs.Count:0.00}")));
            if (moves)
                TestContext.WriteLine("moves: " + string.Join(", ", once.SelectMany(r => r.Records).Where(r => r.Kind == RecordKind.Move).GroupBy(r => $"{r.Deed.Move} {r.Deed.Outcome}").OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
            TestContext.WriteLine("tapes: " + string.Join(", ", once.GroupBy(r => r.Owner?.Id).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
            foreach (var answer in choices)
                TestContext.WriteLine($"{answer}, owners: " + string.Join(", ", runs.Where(r => r.Choice == answer).GroupBy(r => r.Owner.Id).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
            var warned = runs.Where(r => r.Choice == EpisodeChoice.Warn).ToList();
            TestContext.WriteLine("warned: " + string.Join(", ", warned.GroupBy(r => r.WarnAnswer).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
        }

        static bool FirstWasOut(Episode episode)
        {
            var first = episode.Sim.Secrets.Admissions.FirstOrDefault(a => a.Secret != null)?.Secret;
            return first != null && first.Exposed && first.Tellings[Secrets.ExposureCount - 1].Minutes <= episode.ChoiceMinutes && first.Tellings.All(t => t.From != Secret.Tape || episode.WasKnown);
        }

        static int KnewAtChoice(Episode episode) => episode.Records.TakeWhile(r => r.Kind != RecordKind.Choice).Count(r => r.Kind == RecordKind.Telling);
    }
}
