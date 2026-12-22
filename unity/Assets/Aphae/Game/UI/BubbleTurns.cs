using System.Collections.Generic;
using Aphae.Core;

namespace Aphae.Game
{
    /// <summary>A line over somebody's head, up or waiting for its turn.</summary>
    public sealed class BubbleLine
    {
        public object Speaker;
        public string Text, Tone = "";
        /// <summary>How long it is up, in game-scaled seconds.</summary>
        public float Seconds;
        /// <summary>Not small talk: it is up for all of its time, whatever else they say.</summary>
        public bool Matters, Reply;
        /// <summary>The talk or the visit to the booth it belongs to, or null. The lines of one come up in order, one after the other.</summary>
        public object Part;

        internal float Left, Waited;
        /// <summary>It came up later than it was said.</summary>
        internal bool IsLate => Waited > BubbleTurns.SmallTalkWaits;
    }

    /// <summary>
    /// Which lines are up, at most one a person and <see cref="Most"/> in all.
    /// A line that matters has all of its time. Another one by the same person
    /// waits for it, and small talk by them is left out, because by the time it
    /// could come up the others have gone on talking. Only the bubbles wait:
    /// the simulation has said it, and knows nothing of this.
    /// </summary>
    public sealed class BubbleTurns
    {
        public const int Most = 4;
        /// <summary>So many lines that matter wait for one person. One more takes the place of the one that has waited longest.</summary>
        public const int MostWaiting = 2;
        /// <summary>Small talk that can come up within the pause before the next line of a talk still does.</summary>
        public const float SmallTalkWaits = Config.ConversationLineGap;

        readonly List<BubbleLine> _up = new List<BubbleLine>(), _waiting = new List<BubbleLine>();

        // Give the person answering the producer the floor. Pause important
        // lines behind them, including a previous line by the same person.
        readonly List<BubbleLine> _reply = new List<BubbleLine>(1);
        List<BubbleLine> Visible => _reply.Count > 0 ? _reply : _up;

        /// <summary>The oldest first.</summary>
        public IReadOnlyList<BubbleLine> Up => Visible;
        public IReadOnlyList<BubbleLine> Waiting => _waiting;

        public void Say(BubbleLine line)
        {
            if (line.Reply)
            {
                _up.RemoveAll(old => !old.Matters);
                _waiting.RemoveAll(old => !old.Matters);
                line.Left = line.Seconds;
                _reply.Clear();
                _reply.Add(line);
                return;
            }
            if (_reply.Count != 0 && !line.Matters)
                return;
            _waiting.RemoveAll(other => other.Speaker == line.Speaker && !other.Matters);
            if (line.Matters)
            {
                _waiting.Add(line);
                var theirs = _waiting.FindAll(other => other.Speaker == line.Speaker);
                if (theirs.Count > MostWaiting)
                    _waiting.Remove(theirs[0]);
                StartWhatMay();
                return;
            }
            var before = UpFor(line.Speaker);
            bool taken = before != null && before.Matters, more = _waiting.Exists(other => other.Speaker == line.Speaker);
            if (!taken && !more)
                Start(line);
            else if (!more && before.Left <= SmallTalkWaits)
                _waiting.Add(line);
        }

        /// <summary>So much of the time they have goes by.</summary>
        public void Tick(float seconds)
        {
            if (_reply.Count > 0)
            {
                _reply[0].Left -= seconds;
                if (_reply[0].Left > 0f) return;
                _reply.Clear();
            }
            foreach (var line in _up)
                line.Left -= seconds;
            _up.RemoveAll(line => line.Left <= 0f);
            foreach (var line in _waiting)
                line.Waited += seconds;
            StartWhatMay();
            _waiting.RemoveAll(line => !line.Matters && line.IsLate);
        }

        /// <summary>
        /// A visit to the booth is over. What was cut off stays unsaid. What was said to
        /// the end goes too, unless its bubble is behind: then that still has its time.
        /// </summary>
        public void End(object part, bool saidToTheEnd)
        {
            _up.RemoveAll(line => line.Part == part && !(saidToTheEnd && line.IsLate));
            if (!saidToTheEnd)
                _waiting.RemoveAll(line => line.Part == part);
            StartWhatMay();
        }

        public void Drop(object speaker)
        {
            _reply.RemoveAll(line => line.Speaker == speaker);
            _up.RemoveAll(line => line.Speaker == speaker);
            _waiting.RemoveAll(line => line.Speaker == speaker);
            StartWhatMay();
        }

        public void Clear()
        {
            _reply.Clear();
            _up.Clear();
            _waiting.Clear();
        }

        public BubbleLine UpFor(object speaker) => Visible.Find(line => line.Speaker == speaker);

        void StartWhatMay()
        {
            if (_reply.Count > 0) return;
            for (int i = 0; i < _waiting.Count; i++)
            {
                var line = _waiting[i];
                if (!MayStart(line))
                    continue;
                _waiting.RemoveAt(i--);
                Start(line);
            }
        }

        bool MayStart(BubbleLine line)
        {
            var before = UpFor(line.Speaker);
            if (before != null && (before.Matters || !line.Matters))
                return false;
            if (line.Part != null && _up.Exists(other => other.Part == line.Part))
                return false;
            foreach (var other in _waiting)
            {
                if (other == line)
                    break;
                if (other.Speaker == line.Speaker || (line.Part != null && other.Part == line.Part))
                    return false; // that one is first
            }
            return before != null || _up.Count < Most || (line.Matters && _up.Exists(other => !other.Matters));
        }

        void Start(BubbleLine line)
        {
            _up.RemoveAll(other => other.Speaker == line.Speaker);
            if (_up.Count >= Most)
            {
                int oldest = _up.FindIndex(other => !other.Matters);
                if (oldest < 0)
                    return; // small talk, and everything that is up matters
                _up.RemoveAt(oldest);
            }
            line.Left = line.Seconds;
            _up.Add(line);
        }
    }
}
