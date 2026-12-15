using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>
    /// Not a check but a measurement, run by name: how long five characters
    /// with a booth take to confide, admit and be found out. The results
    /// are kept in unity/SECRET_PACING.md.
    /// </summary>
    public class SecretPacing
    {
        const float Frame = 1f / 60f;
        const int Seeds = 30, Days = 20;

        [Test, Explicit("a measurement; run it by name")]
        public void Measure()
        {
            foreach (int first in new[] { 1, 101, 201 })
                Row("starting trust, rate 1", first, 1f, startingTrust: true);
            foreach (int first in new[] { 1, 101, 201 })
                Row("no starting trust, rate 1", first, 1f, startingTrust: false);
            foreach (float rate in new[] { 0.75f, 0.5f, 0.25f })
                Row($"starting trust, rate {rate}", 1, rate, startingTrust: true);
            foreach (string set in new[] { "studio", "velvet" })
                foreach (int first in new[] { 1, 101, 201 })
                    Row(set, first, 1f, startingTrust: true, set: set);
        }

        static void Row(string setup, int firstSeed, float rate, bool startingTrust, string set = null)
        {
            string json = Resources.Load<TextAsset>("Data/secrets").text;
            var pool = SecretPool.FromJson(json.Replace("\"telling_rate\": 1.0", "\"telling_rate\": " + rate.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Assert.AreEqual(rate, pool.TellingRate);
            List<float> confides = new List<float>(), admissions = new List<float>(), exposures = new List<float>();
            int exposed = 0;
            for (int seed = firstSeed; seed < firstSeed + Seeds; seed++)
            {
                var sim = set != null ? PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(set), seed) : SecretStage.Five(seed, pool: pool);
                if (!startingTrust)
                    foreach (var a in sim.Agents)
                        foreach (var b in sim.Agents)
                            if (a != b)
                                a.Relationships.With(b.Name).Trust = 0f;
                float? confide = null, admission = null, exposure = null;
                float Since() => (sim.Clock.GameMinutes - GameClock.StartMinutes) / 1440f;
                sim.Secrets.Whispered += (_, __, ___) => confide ??= Since();
                sim.Secrets.Admitted += _ => admission ??= Since();
                sim.Secrets.Exposed += _ => { exposure ??= Since(); exposed++; };
                for (int i = 0; i < 60 * 1440 * Days; i++)
                    sim.Tick(Frame);
                if (confide.HasValue) confides.Add(confide.Value);
                if (admission.HasValue) admissions.Add(admission.Value);
                if (exposure.HasValue) exposures.Add(exposure.Value);
            }
            TestContext.WriteLine($"| {setup} | {firstSeed} to {firstSeed + Seeds - 1} | {Summary(confides)} | {Summary(admissions)} | {Summary(exposures)} | {exposed / (float)(Seeds * Days):0.00} |");
        }

        // Median (range), runs with none, runs on game day 2 or 3. Day 2 begins 16 hours after the 08:00 start.
        static string Summary(List<float> found)
        {
            if (found.Count == 0)
                return $"none | {Seeds} | 0";
            found.Sort();
            float median = (found[(found.Count - 1) / 2] + found[found.Count / 2]) * 0.5f;
            int onTarget = found.Count(day => day >= 16f / 24f && day < 64f / 24f);
            return $"{median:0.00} ({found[0]:0.00} to {found[found.Count - 1]:0.00}) | {Seeds - found.Count} | {onTarget}";
        }
    }
}
