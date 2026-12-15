using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>Why an agent did something, in their own words.</summary>
    public sealed class Reason
    {
        public string Text { get; }
        /// <summary>When it was decided, in game minutes.</summary>
        public float Minutes { get; }
        /// <summary>The memory without which the choice would have been different, or null when there is no such single one.</summary>
        public Memory Memory { get; }

        public Reason(string text, float minutes, Memory memory = null)
        {
            Text = text;
            Minutes = minutes;
            Memory = memory;
        }
    }

    /// <summary>The last few reasons an agent had, oldest first.</summary>
    public sealed class ReasonLog
    {
        public const int Cap = 8;

        readonly List<Reason> _recent = new List<Reason>();

        public IReadOnlyList<Reason> Recent => _recent;
        public Reason Latest => _recent.Count > 0 ? _recent[_recent.Count - 1] : null;

        /// <summary>Add a reason. The same one again moves up in time instead of filling the list.</summary>
        public void Add(Reason reason)
        {
            var last = Latest;
            if (last != null && last.Text == reason.Text && last.Memory == reason.Memory)
                _recent.RemoveAt(_recent.Count - 1);
            _recent.Add(reason);
            if (_recent.Count > Cap)
                _recent.RemoveAt(0);
        }
    }
}
