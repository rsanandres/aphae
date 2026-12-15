using System;
using System.Collections.Generic;
using System.Linq;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>Where speech bubbles go when they would cover each other. No scene, only rectangles.</summary>
    public class BubbleLayoutTests
    {
        // The canvas at 16:9 less the margins the bubbles keep, and the sizes one to four lines come out at.
        static readonly Rect Screen = new Rect(-314f, -146f, 628f, 302f);
        static readonly float[] Heights = { 21f, 30.2f, 39.4f, 48.6f };
        static readonly Rect[] NoPanels = new Rect[0];

        static BubbleLayout.Item Bubble(float x, float y, float width = 150f, float height = 30.2f)
        {
            var item = new BubbleLayout.Item { Size = new Vector2(width, height) };
            Over(item, new Vector2(x, y));
            return item;
        }

        // Over a speaker, and on screen, as SpeechBubbleLayer asks for it.
        static void Over(BubbleLayout.Item item, Vector2 speaker)
        {
            float half = item.Size.x * 0.5f;
            item.SpeakerX = speaker.x;
            item.Wanted = new Vector2(Mathf.Clamp(speaker.x, Screen.xMin + half, Screen.xMax - half), Mathf.Clamp(speaker.y, Screen.yMin, Screen.yMax - item.Size.y));
        }

        static Rect RectOf(BubbleLayout.Item item) => new Rect(item.Place.x - item.Size.x * 0.5f, item.Place.y, item.Size.x, item.Size.y);

        static Rect Grown(Rect r, float by) => new Rect(r.xMin - by, r.yMin - by, r.width + by * 2f, r.height + by * 2f);

        static void AssertReadable(IReadOnlyList<BubbleLayout.Item> items, string when)
        {
            for (int i = 0; i < items.Count; i++)
            {
                Rect rect = RectOf(items[i]);
                Assert.That(rect.xMin, Is.GreaterThan(Screen.xMin - 0.1f), when);
                Assert.That(rect.xMax, Is.LessThan(Screen.xMax + 0.1f), when);
                Assert.That(rect.yMin, Is.GreaterThan(Screen.yMin - 0.1f), when);
                Assert.That(rect.yMax, Is.LessThan(Screen.yMax + 0.1f), when);
                for (int j = 0; j < i; j++)
                {
                    Assert.IsFalse(Grown(rect, BubbleLayout.LeastGap * 0.9f).Overlaps(RectOf(items[j])), $"{when}: {rect} covers {RectOf(items[j])}");
                    float side = items[i].SpeakerX - items[j].SpeakerX;
                    if (Mathf.Abs(side) > BubbleLayout.SameSpot && Grown(rect, BubbleLayout.Near * 0.9f).Overlaps(RectOf(items[j])))
                        Assert.GreaterOrEqual((side > 0f ? 1f : -1f) * (items[i].Place.x - items[j].Place.x), -0.1f, $"{when}: not in the order of their speakers");
                }
            }
        }

        static List<BubbleLayout.Item> Crowd(System.Random random, float spread)
        {
            float Between(float a, float b) => a + (b - a) * (float)random.NextDouble();
            var middle = new Vector2(Between(-300f, 300f), Between(-120f, 140f));
            return Enumerable.Range(0, random.Next(2, 5)).Select(_ => Bubble(
                middle.x + Between(-spread, spread), middle.y + Between(-spread, spread) * 0.5f, Between(50f, 152f), Heights[random.Next(4)])).ToList();
        }

        [Test]
        public void WithNothingNearItABubbleStaysExactlyWhereItWas()
        {
            var one = Bubble(37.3f, 12.1f);
            var layout = new BubbleLayout();
            layout.Arrange(new[] { one }, Screen, NoPanels);
            Assert.AreEqual(one.Wanted, one.Place);

            var crowd = new[] { one, Bubble(37.3f, 60f), Bubble(200f, 12f), Bubble(-130f, 12f) };
            layout.Arrange(crowd, Screen, NoPanels);
            foreach (var item in crowd)
                Assert.AreEqual(item.Wanted, item.Place);

            // And goes back there once whatever moved it has gone.
            var late = Bubble(40f, 20f);
            layout.Arrange(new[] { one, late }, Screen, NoPanels);
            Assert.AreNotEqual(late.Wanted, late.Place);
            layout.Arrange(new[] { late }, Screen, NoPanels);
            Assert.AreEqual(late.Wanted, late.Place);
        }

        [Test]
        public void InAnyCrowdEveryLineCanBeReadInTheOrderOfTheSpeakers([Values(30f, 80f, 160f)] float spread)
        {
            var random = new System.Random(1);
            float moved = 0f;
            int bubbles = 0;
            for (int i = 0; i < 5000; i++)
            {
                var crowd = Crowd(random, spread);
                new BubbleLayout().Arrange(crowd, Screen, NoPanels);
                AssertReadable(crowd, "crowd " + i);
                moved += crowd.Sum(b => Vector2.Distance(b.Place, b.Wanted));
                bubbles += crowd.Count;
            }
            Assert.Less(moved / bubbles, 35f, "on average about a bubble's height away at most");
        }

        [Test]
        public void TwoThatMeetMoveNoFurtherThanTheyMust()
        {
            // As in the studio: one speaker a little behind and to the right of the other.
            BubbleLayout.Item left = Bubble(-12f, 46f), right = Bubble(58f, 58f);
            new BubbleLayout().Arrange(new[] { left, right }, Screen, NoPanels);
            AssertReadable(new[] { left, right }, "two");
            Assert.AreEqual(left.Wanted, left.Place, "who spoke first is not moved");
            Assert.AreEqual(right.Wanted.x, right.Place.x, "straight up is the shortest way");
            Assert.AreEqual(left.Place.y + left.Size.y + BubbleLayout.Gap, right.Place.y, 0.01f);

            // Mostly side by side, so aside is shorter.
            left = Bubble(-70f, 46f);
            right = Bubble(70f, 46f);
            new BubbleLayout().Arrange(new[] { left, right }, Screen, NoPanels);
            Assert.AreEqual(right.Wanted + new Vector2(14f, 0f), right.Place);
        }

        [Test]
        public void ANewLineFitsInAroundTheOneBeingRead()
        {
            BubbleLayout.Item first = Bubble(0f, 0f), second = Bubble(30f, 8f), third = Bubble(-30f, -6f);
            var layout = new BubbleLayout();
            layout.Arrange(new[] { first }, Screen, NoPanels);
            layout.Arrange(new[] { first, second }, Screen, NoPanels);
            Vector2 at = second.Place;
            layout.Arrange(new[] { first, second, third }, Screen, NoPanels);
            Assert.AreEqual(first.Wanted, first.Place);
            Assert.AreEqual(at, second.Place);
            AssertReadable(new[] { first, second, third }, "three");
        }

        [Test]
        public void WhileNobodyMovesNothingMoves()
        {
            var random = new System.Random(2);
            for (int i = 0; i < 2000; i++)
            {
                var crowd = Crowd(random, 80f);
                var layout = new BubbleLayout();
                layout.Arrange(crowd, Screen, NoPanels);
                var settled = crowd.Select(b => b.Place).ToArray();
                for (int frame = 0; frame < 5; frame++)
                    layout.Arrange(crowd, Screen, NoPanels);
                CollectionAssert.AreEqual(settled, crowd.Select(b => b.Place).ToArray(), "crowd " + i);
            }
        }

        [Test]
        public void ASmallShakeDoesNotMakeThemFlip()
        {
            var random = new System.Random(3);
            float Shake() => (float)random.NextDouble() - 0.5f;
            int jumps = 0, again = 0;
            const int scenes = 400;
            for (int i = 0; i < scenes; i++)
            {
                var crowd = Crowd(random, 80f);
                var speakers = crowd.Select(b => new Vector2(b.SpeakerX, b.Wanted.y)).ToArray();
                var layout = new BubbleLayout();
                var last = new Vector2[crowd.Count];
                bool jumped = false;
                for (int frame = 0; frame < 120; frame++)
                {
                    for (int b = 0; b < crowd.Count; b++)
                        Over(crowd[b], speakers[b] + new Vector2(Shake(), Shake()));
                    layout.Arrange(crowd, Screen, NoPanels);
                    bool now = frame > 0 && crowd.Where((b, n) => Vector2.Distance(b.Place, last[n]) > 8f).Any();
                    if (now)
                    {
                        jumps++;
                        again += jumped ? 1 : 0;
                        jumped = true;
                    }
                    last = crowd.Select(b => b.Place).ToArray();
                }
            }
            Assert.Less(jumps, scenes / 10, "in 120 frames of shaking");
            Assert.LessOrEqual(again, scenes / 100, "one that settled differently should have settled for good");
        }

        [TestCase(4f)]
        [TestCase(24f)]
        public void ASlowPanMovesThemWithTheirSpeakers(float higher)
        {
            // Two speakers drift apart until there is room for both, then together again.
            BubbleLayout.Item left = Bubble(0f, 0f), right = Bubble(20f, higher);
            var layout = new BubbleLayout();
            var pair = new[] { left, right };
            layout.Arrange(pair, Screen, NoPanels);
            int jumps = 0;
            Vector2 last = right.Place;
            for (int step = 0; step <= 1600; step++)
            {
                float apart = 20f + (step <= 800 ? step : 1600 - step) * 0.2f;
                Over(right, new Vector2(apart, higher));
                layout.Arrange(pair, Screen, NoPanels);
                AssertReadable(pair, "apart " + apart);
                if (Vector2.Distance(last, right.Place) > BubbleLayout.Gap) // less is only the gap being made again
                    jumps++;
                last = right.Place;
                if (apart > 165f)
                    Assert.AreEqual(right.Wanted, right.Place);
            }
            Assert.LessOrEqual(jumps, 2, "once on the way out and once on the way back");
        }

        [Test]
        public void ABubbleIsNotPushedOntoAPanel()
        {
            BubbleLayout.Item first = Bubble(0f, 60f), second = Bubble(0f, 64f);
            var above = new Rect(-60f, 96f, 120f, 30f);
            new BubbleLayout().Arrange(new[] { first, second }, Screen, new[] { above });
            AssertReadable(new[] { first, second }, "by a panel");
            Assert.IsFalse(RectOf(second).Overlaps(above));
            Assert.IsFalse(RectOf(first).Overlaps(above));
        }

        [Test]
        public void SpeechBubblesKeepClearOfTheProducerButtonAndPanel()
        {
            var field = typeof(SpeechBubbleLayer).GetField("Panels", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.IsNotNull(field, "the panel list moved");
            var panels = (string[])field.GetValue(null);
            CollectionAssert.Contains(panels, "Producer/ProducerButton");
            CollectionAssert.Contains(panels, "Producer/ProducerWindow");
        }
    }
}
