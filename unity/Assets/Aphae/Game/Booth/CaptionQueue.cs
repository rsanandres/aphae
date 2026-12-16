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
            public object Owner;
            public string Name, Text;
            public bool Admission;
            public float Reading; // real seconds still needed
            public float Spoken;  // game seconds still to go
        }

        readonly List<Line> _lines = new List<Line>();

        public static float ReadingSeconds(string text) => LeadSeconds + (text ?? "").Length / CharactersPerSecond;

        public bool Busy => _lines.Count > 0;
        /// <summary>Whose line is showing: whatever was passed to Say, or null.</summary>
        public object Owner => Busy ? _lines[0].Owner : null;
        public string Name => Busy ? _lines[0].Name : "";
        public string Text => Busy ? _lines[0].Text : "";

        public bool Has(object owner) => _lines.Exists(line => line.Owner == owner);

        public void Say(object owner, string name, string text, bool admission, float gameSeconds)
        {
            // An opener nobody has seen yet makes way. What they came to say never does.
            if (admission)
                for (int i = _lines.Count - 1; i > 0; i--)
                    if (!_lines[i].Admission)
                        _lines.RemoveAt(i);
            _lines.Add(new Line { Owner = owner, Name = name, Text = text, Admission = admission, Reading = ReadingSeconds(text), Spoken = gameSeconds });
        }

        /// <summary>They have stopped talking: their lines now stay only until they have been read.</summary>
        public void StopTalking(object owner)
        {
            foreach (var line in _lines)
                if (line.Owner == owner)
                    line.Spoken = 0f;
        }

        /// <summary>Take everything of theirs away, read or not.</summary>
        public void Drop(object owner) => _lines.RemoveAll(line => line.Owner == owner);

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
