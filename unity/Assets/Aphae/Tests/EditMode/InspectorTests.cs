using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    public class InspectorTests
    {
        [Test]
        public void ThePanelShowsTheLatestReasonsNewestFirstAndTheyFit()
        {
            var sim = new Simulation(7) { EarlySocialHook = false };
            var alice = sim.AddAgent(new PersonalityProfile { Id = "a", Name = "Alma" }, new Vector2(150f, 100f));
            var root = new GameObject("Hud Test", typeof(RectTransform));
            try
            {
                UiKit.MakeCanvas(root, 0);
                var inspector = AgentInspector.Create(root.transform, sim);
                inspector.Show(alice);
                Assert.AreEqual("Nothing decided yet", inspector.Reasons.Text);

                // The longest there is: three reasons that each name a lost seat.
                alice.Reasons.Add(new Reason("Too old to show", 480f));
                foreach (string name in new[] { "Boris", "Emily", "Clive" })
                {
                    var who = sim.AddAgent(new PersonalityProfile { Id = name.ToLowerInvariant(), Name = name }, new Vector2(150f, 100f));
                    var memory = new Memory(MemoryKind.SeatTaken, who.Id, SocialMemory.SeatTaken, 780f, "coffee machine");
                    alice.Reasons.Add(new Reason(SocialMemory.Avoiding(who, memory, 900f), 900f, memory));
                }
                inspector.Show(alice);

                string text = inspector.Reasons.Text;
                StringAssert.StartsWith("15:00  Avoiding Clive: they took the coffee machine I wanted this afternoon\n", text);
                StringAssert.EndsWith("Avoiding Boris: they took the coffee machine I wanted this afternoon", text);
                StringAssert.DoesNotContain("Too old", text);

                var label = inspector.Reasons.Label;
                label.ForceMeshUpdate(true, true);
                Assert.Greater(label.textInfo.characterCount, 0);
                Assert.IsFalse(label.isTextTruncated, "cut off");
                Assert.IsFalse(label.isTextOverflowing, "runs out of the panel");

                // The same for the longest reasons for going to the booth.
                foreach (string name in new[] { "Boris", "Emily", "Clive" })
                {
                    var memory = new Memory(MemoryKind.SeatTaken, name.ToLowerInvariant(), SocialMemory.SeatTaken, 780f, "coffee machine");
                    alice.Reasons.Add(new Reason($"To the confession booth about {name}: {SocialMemory.Describe(memory, sim.AgentNamed(name), 900f)}", 900f, memory));
                }
                inspector.Show(alice);
                StringAssert.StartsWith("15:00  To the confession booth about Clive: they took the coffee machine I wanted this afternoon\n", inspector.Reasons.Text);
                label.ForceMeshUpdate(true, true);
                Assert.IsFalse(label.isTextTruncated, "cut off");
                Assert.IsFalse(label.isTextOverflowing, "runs out of the panel");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AReasonFromAnEarlierDayShowsItsDay()
        {
            var sim = new Simulation(7) { EarlySocialHook = false };
            sim.Brain = _ => Decision.Idle;
            var alice = sim.AddAgent(new PersonalityProfile { Id = "a", Name = "Alma" }, new Vector2(150f, 100f));
            var root = new GameObject("Hud Test", typeof(RectTransform));
            try
            {
                UiKit.MakeCanvas(root, 0);
                var inspector = AgentInspector.Create(root.transform, sim);
                sim.Clock.SetTimeOfDay(23, 58);
                alice.Reasons.Add(new Reason("Getting hungry", 1438f));
                inspector.Show(alice);
                Assert.AreEqual("23:58  Getting hungry", inspector.Reasons.Text);

                // Midnight passes and nothing new is decided: the day appears all the same.
                sim.Clock.Advance(5f);
                Assert.AreEqual(2, sim.Clock.Day);
                inspector.Show(alice);
                Assert.AreEqual("Day 1 23:58  Getting hungry", inspector.Reasons.Text);
                alice.Reasons.Add(new Reason("Getting tired", 1443f));
                inspector.Show(alice);
                Assert.AreEqual("00:03  Getting tired\nDay 1 23:58  Getting hungry", inspector.Reasons.Text);

                var label = inspector.Reasons.Label;
                label.ForceMeshUpdate(true, true);
                Assert.AreEqual(7f, label.fontSize, 0.01f, "short reasons keep their size");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TheLongestReasonsFitWithTheirDays()
        {
            var sim = new Simulation(7) { EarlySocialHook = false };
            sim.Brain = _ => Decision.Idle;
            var bea = sim.AddAgent(new PersonalityProfile { Id = "b", Name = "Bea" }, new Vector2(150f, 100f));
            var root = new GameObject("Hud Test", typeof(RectTransform));
            try
            {
                UiKit.MakeCanvas(root, 0);
                var inspector = AgentInspector.Create(root.transform, sim);
                sim.Clock.Advance(1440f * 12f); // days with two digits
                foreach (string name in new[] { "Boris", "Emily", "Clive" })
                {
                    var who = sim.AddAgent(new PersonalityProfile { Id = name.ToLowerInvariant(), Name = name }, new Vector2(150f, 100f));
                    var memory = new Memory(MemoryKind.KeptMine, who.Id, 4f, 1440f * 11f + 780f);
                    bea.Reasons.Add(new Reason($"To the confession booth about {name}: {SocialMemory.Describe(memory, who, 1440f * 11f + 900f)}", 1440f * 11f + 900f, memory));
                }
                inspector.Show(bea);
                var label = inspector.Reasons.Label;
                StringAssert.StartsWith("Day 12 15:00  To the confession booth about Clive: they kept quiet when my secret came out this afternoon\nDay 12 15:00  ", inspector.Reasons.Text);
                label.ForceMeshUpdate(true, true);
                Assert.Greater(label.textInfo.characterCount, 0);
                Assert.IsFalse(label.isTextTruncated, "cut off");
                Assert.IsFalse(label.isTextOverflowing, "runs out of the panel");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
