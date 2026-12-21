using System;

namespace Aphae.Core
{
    /// <summary>
    /// Game clock: 1 real second = 1 game minute at 1x speed. Port of
    /// autoloads/time_manager.gd. One difference: a frame long enough to
    /// cross several game minutes raises one tick per minute here, where
    /// Godot raises a single tick for the whole frame.
    /// </summary>
    public sealed class GameClock
    {
        public static readonly float[] SpeedMultipliers = { 0f, 1f, 2f, 3f };
        public static readonly string[] SpeedLabels = { "Paused", "1x", "2x", "3x" };

        public const float StartMinutes = 480f; // 08:00 on day 1

        public float GameMinutes { get; private set; } = StartMinutes;
        public int SpeedIndex { get; private set; } = 1;

        float _accumulator;
        int _lastDay = 1;

        /// <summary>Raised once per game minute with the new total.</summary>
        public event Action<float> TimeTick;
        public event Action<int> DayChanged;
        public event Action<int> SpeedChanged;
        public event Action Paused;
        public event Action Resumed;

        /// <summary>Whether this can be a time at all. A save that says otherwise is damaged.</summary>
        internal bool IsSound => GameMinutes >= 0f && GameMinutes < int.MaxValue / 2 && SpeedIndex >= 0 && SpeedIndex < SpeedMultipliers.Length && _accumulator >= 0f && _accumulator < 1f;
        public bool IsPaused => SpeedIndex == 0;
        public float CurrentSpeed => SpeedMultipliers[SpeedIndex];
        public string SpeedLabel => SpeedLabels[SpeedIndex];
        public int Hours => (int)(GameMinutes / 60f) % 24;
        public int Minutes => (int)GameMinutes % 60;
        public string TimeString => $"{Hours:00}:{Minutes:00}";
        public int Day => (int)(GameMinutes / 1440f) + 1;

        /// <summary>Advance by real seconds. Returns the game minutes that passed.</summary>
        public int Advance(float realDelta)
        {
            if (IsPaused || realDelta <= 0f)
                return 0;
            return AdvanceGame(realDelta * CurrentSpeed);
        }

        /// <summary>Advance by game minutes, whatever the speed says. For a caller that has already counted the speed in.</summary>
        internal int AdvanceGame(float gameDelta)
        {
            _accumulator += gameDelta;
            int ticks = (int)_accumulator;
            _accumulator -= ticks;
            for (int i = 0; i < ticks; i++)
            {
                GameMinutes += 1f;
                TimeTick?.Invoke(GameMinutes);
                int day = Day;
                if (day != _lastDay)
                {
                    _lastDay = day;
                    DayChanged?.Invoke(day);
                }
            }
            return ticks;
        }

        internal void StartDay(int day)
        {
            _lastDay = day;
            GameMinutes = (day - 1) * 1440f + StartMinutes;
        }

        /// <summary>
        /// Jump to a time of day on the current day (for comparison shots and
        /// tests). No ticks are raised for the minutes skipped.
        /// </summary>
        public void SetTimeOfDay(int hour, int minute = 0)
        {
            float dayStart = (Day - 1) * 1440f;
            GameMinutes = dayStart + Math.Clamp(hour, 0, 23) * 60f + Math.Clamp(minute, 0, 59);
            _accumulator = 0f;
        }

        public void SetSpeed(int index)
        {
            int old = SpeedIndex;
            SpeedIndex = Math.Clamp(index, 0, SpeedMultipliers.Length - 1);
            if (SpeedIndex == old)
                return;
            SpeedChanged?.Invoke(SpeedIndex);
            if (SpeedIndex == 0)
                Paused?.Invoke();
            else if (old == 0)
                Resumed?.Invoke();
        }

        public void TogglePause() => SetSpeed(IsPaused ? 1 : 0);
        public void IncreaseSpeed() => SetSpeed(SpeedIndex + 1);
        public void DecreaseSpeed() => SetSpeed(SpeedIndex - 1);
    }
}
