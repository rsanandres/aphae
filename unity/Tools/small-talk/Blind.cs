using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Aphae.Core;

namespace Aphae.SmallTalkTool
{
    /// <summary>
    /// The two files for the blind read, from the lines of a run: pairs of the
    /// same talk, and which side is which. The talks are drawn by a seed
    /// anybody may know. What goes left is drawn by one that is only in the key.
    /// It prints counts and never a line.
    /// </summary>
    static class Blind
    {
        const int PerPlace = 8;
        const int SinglesEach = 6;
        static readonly JsonSerializerOptions Plain = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        static readonly string[] Names = PersonalityProfile.CastIds.Select(CastNames.Of).ToArray();

        static void Shuffle<T>(List<T> list, Random random)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        static JsonArray Side(List<Row> talk, Func<Row, string> text) =>
            new JsonArray(talk.Select(r => (JsonNode)new JsonObject { ["speaker"] = r.Speaker, ["line"] = text(r) }).ToArray());

        public static void Make(Dictionary<string, string> options)
        {
            var rows = options["in"].Split(',').SelectMany(Row.Read).ToList();
            if (rows.Any(r => r.Episode || r.Speed != 1) || rows.Select(r => r.Model).Distinct().Count() != 1)
                throw new InvalidOperationException("The blind read is free play at 1x with one model.");
            int drawSeed = int.Parse(options["draw"]);
            var draw = new Random(drawSeed);
            int sideSeed = RandomNumberGenerator.GetInt32(int.MaxValue);
            var sides = new Random(sideSeed);

            var pairs = new List<(string place, List<Row> talk)>();
            var rest = new List<List<Row>>();
            int same = 0;
            foreach (string place in Day.Places)
            {
                var talks = rows.Where(r => r.Place == place && r.TalkDone && !r.Written).GroupBy(r => (r.Seed, r.Talk))
                    .OrderBy(g => g.Key.Seed).ThenBy(g => g.Key.Talk).Select(g => g.OrderBy(r => r.Turn).ToList()).ToList();
                Shuffle(talks, draw);
                int taken = 0, skipped = 0;
                foreach (var talk in talks)
                {
                    if (taken == PerPlace)
                        rest.Add(talk);
                    else if (talk.All(r => r.Ours == r.Shown))
                        skipped++;
                    else
                    {
                        pairs.Add((place, talk));
                        taken++;
                    }
                }
                if (taken < PerPlace)
                    throw new InvalidOperationException($"{place} has only {taken} talks to read.");
                same += skipped;
                Console.WriteLine($"{place}: {talks.Count} talks, {skipped} skipped because both sides were the same");
            }
            Shuffle(pairs, draw);

            var shownPairs = new JsonArray();
            var keyPairs = new JsonArray();
            for (int i = 0; i < pairs.Count; i++)
            {
                var (place, talk) = pairs[i];
                string id = $"pair-{i + 1:00}";
                bool modelIsA = sides.Next(2) == 0;
                shownPairs.Add(new JsonObject
                {
                    ["id"] = id, ["place"] = place, ["speakers"] = new JsonArray(talk[0].Speaker, talk[0].Listener),
                    ["a"] = Side(talk, r => modelIsA ? r.Shown : r.Ours), ["b"] = Side(talk, r => modelIsA ? r.Ours : r.Shown),
                });
                keyPairs.Add(new JsonObject
                {
                    ["id"] = id, ["model_side"] = modelIsA ? "a" : "b", ["seed"] = talk[0].Seed, ["talk"] = talk[0].Talk,
                    ["model_lines"] = new JsonArray(talk.Where(r => r.Used).Select(r => (JsonNode)(r.Turn + 1)).ToArray()),
                });
            }

            // Both kinds from the same places in a talk: lines a model was asked for. One line a talk, and no line twice.
            Shuffle(rest, draw);
            bool Nameless(string line) => !Names.Any(n => Regex.IsMatch(line, @"\b" + n + @"\b", RegexOptions.IgnoreCase));
            var singles = new List<(bool model, Row row, string line)>();
            foreach (var talk in rest)
            {
                bool model = singles.Count(s => s.model) <= singles.Count(s => !s.model);
                var fit = talk.Where(r => r.Asked && (model ? r.Used && Nameless(r.Shown) : Nameless(r.Ours))).ToList();
                if (fit.Count == 0)
                    continue;
                var row = fit[draw.Next(fit.Count)];
                string line = model ? row.Shown : row.Ours;
                if (singles.Any(s => s.line == line))
                    continue;
                singles.Add((model, row, line));
                if (singles.Count == 2 * SinglesEach)
                    break;
            }
            if (singles.Count < 2 * SinglesEach)
                throw new InvalidOperationException("Not enough lines without a name.");
            Shuffle(singles, sides);
            var shownLines = new JsonArray();
            var keyLines = new JsonArray();
            for (int i = 0; i < singles.Count; i++)
            {
                string id = $"line-{i + 1:00}";
                shownLines.Add(new JsonObject { ["id"] = id, ["line"] = singles[i].line, ["choices"] = new JsonArray(Names.Select(n => (JsonNode)n).ToArray()) });
                keyLines.Add(new JsonObject { ["id"] = id, ["speaker"] = singles[i].row.Speaker, ["from_model"] = singles[i].model });
            }

            Save(options["pairs"], new JsonObject { ["pairs"] = shownPairs, ["who_is_talking"] = shownLines });
            Save(options["key"], new JsonObject
            {
                ["model"] = rows[0].Model, ["draw_seed"] = drawSeed, ["side_seed"] = sideSeed, ["skipped_as_identical"] = same,
                ["pairs"] = keyPairs, ["who_is_talking"] = keyLines,
            });
            Console.WriteLine($"{pairs.Count} pairs and {singles.Count} lines written, {same} talks skipped as identical, draw seed {drawSeed}");
        }

