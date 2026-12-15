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
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
