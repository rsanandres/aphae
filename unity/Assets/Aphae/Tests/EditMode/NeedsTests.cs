using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class NeedsTests
    {
        [Test]
        public void NeedsStartFullAndDrainAtTheirBaseRates()
        {
            var needs = new Needs();
            foreach (var need in NeedTypes.All)
                Assert.AreEqual(100f, needs.Get(need));
            for (int i = 0; i < 100; i++)
                needs.Tick();
            Assert.AreEqual(85f, needs.Get(NeedType.Energy), 0.01f);
            Assert.AreEqual(90f, needs.Get(NeedType.Hunger), 0.01f);
            Assert.AreEqual(92f, needs.Get(NeedType.Social), 0.01f);
            Assert.AreEqual(88f, needs.Get(NeedType.Productivity), 0.01f);
            Assert.AreEqual(98f, needs.Get(NeedType.Health), 0.01f);
        }

        [Test]
        public void ValuesClampAndCriticalFiresOnceOnTheWayDown()
        {
            var needs = new Needs();
            int critical = 0, changed = 0;
            needs.Critical += need => { if (need == NeedType.Hunger) critical++; };
            needs.Changed += (_, __) => changed++;

            needs.Set(NeedType.Hunger, 150f);
            Assert.AreEqual(100f, needs.Get(NeedType.Hunger));
            Assert.AreEqual(0, changed, "no change, no event");

            needs.Set(NeedType.Hunger, 21f);
            needs.Set(NeedType.Hunger, 20f);
            needs.Set(NeedType.Hunger, 10f);
            needs.Set(NeedType.Hunger, -5f);
            Assert.AreEqual(0f, needs.Get(NeedType.Hunger));
            Assert.AreEqual(1, critical);

            needs.Restore(NeedType.Hunger, 25f);
            Assert.AreEqual(25f, needs.Get(NeedType.Hunger));
        }

        [Test]
        public void TheMostUrgentNeedIsTheLowestCoreNeed()
        {
            var needs = new Needs();
            needs.Set(NeedType.Health, 1f); // not a decision driver
            needs.Set(NeedType.Social, 40f);
            needs.Set(NeedType.Productivity, 55f);
            Assert.AreEqual(NeedType.Social, needs.MostUrgent());
        }

        [Test]
        public void HealthDrainsFasterForEachCriticalNeed()
        {
            var needs = new Needs();
            needs.Set(NeedType.Energy, 5f);
            needs.Set(NeedType.Hunger, 5f);
            float before = needs.Get(NeedType.Health);
            needs.Tick();
            Assert.AreEqual(0.02f * 2f, before - needs.Get(NeedType.Health), 0.0001f, "two critical needs double the rate");
        }
    }
}
