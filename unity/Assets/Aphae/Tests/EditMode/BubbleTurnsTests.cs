using System.Collections.Generic;
using System.Linq;
using Aphae.Game;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>Whose line is up, for how long, and what small talk may not do. No scene, only turns.</summary>
    public class BubbleTurnsTests
    {
        const float Frame = 1f / 60f;

        BubbleTurns _turns;
        Dictionary<string, float> _up; // by the words: how long they have been up
        List<string> _order;

        [SetUp]
        public void Empty()
        {
            _turns = new BubbleTurns();
            _up = new Dictionary<string, float>();
            _order = new List<string>();
        }

        void Say(string who, string text, float seconds, bool matters = false, object part = null) =>
            _turns.Say(new BubbleLine { Speaker = who, Text = text, Seconds = seconds, Matters = matters, Part = part });

        void Run(float seconds, float step = Frame)
        {
            for (float done = 0f; done < seconds - step * 0.5f; done += step)
            {
                foreach (var line in _turns.Up)
                {
                    if (!_up.ContainsKey(line.Text))
                        _order.Add(line.Text);
                    _up.TryGetValue(line.Text, out float so);
                    _up[line.Text] = so + step;
                }
                Assert.LessOrEqual(_turns.Up.Count, BubbleTurns.Most);
                CollectionAssert.AllItemsAreUnique(_turns.Up.Select(line => line.Speaker));
                _turns.Tick(step);
            }
        }

        void WasUp(string text, float seconds, float step = Frame)
        {
            Assert.IsTrue(_up.ContainsKey(text), $"\"{text}\" was never up");
            Assert.AreEqual(seconds, _up[text], step * 2.1f, text);
        }

        [Test]
        public void LiveReplyCutsThroughACrowdAndTheImportantLinesResume()
        {
            Say("pip", "first", 3f, true);
            Say("dot", "second", 3f, true);
            Say("boo", "small", 3f);
            Run(1f);
            _turns.Say(new BubbleLine { Speaker = "pip", Text = "reply", Seconds = 4f, Matters = true, Reply = true });
            Say("dot", "third", 3f, true);
            Say("mona", "more small talk", 3f);
            Assert.AreEqual("reply", _turns.Up.Single().Text);
            Run(10f);
            WasUp("reply", 4f);
            WasUp("first", 3f);
            WasUp("second", 3f);
            WasUp("third", 3f);
            WasUp("small", 1f);
            Assert.IsFalse(_up.ContainsKey("more small talk"));
        }

        [Test]
        public void SmallTalkDoesNotTakeALineThatMattersAway([Values(1, 2, 3)] int speed, [Values(3f, 5f, 8f)] float seconds)
        {
            float step = Frame * speed;
            Say("peel", "matters", seconds, matters: true);
            for (float said = 0f; said < seconds + 4f; said += 0.7f)
            {
                if (said < seconds - 1f)
                    Say("peel", "small " + said, 3f);
                Run(0.7f, step);
            }
            WasUp("matters", seconds, step);
            CollectionAssert.AreEqual(new[] { "matters" }, _order, "it came after all, when the talk had moved on");
            Say("peel", "later", 3f);
            Run(4f, step);
            WasUp("later", 3f, step);
        }

        [Test]
        public void SmallTalkTakesTurnsAsItAlwaysDid()
        {
            Say("peel", "one", 3f);
            Run(1f);
            Say("peel", "two", 3f);
            Run(4f);
            WasUp("one", 1f);
            WasUp("two", 3f);
            foreach (string who in new[] { "a", "b", "c", "d", "e" })
                Say(who, who, 3f);
            CollectionAssert.AreEqual(new[] { "b", "c", "d", "e" }, _turns.Up.Select(line => line.Text), "the oldest makes way");
        }

        [Test]
        public void SmallTalkWaitsNoLongerThanThePauseBetweenTwoLines()
        {
            Say("peel", "matters", 5f, matters: true);
            Run(4.7f);
            Say("peel", "just in time", 3f);
            Run(5f);
            WasUp("matters", 5f);
            WasUp("just in time", 3f);
        }

        [Test]
        public void ALineThatMattersDoesNotWaitForSmallTalk()
        {
            Say("peel", "small", 3f);
            Run(1f);
            Say("peel", "matters", 5f, matters: true);
            Run(6f);
            WasUp("small", 1f);
            WasUp("matters", 5f);
        }

        [Test]
        public void TwoLinesThatMatterBothHaveTheirTime([Values(1, 2, 3)] int speed)
        {
            float step = Frame * speed;
            Say("peel", "first", 5f, matters: true);
            Run(0.6f, step);
            Say("peel", "small", 3f);
            Say("peel", "second", 8f, matters: true);
            Run(0.6f, step);
            Say("peel", "small too", 3f);
            Run(14f, step);
            CollectionAssert.AreEqual(new[] { "first", "second" }, _order);
            WasUp("first", 5f, step);
            WasUp("second", 8f, step);
        }

        [Test]
        public void ManyDoNotPileUp()
        {
            for (int i = 0; i < 9; i++)
                Say("peel", "line " + i, 3f, matters: true);
            Assert.AreEqual(BubbleTurns.MostWaiting, _turns.Waiting.Count);
            Run(12f);
            CollectionAssert.AreEqual(new[] { "line 0", "line 7", "line 8" }, _order, "the one that is up stays, and the latest come after it");
            foreach (string text in _order)
                WasUp(text, 3f);
        }

        [Test]
        public void SmallTalkByOthersMakesWay()
        {
            Say("peel", "matters", 5f, matters: true);
            Run(0.5f);
            for (int i = 0; i < 8; i++)
            {
                foreach (string who in new[] { "a", "b", "c", "d" })
                    Say(who, who + i, 3f);
                Run(0.5f);
            }
            Run(3f);
            WasUp("matters", 5f);
        }

        [Test]
        public void WithFourThatMatterUpTheFifthWaitsAndSmallTalkIsLeftOut()
        {
            foreach (string who in new[] { "a", "b", "c", "d", "e" })
                Say(who, who, 8f, matters: true);
            Run(1f);
            Say("f", "small", 3f);
            Run(16f);
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d", "e" }, _order);
            foreach (string who in _order)
                WasUp(who, 8f);
        }

        [Test]
        public void AnAnswerDoesNotComeUpBeforeWhatItAnswers()
        {
            var talk = new object();
            Say("peel", "to the tape", 5f, matters: true);
            Run(1f);
            Say("peel", "asks", 3f, matters: true, part: talk);
            Run(3.5f);
            Say("dot", "answers", 3f, matters: true, part: talk);
            Run(3.5f);
            Say("peel", "closes", 3f, matters: true, part: talk);
            Run(12f);
            CollectionAssert.AreEqual(new[] { "to the tape", "asks", "answers", "closes" }, _order);
            foreach (string text in new[] { "asks", "answers", "closes" })
                WasUp(text, 3f);
        }

        [Test]
        public void InTheBoothTheRestStaysUnsaidAndWhatWasSaidHasItsTime()
        {
            var visit = new object();
            Say("peel", "opener", 4f, matters: true, part: visit);
            Run(4f);
            Say("peel", "admission", 8f, matters: true, part: visit);
            Say("peel", "to the tape", 5f, matters: true);
            Run(2f);
            _turns.End(visit, saidToTheEnd: false);
            Run(6f);
            WasUp("admission", 2f);
            WasUp("to the tape", 5f);

            // Somebody who sat down with a line over their head is behind, and has said it all.
            Say("dot", "before", 5f, matters: true);
            Run(1f);
            visit = new object();
            Say("dot", "opener 2", 4f, matters: true, part: visit);
            Run(4f);
            Say("dot", "admission 2", 8f, matters: true, part: visit);
            Run(8f);
            _turns.End(visit, saidToTheEnd: true);
            Run(12f);
            WasUp("before", 5f);
            WasUp("opener 2", 4f);
            WasUp("admission 2", 8f);

            // On time, and said: what is left of the time goes with them, as ever.
            visit = new object();
            Say("dot", "on time", 8f, matters: true, part: visit);
            Run(5f);
            _turns.End(visit, saidToTheEnd: true);
            Assert.IsEmpty(_turns.Up);
        }
    }
}
