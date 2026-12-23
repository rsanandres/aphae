using System.Threading.Tasks;

namespace Aphae.Core
{
    // Only direct interactions call Start. Observing an ambient caption
    // can cancel an old voice, never start a new one.
    public sealed class CornerSpeech
    {
        bool _enabled, _stop;
        string _line;
        Task<short[]> _pending;

        public void Enable(bool enabled)
        {
            _enabled = enabled;
            if (!enabled) Stop();
        }

        public void Stop()
        {
            if (_line != null) _stop = true;
            _pending = null;
            _line = null;
        }

        public void Start(byte voice, string line)
        {
            Stop();
            if (!_enabled || string.IsNullOrWhiteSpace(line)) return;
            _line = line;
            _pending = Task.Run(() => CornerVoice.Render(voice,line));
        }

        // Frame extension: 0 unchanged, 1 fade out, 2 replace with PCM.
        public byte Present(string caption, out short[] samples)
        {
            samples = null;
            if (_line != null && caption != _line) Stop();
            bool stop = _stop;
            _stop = false;
            if (_pending != null && _pending.IsCompleted)
            {
                if (_pending.Status == TaskStatus.RanToCompletion) samples = _pending.Result;
                _pending = null;
                if (samples != null && samples.Length > 0) return 2;
            }
            return stop ? (byte)1 : (byte)0;
        }
    }
}
