using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Aphae.SmallTalkTool
{
    /// <summary>One line of a talk, as the sim said it and as a player would have seen it.</summary>
    sealed class Row
    {
        public string Model { get; set; } = "";
        public int Speed { get; set; }
        public string Place { get; set; } = "";
        public bool Episode { get; set; }
        public int Seed { get; set; }
        public int Talk { get; set; }
        public int Turn { get; set; }
        public float Minute { get; set; }
        public string Speaker { get; set; } = "";
        public string Listener { get; set; } = "";
        public string Kind { get; set; } = "";
        public bool Written { get; set; }
        public string Ours { get; set; } = "";
        public string Shown { get; set; } = "";
        /// <summary>The talk ran to its last line.</summary>
        public bool TalkDone { get; set; }

        public bool Asked { get; set; }
        public string Tone { get; set; } = "";
        public string Raw { get; set; } = "";
        public string Line { get; set; } = "";
        public int Faults { get; set; }
        public bool OnTime { get; set; }
        public bool Fits { get; set; }
        public bool Used { get; set; }
        /// <summary>Another talk was going on at some moment while this was asked for.</summary>
        public bool Together { get; set; }
        public double Ms { get; set; }
        public double WindowMs { get; set; }
        public int PromptTokens { get; set; }
        public int Tokens { get; set; }
        public string Error { get; set; } = "";
        /// <summary>The answer ended where the model meant it to. Null in runs from before this was written down.</summary>
        public bool? Complete { get; set; }

        public static void Write(string path, IEnumerable<Row> rows)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(path));
            Directory.CreateDirectory(folder);
            using var file = new StreamWriter(path);
            foreach (var row in rows)
                file.WriteLine(JsonSerializer.Serialize(row));
        }

        public static List<Row> Read(string path)
        {
            var rows = new List<Row>();
            foreach (string line in File.ReadLines(path))
                if (line.Length > 0)
                    rows.Add(JsonSerializer.Deserialize<Row>(line));
            return rows;
        }
    }
}
