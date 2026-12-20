using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Aphae.Core;

namespace Aphae.SmallTalkTool
{
    /// <summary>See README.md beside this file.</summary>
    static class Program
    {
        static async Task<int> Main(string[] args)
        {
            if (Environment.GetEnvironmentVariable("CI") != null)
            {
                Console.Error.WriteLine("CI is set. This script calls a model, so it does not run there.");
                return 2;
            }
            try
            {
                var options = Options(args);
                switch (args.Length > 0 ? args[0] : "")
                {
                    case "count": Count(options); return 0;
                    case "measure": await Measure(options); return 0;
                    case "report": Report.Print(options["in"].Split(',').SelectMany(Row.Read).ToList()); return 0;
                    case "recheck": Recheck(options); return 0;
                    case "selftest": return SelfTest() ? 0 : 1;
                    case "load": await Load(options); return 0;
                    case "drop": await Dropped(options); return 0;
                    case "unload": using (var ollama = await Ollama.Open(options["model"])) await ollama.Unload(); return 0;
                    case "blind": Blind.Make(options); return 0;
                    case "blind-check": return Blind.Verify(options) ? 0 : 1;
                    default:
                        Console.Error.WriteLine("count, measure, report, recheck, selftest, load, drop, unload, blind or blind-check. See README.md.");
                        return 2;
                }
            }
            catch (Exception e) when (e is InvalidOperationException || e is KeyNotFoundException || e is System.Net.Http.HttpRequestException)
            {
                Console.Error.WriteLine(e.Message);
                return 1;
            }
        }

        static Dictionary<string, string> Options(string[] args)
        {
            var options = new Dictionary<string, string>();
            for (int i = 1; i + 1 < args.Length; i += 2)
                options[args[i].TrimStart('-')] = args[i + 1];
            return options;
        }

        // "5000-5002,5010"
        static IEnumerable<int> Seeds(Dictionary<string, string> options, string name)
        {
            if (!options.TryGetValue(name, out string text) || text == "")
                yield break;
            foreach (string part in text.Split(','))
            {
                string[] ends = part.Split('-');
                for (int seed = int.Parse(ends[0]); seed <= int.Parse(ends[^1]); seed++)
                    yield return seed;
            }
        }

        static IEnumerable<(string place, bool episode, int seed)> Days(Dictionary<string, string> options)
        {
            foreach (int seed in Seeds(options, "free"))
                foreach (string place in Day.Places)
                    yield return (place, false, seed);
            foreach (int seed in Seeds(options, "episodes"))
                yield return ("studio", true, seed);
        }

        static void Count(Dictionary<string, string> options)
        {
            foreach (var group in Days(options).GroupBy(d => d.episode ? "episode" : d.place))
            {
                var rows = group.SelectMany(d => new Day(null, "", d.place, d.episode, d.seed, 1).Play()).ToList();
                var asked = rows.Where(r => r.Asked).ToList();
                Console.WriteLine($"{group.Key}: {group.Count()} days, {rows.Count} lines, {asked.Count} asked, {asked.Count(r => r.Together)} with two talks at once, {asked.Count(r => r.Fits)} that fit, {rows.Where(r => r.Turn == 0 && r.TalkDone && !r.Written).Count()} whole talks");
            }
        }

        static async Task Measure(Dictionary<string, string> options)
        {
            string model = options["model"];
            int speed = int.Parse(options["speed"]);
            using var ollama = await Ollama.Open(model);
            bool wait = options.ContainsKey("wait");
            await ollama.Unload(); // every run starts cold, so that memory is counted from the same point
            double swap = wait ? 0 : Memory.Swap();
            await ollama.Ask("Answer in one word.", "Are you there?", 1, CancellationToken.None); // so that loading does not make a line late
            using var memory = wait ? null : new Memory(ollama, Path.ChangeExtension(options["out"], ".memory.csv"));
            var rows = new List<Row>();
            foreach (var (place, episode, seed) in Days(options))
            {
                var clock = Stopwatch.StartNew();
                var day = new Day(ollama, model, place, episode, seed, speed, wait, () => { if (memory != null) memory.Asked++; }).Play();
                rows.AddRange(day);
                Row.Write(options["out"], rows);
                Console.WriteLine($"{(episode ? "episode" : place)} {seed}: {day.Count(r => r.Asked)} asked, {day.Count(r => r.OnTime)} on time, {day.Count(r => r.Used)} used, {clock.Elapsed.TotalSeconds:0} s");
            }
            if (memory != null)
                await memory.Finish(swap);
            await ollama.Unload();
            if (!options.ContainsKey("quiet"))
                Report.Print(rows);
        }

