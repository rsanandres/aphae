using System;

namespace Aphae.Core
{
    /// <summary>
    /// An agent's needs, each 0-100, draining a little every game minute.
    /// Port of scenes/agents/agent_needs.gd.
    /// </summary>
    public sealed class Needs
    {
        readonly float[] _values = new float[NeedTypes.All.Length];
        readonly float[] _decay = new float[NeedTypes.All.Length];

        public event Action<NeedType, float> Changed;
        /// <summary>Raised when a need drops to the critical threshold or below.</summary>
        public event Action<NeedType> Critical;

        public Needs()
        {
            foreach (var need in NeedTypes.All)
            {
                _values[(int)need] = Config.NeedMax;
                _decay[(int)need] = Config.NeedDecayBase(need);
            }
        }

        public float Get(NeedType need) => _values[(int)need];
        public float DecayRate(NeedType need) => _decay[(int)need];
        public void SetDecayRate(NeedType need, float perMinute) => _decay[(int)need] = perMinute;

        public void Set(NeedType need, float value)
        {
            float old = _values[(int)need];
            float clamped = Math.Clamp(value, 0f, Config.NeedMax);
            if (clamped == old)
                return;
            _values[(int)need] = clamped;
            Changed?.Invoke(need, clamped);
            if (clamped <= Config.NeedCriticalThreshold && old > Config.NeedCriticalThreshold)
                Critical?.Invoke(need);
        }

        public void Restore(NeedType need, float amount) => Set(need, Get(need) + amount);

        /// <summary>The lowest of the four core needs (Health is not a decision driver).</summary>
        public NeedType MostUrgent()
        {
            NeedType lowest = NeedType.Energy;
            float lowestValue = Config.NeedMax + 1f;
            foreach (var need in NeedTypes.Core)
            {
                if (Get(need) < lowestValue)
                {
                    lowestValue = Get(need);
                    lowest = need;
                }
            }
            return lowest;
        }

        /// <summary>One game minute passes.</summary>
        public void Tick()
        {
            foreach (var need in NeedTypes.All)
            {
                float rate = _decay[(int)need];
                if (need == NeedType.Health)
                {
                    // Health drains faster for each core need that is critically low.
                    int critical = 0;
                    foreach (var core in NeedTypes.Core)
                        if (Get(core) < Config.NeedCriticalThreshold)
                            critical++;
                    if (critical > 0)
                        rate *= 1f + critical * 0.5f;
                }
                Set(need, Get(need) - rate);
            }
        }
    }
}
