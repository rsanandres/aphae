using System.Collections.Generic;

namespace Aphae.Game
{
    /// <summary>
    /// When each line of a confession is on screen. A line stays for as long
    /// as the game says it lasts, and never for less than it takes to read in
    /// real time, so a fast game speed cannot hide it. Lines that arrive too
    /// soon wait their turn. No scene objects, so it can be tested directly.
    /// </summary>
    public sealed class CaptionQueue
    {
        /// <summary>Real seconds to notice a new line before reading it.</summary>
        public const float LeadSeconds = 0.8f;
        /// <summary>Reading speed, a little slower than television subtitles.</summary>
        public const float CharactersPerSecond = 15f;

        sealed class Line
        {
            public string Name, Text;
            public bool Admission;
            public float Reading; // real seconds still needed
            public float Spoken;  // game seconds still to go
        }

        readonly List<Line> _lines = new List<Line>();

        public static float ReadingSeconds(string text) => LeadSeconds + (text ?? "").Length / CharactersPerSecond;

        public bool Busy => _lines.Count > 0;
        public string Name => Busy ? _lines[0].Name : "";
        public string Text => Busy ? _lines[0].Text : "";

        public void Say(string name, string text, bool admission, float gameSeconds)
        {
            // An opener nobody has seen yet makes way. What they came to say never does.
            if (admission)
                for (int i = _lines.Count - 1; i > 0; i--)
                    if (!_lines[i].Admission)
                        _lines.RemoveAt(i);
            _lines.Add(new Line { Name = name, Text = text, Admission = admission, Reading = ReadingSeconds(text), Spoken = gameSeconds });
        }

        /// <summary>They have stopped talking: lines now stay only until they have been read.</summary>
        public void StopTalking()
        {
            foreach (var line in _lines)
                line.Spoken = 0f;
        }

        public void Clear() => _lines.Clear();

        public void Tick(float realDelta, float gameDelta)
        {
            if (!Busy)
                return;
            var line = _lines[0];
            line.Reading -= realDelta;
            foreach (var each in _lines)
                each.Spoken -= gameDelta;
            if (line.Reading <= 0f && (line.Spoken <= 0f || _lines.Count > 1))
                _lines.RemoveAt(0);
        }
    }
}