        static void Save(string path, JsonObject json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllText(path, json.ToJsonString(Plain) + "\n");
        }

        /// <summary>Looks for anything in the pairs that tells the sides apart without reading them, using the key only to count.</summary>
        public static bool Verify(Dictionary<string, string> options)
        {
            var file = JsonNode.Parse(File.ReadAllText(options["pairs"])).AsObject();
            var key = JsonNode.Parse(File.ReadAllText(options["key"])).AsObject();
            bool good = true;
            void Expect(bool ok, string what)
            {
                Console.WriteLine((ok ? "ok    " : "WRONG ") + what);
                good &= ok;
            }
            string Keys(JsonNode node) => string.Join(",", node.AsObject().Select(p => p.Key));

            var pairs = file["pairs"].AsArray();
            var lines = file["who_is_talking"].AsArray();
            Expect(Keys(file) == "pairs,who_is_talking", "only the two lists are in the file");
            Expect(pairs.Count == 40 && pairs.GroupBy(p => (string)p["place"]).All(g => g.Count() == PerPlace) && pairs.Select(p => (string)p["place"]).Distinct().Count() == 5, "40 pairs, 8 from each place");
            Expect(pairs.All(p => Keys(p) == "id,place,speakers,a,b"), "every pair has the same fields in the same order");
            Expect(pairs.All(p => p["a"].AsArray().Concat(p["b"].AsArray()).All(l => Keys(l) == "speaker,line")), "every line has the same fields in the same order");
            Expect(lines.Count == 12 && lines.All(l => Keys(l) == "id,line,choices" && l["choices"].AsArray().Select(c => (string)c).SequenceEqual(Names)), "12 single lines with the same five names");
            Expect(pairs.All(p => p["a"].AsArray().Count == p["b"].AsArray().Count && p["a"].AsArray().Zip(p["b"].AsArray()).All(x => (string)x.First["speaker"] == (string)x.Second["speaker"])), "both sides have the same speakers in the same order");
            Expect(pairs.All(p => p["a"].ToJsonString() != p["b"].ToJsonString()), "no pair has two sides that are the same");
            Expect(pairs.All(p => (string)p["a"][0]["line"] == (string)p["b"][0]["line"]), "the first line is ours on both sides");
            string text = file.ToJsonString(Plain);
            Expect(!Regex.IsMatch(text, "qwen|ministral|ollama|model|seed|used|late|\"ms\"", RegexOptions.IgnoreCase) || CountWords(pairs, lines), "no word in the file outside the lines points at a model");

            var typed = new Dictionary<bool, List<string>> { [true] = new List<string>(), [false] = new List<string>() };
            foreach (var entry in key["pairs"].AsArray())
            {
                var pair = pairs.First(p => (string)p["id"] == (string)entry["id"]);
                string side = (string)entry["model_side"], other = side == "a" ? "b" : "a";
                var theirs = entry["model_lines"].AsArray().Select(n => (int)n - 1).ToList();
                typed[true].AddRange(theirs.Select(i => (string)pair[side][i]["line"]));
                typed[false].AddRange(pair[other].AsArray().Select(l => (string)l["line"]));
                for (int i = 0; i < pair["a"].AsArray().Count; i++)
                    if (!theirs.Contains(i) && (string)pair["a"][i]["line"] != (string)pair["b"][i]["line"])
                        Expect(false, $"{pair["id"]} differs where no model line is");
            }
            foreach (var entry in key["who_is_talking"].AsArray())
                typed[(bool)entry["from_model"]].Add((string)lines.First(l => (string)l["id"] == (string)entry["id"])["line"]);
            Expect(key["who_is_talking"].AsArray().Count(l => (bool)l["from_model"]) == SinglesEach, "6 of the 12 are from each side");
            Expect(lines.All(l => !Names.Any(n => Regex.IsMatch((string)l["line"], @"\b" + n + @"\b", RegexOptions.IgnoreCase))), "no name in the 12 lines");

            foreach (bool model in new[] { false, true })
            {
                var all = typed[model];
                string who = model ? "model lines" : "our lines";
                Expect(all.All(l => Regex.IsMatch(l, @"^[A-Za-z0-9 .,!?':*-]+$")), $"{who}: plain letters and marks only, no curly quotes, no long dashes, no double quotes");
                Expect(all.All(l => l == l.Trim() && !l.Contains("  ")), $"{who}: no stray spaces");
                Expect(all.All(l => char.IsUpper(l[0]) || !char.IsLetter(l[0])), $"{who}: a capital at the start");
                Expect(all.All(l => ".!?".IndexOf(l[^1]) >= 0 || l[^1] == '\''), $"{who}: a mark at the end");
                Expect(all.All(l => !Regex.IsMatch(l, @"\s[-]+\s|--|\s[,.!?]|\.{4,}|(?<!\.)\.\.(?!\.)")), $"{who}: no loose dashes, dots or commas");
            }
            return good;
        }

        // The words above may be in what somebody says. Then they must be there and nowhere else.
        static bool CountWords(JsonArray pairs, JsonArray lines)
        {
            foreach (var pair in pairs)
                if (Regex.IsMatch($"{pair["id"]} {pair["place"]} {pair["speakers"].ToJsonString()}", "qwen|ministral|ollama|model|seed|used|late", RegexOptions.IgnoreCase))
                    return false;
            return lines.All(l => Regex.IsMatch((string)l["id"], @"^line-\d\d$"));
        }
    }
}
