using System.Collections.Generic;
using System.Text.RegularExpressions;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    public class ConversationTests
    {
        const float Frame = 1f / 60f;

        static Simulation QuietSim(int seed = 31)
        {
            var sim = new Simulation(seed) { EarlySocialHook = false };
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        static void Run(Simulation sim, float seconds)
        {
            int frames = Mathf.RoundToInt(seconds / Frame);
            for (int i = 0; i < frames; i++)
                sim.Tick(Frame);
        }

        static (AgentSim alice, AgentSim bob) StandTogether(Simulation sim)
        {
            var alice = sim.AgentNamed("Alice");
            var bob = sim.AgentNamed("Bob");
            alice.Position = new Vector2(150f, 120f);
            bob.Position = new Vector2(160f, 120f);
            return (alice, bob);
        }

        [Test]
        public void AConversationIsEightAlternatingLinesThenEveryoneIsFree()
        {
            var sim = QuietSim();
            var (alice, bob) = StandTogether(sim);
            var speakers = new List<string>();
            int started = 0, ended = 0;
            sim.Conversations.Started += _ => started++;
            sim.Conversations.LineSpoken += (_, speaker, __, line, ___, ____) =>
            {
                speakers.Add(speaker.Name);
                Assert.IsNotEmpty(line);
            };
            sim.Conversations.Ended += (_, __, completed) => { ended++; Assert.IsTrue(completed); };

            Assert.IsTrue(sim.Conversations.TryStart(alice, bob));
            Assert.AreEqual(AgentState.Talking, alice.State);
            Assert.AreEqual(AgentState.Talking, bob.State);
            Assert.AreSame(bob, alice.TalkingTo);
            Assert.Greater(alice.Facing.x, 0.9f, "they face each other");
            Assert.Less(bob.Facing.x, -0.9f);

            Run(sim, 8 * 3.5f + 0.5f);
            CollectionAssert.AreEqual(new[] { "Alice", "Bob", "Alice", "Bob", "Alice", "Bob", "Alice", "Bob" }, speakers);
            Assert.AreEqual(1, started);
            Assert.AreEqual(1, ended);
            Assert.AreEqual(AgentState.Idle, alice.State);
            Assert.AreEqual(AgentState.Idle, bob.State);
            Assert.IsFalse(sim.Conversations.IsBusy(alice));
            Assert.AreEqual(1, sim.Conversations.CompletedCount);
        }

        [Test]
        public void TalkingRestoresSocialAndWarmsTheRelationship()
        {
            var sim = QuietSim();
            var (alice, bob) = StandTogether(sim);
            alice.Needs.Set(NeedType.Social, 40f);
            bob.Needs.Set(NeedType.Social, 40f);
            float reported = 0f;
            sim.Conversations.Ended += (_, delta, __) => reported = delta;

            sim.Conversations.TryStart(alice, bob);
            Run(sim, 29f);

            float bonus = Relationships.Compatibility(alice.Personality, bob.Personality);
            Assert.AreEqual(3f + bonus, alice.Relationships.With("Bob").Affinity, 0.001f);
            Assert.AreEqual(3f + bonus, bob.Relationships.With("Alice").Affinity, 0.001f);
            Assert.AreEqual(3f + bonus, reported, 0.001f);
            Assert.AreEqual(2f, alice.Relationships.With("Bob").Familiarity);
            Assert.AreEqual(1, bob.Relationships.With("Alice").Interactions);
            // +20 at the end, less what drained over the half minute of talking.
            Assert.That(alice.Needs.Get(NeedType.Social), Is.InRange(57f, 60f));
        }

        [Test]
        public void NobodyIsInTwoConversationsAtOnce()
        {
            var sim = QuietSim();
            var (alice, bob) = StandTogether(sim);
            var clara = sim.AgentNamed("Clara");
            clara.Needs.Set(NeedType.Social, 50f);
            Assert.IsTrue(sim.Conversations.TryStart(alice, bob));
            Assert.IsFalse(sim.Conversations.TryStart(clara, alice));
            Assert.IsFalse(sim.Conversations.TryStart(bob, clara));
            Assert.AreEqual(1, sim.Conversations.Active.Count);
            Assert.That(clara.Needs.Get(NeedType.Social), Is.EqualTo(55f).Within(0.01f), "a small top-up for trying");
            Assert.IsFalse(sim.Conversations.TryStart(alice, alice));
        }

        [Test]
        public void SomeoneBusyAtADeskIsNotInterrupted()
        {
            var sim = QuietSim();
            var alice = sim.AgentNamed("Alice");
            var bob = sim.AgentNamed("Bob");
            var desk = sim.Office.Objects[0];
            bob.Position = desk.UsePoint;
            bob.Execute(Decision.GoTo(desk));
            Run(sim, 0.2f);
            Assert.AreEqual(AgentState.Interacting, bob.State);
            Assert.IsFalse(sim.Conversations.TryStart(alice, bob));
            Assert.AreEqual(AgentState.Interacting, bob.State);
        }

        [Test]
        public void AnAgentWalksUpToTheirPartnerBeforeTalking()
        {
            var sim = QuietSim();
            var alice = sim.AgentNamed("Alice");   // (90,120)
            var clara = sim.AgentNamed("Clara");   // (240,110)
            alice.Execute(Decision.TalkTo(clara));
            Assert.AreEqual(AgentState.Walking, alice.State);
            Run(sim, 4.5f);
            Assert.AreEqual(AgentState.Talking, alice.State);
            Assert.AreEqual(AgentState.Talking, clara.State);
            Assert.LessOrEqual(Vector2.Distance(alice.Position, clara.Position), Config.TalkDistance + 1f);
        }

        [Test]
        public void ConversationsKeepGameTime()
        {
            var sim = QuietSim();
            var (alice, bob) = StandTogether(sim);
            sim.Clock.SetSpeed(3);
            sim.Conversations.TryStart(alice, bob);
            Run(sim, 9f);
            Assert.AreEqual(1, sim.Conversations.Active.Count, "still going after 27 game seconds");
            Run(sim, 0.6f);
            Assert.AreEqual(0, sim.Conversations.Active.Count, "over after 28");

            sim.Clock.SetSpeed(0);
            sim.Conversations.TryStart(alice, bob);
            Run(sim, 60f);
            Assert.AreEqual(1, sim.Conversations.Active.Count, "paused means paused");
        }

        [Test]
        public void EveryLineInEveryPoolSubstitutesCleanly()
        {
            var lines = DialogueLines.Load();
            var token = new Regex(@"\{[a-z_]+\}|%s");
            int total = 0;
            foreach (var pool in lines.Pools())
            {
                Assert.IsNotEmpty(pool.Value, pool.Key);
                foreach (string line in pool.Value)
                {
                    string spoken = DialogueLines.Substitute(line, "Alice", "Bob", "taps her pen", "ship it", "hums", "Morning", "08:00");
                    Assert.IsFalse(token.IsMatch(spoken), $"{pool.Key}: {spoken}");
                    total++;
                }
            }
            Assert.AreEqual(166, total, "all the Godot pools came across");
        }

        [Test]
        public void NeedsAndFeelingsColourWhatIsSaid()
        {
            var sim = QuietSim(8);
            var (alice, bob) = StandTogether(sim);
            var kinds = new Dictionary<string, int>();
            void Sample(int count)
            {
                kinds.Clear();
                for (int i = 0; i < count; i++)
                {
                    sim.Conversations.Lines.Pick(sim, alice, bob, out string kind);
                    kinds.TryGetValue(kind, out int n);
                    kinds[kind] = n + 1;
                }
            }
            int Count(string kind) => kinds.TryGetValue(kind, out int n) ? n : 0;

            Sample(400);
            Assert.Greater(Count("neutral"), 250);
            Assert.That(Count("trait"), Is.InRange(60, 140), "about a quarter are trait lines");
            Assert.AreEqual(0, Count("need"));

            alice.Needs.Set(NeedType.Energy, 10f);
            Sample(400);
            Assert.That(Count("need"), Is.InRange(70, 170), "a tired speaker says so about 30% of the time");

            alice.Needs.Set(NeedType.Energy, 100f);
            alice.Relationships.With("Bob").Affinity = 50f;
            Sample(200);
            Assert.Greater(Count("positive"), 100);
            alice.Relationships.With("Bob").Affinity = -40f;
            Sample(200);
            Assert.Greater(Count("negative"), 100);
        }

        [Test]
        public void TheOfficeOpensWithAConversation()
        {
            var sim = new Simulation(12);
            for (int i = 0; i < 60 * 60 && sim.Conversations.CompletedCount == 0; i++)
                sim.Tick(Frame);
            Assert.GreaterOrEqual(sim.Conversations.CompletedCount, 1, "within the first game hour");
            Assert.Less(sim.Clock.GameMinutes, GameClock.StartMinutes + 60f);
        }
    }
}
