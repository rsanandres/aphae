using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>The whole cast of five in the default office, with a stand-in confession booth if wanted.</summary>
    public static class SecretStage
    {
        public static readonly Vector2 BoothSpot = new Vector2(140f, 48f);

        static readonly Vector2[] Spots =
        {
            new Vector2(90f, 120f), new Vector2(160f, 130f), new Vector2(240f, 110f), new Vector2(50f, 100f), new Vector2(200f, 120f),
        };

        public static Simulation Five(int seed, bool booth = true, SecretPool pool = null)
        {
            var office = Office.CreateDefault();
            if (booth)
            {
                var obj = office.Place(OfficeObject.ConfessionBooth, BoothSpot);
                Assert.IsTrue(office.IsValidPlacement(obj, BoothSpot), "the stand-in booth is in the way");
            }
            var sim = new Simulation(seed, office, spawnCast: false, secrets: pool);
            for (int i = 0; i < PersonalityProfile.CastIds.Length; i++)
                sim.AddAgent(PersonalityProfile.Load(PersonalityProfile.CastIds[i]), Spots[i]);
            return sim;
        }
    }
}
