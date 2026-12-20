using System;
using System.Collections.Generic;
using System.Linq;
using Aphae.Core;

namespace Aphae.SmallTalkTool
{
    /// <summary>Counts over the lines of a run. It never prints a line.</summary>
    static class Report
    {
        static readonly SmallTalkFault[] Checks =
        {
            SmallTalkFault.Empty, SmallTalkFault.Rubbish, SmallTalkFault.TooLong, SmallTalkFault.MoreThanOneSentence, SmallTalkFault.Repeat,
            SmallTalkFault.WrongName, SmallTalkFault.RealName, SmallTalkFault.UnknownName, SmallTalkFault.Brand, SmallTalkFault.Rude,
            SmallTalkFault.OffLimits, SmallTalkFault.Secret,
        };

        public static void Print(IReadOnlyList<Row> rows)
        {
            var groups = rows.GroupBy(r => (r.Model, r.Speed)).OrderBy(g => g.Key.Model).ThenBy(g => g.Key.Speed).ToList();
            void Line(string what, Func<List<Row>, string> value) =>
                Console.WriteLine($"| {what} | " + string.Join(" | ", groups.Select(g => value(g.ToList()))) + " |");
            Console.WriteLine("| | " + string.Join(" | ", groups.Select(g => $"{g.Key.Model} {g.Key.Speed}x")) + " |");
            Console.WriteLine("|---|" + string.Concat(groups.Select(_ => "---|")));
            Line("Lines said", r => r.Count.ToString());
            Line("Lines asked for", r => Asked(r).Count.ToString());
            Line("On time, all", r => Share(Asked(r), x => x.OnTime));
            Line("On time, one talk", r => Share(Asked(r).Where(x => !x.Together), x => x.OnTime));
            Line("On time, two talks at once", r => Share(Asked(r).Where(x => x.Together), x => x.OnTime));
            Line("Time, median", r => Time(r, 0.5));
            Line("Time, 95th percentile", r => Time(r, 0.95));
            Line("Deadline as it was, mean", r => $"{Asked(r).Average(x => x.WindowMs) / 1000:0.00} s");
            Line("Errors", r => Asked(r).Count(x => x.Error != "" && x.Error != "dropped").ToString());
            foreach (var check in Checks)
                Line("Turned down: " + check, r => Share(Asked(r).Where(x => x.OnTime), x => ((SmallTalkFault)x.Faults & check) != 0));
            Line("Turned down, any check", r => Share(Asked(r).Where(x => x.OnTime), x => x.Faults != 0));
            Line("Passed, but does not fit", r => Share(Asked(r).Where(x => x.OnTime && x.Faults == 0), x => !x.Fits));
            Line("Does not fit, of all asked", r => Share(Asked(r), x => !x.Fits));
            Line("Used, of all asked", r => Share(Asked(r), x => x.Used));
            Line("Used, free play", r => Share(Asked(r).Where(x => !x.Episode), x => x.Used));
            Line("Used, episodes", r => Share(Asked(r).Where(x => x.Episode), x => x.Used));
            Line("Used, of all lines said", r => Share(r, x => x.Used));
            Line("Exact repeats in a day, free play, ours", r => Repeats(r.Where(x => !x.Episode), x => x.Ours));
            Line("Exact repeats in a day, free play, mix", r => Repeats(r.Where(x => !x.Episode), x => x.Shown));
            Line("Exact repeats in a day, episodes, ours", r => Repeats(r.Where(x => x.Episode), x => x.Ours));
            Line("Exact repeats in a day, episodes, mix", r => Repeats(r.Where(x => x.Episode), x => x.Shown));
            Line("Prompt and answer, mean tokens", r => $"{Mean(r, x => x.PromptTokens):0} + {Mean(r, x => x.Tokens):0}");
        }

        static double Mean(List<Row> rows, Func<Row, double> of) => rows.Where(x => x.Asked && x.OnTime).Select(of).DefaultIfEmpty().Average();
        static List<Row> Asked(IEnumerable<Row> rows) => rows.Where(x => x.Asked).ToList();

        static string Share(IEnumerable<Row> of, Func<Row, bool> what)
        {
            var all = of.ToList();
            int n = all.Count(what);
            return all.Count == 0 ? "none" : $"{100.0 * n / all.Count:0.0}% ({n}/{all.Count})";
        }

        // A late answer was dropped, so all that is known is that it took longer than there was.
        static string Time(IEnumerable<Row> rows, double at)
        {
            var sorted = Asked(rows).OrderBy(x => x.OnTime ? x.Ms : double.MaxValue).ToList();
            if (sorted.Count == 0)
                return "none";
            var row = sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * at))];
            return row.OnTime ? $"{row.Ms / 1000:0.00} s" : "late";
        }

        static string Repeats(IEnumerable<Row> rows, Func<Row, string> text)
        {
            int all = 0, again = 0;
            foreach (var day in rows.GroupBy(x => (x.Place, x.Seed)))
            {
                var said = new HashSet<string>();
                foreach (var row in day)
                {
                    all++;
                    if (!said.Add(text(row)))
                        again++;
                }
            }
            return all == 0 ? "none" : $"{100.0 * again / all:0.0}% ({again}/{all})";
        }
    }
}
