using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// The whole-office tint over a day: dark blue at night, warm at the
    /// edges of the day, neutral at noon. Port of _get_day_night_tint in
    /// scenes/world/office.gd.
    /// </summary>
    public static class DayNight
    {
        static readonly Color Night = new Color(0.58f, 0.62f, 0.82f);
        static readonly Color Dawn = new Color(1.02f, 0.98f, 0.92f);
        static readonly Color Day = new Color(1f, 1f, 1f);
        static readonly Color Dusk = new Color(0.95f, 0.82f, 0.68f);

        public static Color Tint(float hour)
        {
            if (hour < 5f || hour >= 22f)
                return Night;
            if (hour < 7f)
                return Color.LerpUnclamped(Night, Dawn, (hour - 5f) / 2f);
            if (hour < 17f)
                return Day;
            if (hour < 20f)
                return Color.LerpUnclamped(Day, Dusk, (hour - 17f) / 3f);
            return Color.LerpUnclamped(Dusk, Night, (hour - 20f) / 2f);
        }

        public static float HourOf(float gameMinutes) => Mathf.Repeat(gameMinutes / 60f, 24f);
    }
}