        /// <summary>
        /// Judges the answers of a saved run again, with the checks as they are now,
        /// on the same days. Prints counts only, and writes the new rows to out.
        /// </summary>
        static void Recheck(Dictionary<string, string> options)
        {
            var old = Row.Read(options["in"]);
            var rows = new List<Row>();
            foreach (var day in old.GroupBy(r => (r.Place, r.Episode, r.Seed)))
            {
                var replay = day.Where(r => r.Asked).ToDictionary(r => (r.Talk, r.Turn));
                var first = day.First();
                rows.AddRange(new Day(null, first.Model, first.Episode ? "studio" : first.Place, first.Episode, first.Seed, first.Speed, replay: replay).Play());
            }
            if (rows.Count != old.Count)
                throw new InvalidOperationException($"the days came out with {rows.Count} lines, not {old.Count}");
            int lost = 0, gained = 0;
            var why = new Dictionary<SmallTalkFault, int>();
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Ours != old[i].Ours || rows[i].Talk != old[i].Talk || rows[i].Turn != old[i].Turn)
                    throw new InvalidOperationException($"line {i} is not the same line as in the saved run");
                if (old[i].Used && !rows[i].Used)
                {
                    lost++;
                    foreach (SmallTalkFault fault in Enum.GetValues(typeof(SmallTalkFault)))
                        if (fault != SmallTalkFault.None && (rows[i].Faults & (int)fault) != 0 && (old[i].Faults & (int)fault) == 0)
                            why[fault] = why.GetValueOrDefault(fault) + 1;
                }
                if (!old[i].Used && rows[i].Used)
                    gained++;
            }
            Console.WriteLine($"{options["in"]}: {old.Count(r => r.Used)} used before, {rows.Count(r => r.Used)} now; {lost} shown lines would now be turned down"
                + (why.Count > 0 ? " (" + string.Join(", ", why.Select(w => $"{w.Key} {w.Value}")) + ")" : "") + $", {gained} would now be shown");
            if (options.TryGetValue("out", out string path))
                Row.Write(path, rows);
        }

        /// <summary>Checks without a model that an answer with an error is never used, whatever text came with it.</summary>
        static bool SelfTest()
        {
            bool ok = true;
            void Expect(bool what, string name)
            {
                Console.WriteLine((what ? "ok    " : "FAIL  ") + name);
                ok &= what;
            }
            const string good = "{\"message\":{\"content\":\"That chair squeaks.\"},\"done_reason\":\"stop\"}";
            var failed = Ollama.Read(500, good);
            Expect(failed.Error != "" && failed.Text != "" && failed.Complete, "a 500 with good text and done_reason stop is an error");
            Expect(Ollama.Read(200, good).Error == "", "a 200 with the same text is not");
            Expect(Ollama.Read(200, "{\"error\":\"model not found\"}").Error != "", "an error field is an error");

            var asked = new Day(null, "", "studio", false, 1, 1).Play().Where(r => r.Asked).ToList();
            Row As(Row r, bool error) => new Row
            {
                Talk = r.Talk, Turn = r.Turn, Asked = true, Raw = "That chair squeaks.", Complete = true,
                OnTime = !error, Error = error ? "HTTP 500" : "", Ms = 500, WindowMs = 3500,
            };
            var withErrors = new Day(null, "", "studio", false, 1, 1, replay: asked.ToDictionary(r => (r.Talk, r.Turn), r => As(r, true))).Play();
            var withoutErrors = new Day(null, "", "studio", false, 1, 1, replay: asked.ToDictionary(r => (r.Talk, r.Turn), r => As(r, false))).Play();
            Expect(asked.Count > 0, "lines are asked for on studio seed 1");
            Expect(withErrors.All(r => !r.Used && !r.OnTime), "with an error no line is on time or used");
            Expect(withErrors.Where(r => r.Asked).All(r => r.Shown == r.Ours), "with an error ours is shown, so the next prompt has ours");
            Expect(withoutErrors.Any(r => r.Used), "the same answers without the error are used");
            return ok;
        }

        static async Task Load(Dictionary<string, string> options)
        {
            using var ollama = await Ollama.Open(options["model"]);
            for (int i = 0; i < 3; i++)
            {
                await ollama.Unload();
                var first = await ollama.Ask("Answer in one word.", "Are you there?", 1, CancellationToken.None);
                Console.WriteLine($"cold start {i + 1}: {first.LoadMs / 1000:0.0} s to load, {first.Ms / 1000:0.0} s until the first answer {first.Error}");
            }
            foreach (var running in (await ollama.Get("/api/ps"))["models"].AsArray())
                Console.WriteLine($"{running["name"]}: {(double)running["size"] / 1e9:0.0} GB, {(double)running["size_vram"] / 1e9:0.0} GB of it for the graphics chip, context {running["context_length"]}");
        }

        // Ask for something very long, drop it, and see how soon a short question gets its answer.
        static async Task Dropped(Dictionary<string, string> options)
        {
            using var ollama = await Ollama.Open(options["model"]);
            const string system = "You tell long stories and never stop early.", user = "Tell a story of two thousand words about a harbour.";
            const int tokens = 1200;
            Task<Answer> Short() => ollama.Ask("Answer in one word.", "Are you there?", 1, CancellationToken.None);
            await Short();
            for (int i = 0; i < 3; i++)
            {
                var alone = await Short();
                var whole = ollama.Ask(system, user, i, CancellationToken.None, tokens, stopAtLine: false);
                await Task.Delay(1000);
                var behind = await Short();
                var all = await whole;
                var drop = new CancellationTokenSource();
                var dropped = ollama.Ask(system, user, 100 + i, drop.Token, tokens, stopAtLine: false);
                await Task.Delay(1000);
                drop.Cancel();
                var after = await Short();
                await dropped;
                Console.WriteLine($"short question alone {alone.Ms / 1000:0.00} s; one second into a long answer of {all.Ms / 1000:0.0} s ({all.Tokens} tokens) {behind.Ms / 1000:0.00} s; right after dropping a long one {after.Ms / 1000:0.00} s");
            }
        }
    }
}
