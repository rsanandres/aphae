using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class PersonalityTests
    {
        [Test]
        public void TheWholeCastLoads()
        {
            foreach (string id in PersonalityProfile.CastIds)
            {
                var profile = PersonalityProfile.Load(id);
                Assert.IsNotNull(profile, id);
                Assert.AreEqual(id, profile.Name.ToLowerInvariant());
                Assert.IsNotEmpty(profile.Description, id);
                Assert.AreEqual(3, profile.Goals.Count, id);
                Assert.AreEqual(3, profile.Quirks.Count, id);
                Assert.IsNotEmpty(profile.VoiceLines, id);
            }
            Assert.IsNull(PersonalityProfile.Load("nobody"));
        }

        [Test]
        public void AliceCarriesHerGodotNumbers()
        {
            var alice = PersonalityProfile.Load("alice");
            Assert.AreEqual(0.4f, alice.Openness, 0.0001f);
            Assert.AreEqual(0.9f, alice.Conscientiousness, 0.0001f);
            Assert.AreEqual(0.7f, alice.Extraversion, 0.0001f);
            Assert.AreEqual(1.3f, alice.DecayMultiplier(NeedType.Productivity), 0.0001f);
            Assert.AreEqual(0.8f, alice.DecayMultiplier(NeedType.Social), 0.0001f);
            Assert.AreEqual(1f, alice.DecayMultiplier(NeedType.Health), "health has no multiplier");
            Assert.AreEqual("organized and disciplined, calm and emotionally stable".Replace(", calm and emotionally stable", ""),
                alice.PersonalitySummary());
        }

        [Test]
        public void BrokenOrPartialJsonDoesNotThrow()
        {
            Assert.IsNull(PersonalityProfile.FromJson("{not json"));
            var partial = PersonalityProfile.FromJson("{\"name\":\"Zed\",\"color\":[0.2]}");
            Assert.AreEqual("Zed", partial.Name);
            Assert.AreEqual(0.5f, partial.Openness);
            Assert.AreEqual(1f, partial.DecayMultiplier(NeedType.Energy));
            Assert.AreEqual(0.5f, partial.Color.r, "a short colour array falls back to grey");
        }

        [Test]
        public void MoodFollowsNeedsAndTemperament()
        {
            var clara = PersonalityProfile.Load("clara"); // neuroticism 0.7, agreeableness 0.9
            var needs = new Needs();
            Assert.AreEqual("content", clara.Mood(needs));
            needs.Set(NeedType.Energy, 10f);
            needs.Set(NeedType.Hunger, 10f);
            Assert.AreEqual("exhausted, starving", clara.Mood(needs));
        }

        [Test]
        public void PersonalityScalesHowFastAnAgentsNeedsDrain()
        {
            var sim = new Simulation(3);
            var alice = sim.AgentNamed("Alice");
            Assert.AreEqual(0.12f * 1.3f, alice.Needs.DecayRate(NeedType.Productivity), 0.0001f);
            Assert.AreEqual(0.02f, alice.Needs.DecayRate(NeedType.Health), 0.0001f);
        }
    }
}
