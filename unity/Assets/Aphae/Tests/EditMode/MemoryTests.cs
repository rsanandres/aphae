using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>What agents remember about each other, what it changes, and the reasons they give.</summary>
    public class MemoryTests
    {
        const float Frame = 1f / 60f;

        static void Run(Simulation sim, float seconds)
        {
            int frames = Mathf.RoundToInt(seconds / Frame);
            for (int i = 0; i < frames; i++)
                sim.Tick(Frame);
        }

        /// <summary>A sim in which nobody decides anything, so a test can set up exactly one event.</summary>
        static Simulation QuietSim(int seed = 31)
        {
            var sim = new Simulation(seed) { EarlySocialHook = false };
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        static Memory Snub(string who, float minutes) =>
            new Memory(MemoryKind.Ignored, who, SocialMemory.Ignored, minutes, "he");

        // --- The effect ---

        // Alice wants company and both the others are near. Everything from here is the sim's own
        // doing: her first think tick, the default brain, the walk it starts.
        static (Decision decision, AgentSim alice, float nextRoll) FirstMove(int seed, Memory planted, System.Action<AgentSim> setUp = null)
        {
            var sim = new Simulation(seed) { EarlySocialHook = false };
            var alice = sim.AgentNamed("Alice");
            alice.Needs.Set(NeedType.Social, 55f);
            setUp?.Invoke(alice);
            if (planted != null)
                alice.Memories.Add(planted);
            Decision? first = null;
            sim.ActionStarted += (agent, decision) =>
            {
                if (agent == alice)
                    first ??= decision;
            };
            for (int i = 0; i < 60 * 6 && first == null; i++)
                sim.Tick(Frame);
            Assert.IsTrue(first.HasValue, $"seed {seed}: Alice never made a move");
            return (first.Value, alice, sim.Value());
        }

        [Test]
        public void OnePlantedMemoryChangesWhoSheWalksOverTo()
        {
            const int seed = 1;
            var without = FirstMove(seed, null);
            var memory = Snub("Bob", GameClock.StartMinutes);
            var with = FirstMove(seed, memory);

            Assert.AreEqual(ActionType.TalkToAgent, without.decision.Action);
            Assert.AreEqual("Bob", without.decision.Agent.Name);
            Assert.IsNull(without.alice.Reasons.Latest.Memory);
            Assert.AreEqual("Wanting company: going over to Bob", without.alice.Reasons.Latest.Text);

            Assert.AreEqual(ActionType.TalkToAgent, with.decision.Action);
            Assert.AreEqual("Clara", with.decision.Agent.Name);
            Assert.AreSame(memory, with.alice.Reasons.Latest.Memory);
            Assert.AreEqual("Avoiding Bob: he ignored me just now", with.alice.Reasons.Latest.Text);
            Assert.AreEqual(without.nextRoll, with.nextRoll, "looking memories up drew a random number");
        }

        [Test]
        public void AcrossManySeedsTheMemoryIsNamedExactlyWhenItChangedTheChoice()
        {
            int bobWithout = 0, bobWith = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                var without = FirstMove(seed, null);
                var with = FirstMove(seed, Snub("Bob", GameClock.StartMinutes));
                Assert.AreEqual(without.nextRoll, with.nextRoll, $"seed {seed}: the random numbers moved on differently");
                string before = without.decision.Agent.Name, after = with.decision.Agent.Name;
                if (before == "Bob") bobWithout++;
                if (after == "Bob") bobWith++;
                if (before == "Clara")
                    Assert.AreEqual("Clara", after, $"seed {seed}: a snub by Bob is no reason to leave Clara");
                Assert.AreEqual(before != after, with.alice.Reasons.Latest.Memory != null, $"seed {seed}");
                Assert.AreEqual(before != after, with.alice.Reasons.Latest.Text.StartsWith("Avoiding Bob"), $"seed {seed}");
            }
            Assert.That(bobWithout, Is.InRange(120, 180), "about even without the memory");
            Assert.Less(bobWith, bobWithout / 2, "far fewer with it");
            Assert.Greater(bobWith, 0, "but he is not shut out");
        }

        [Test]
        public void AGoodMemoryDrawsSomeoneIn()
        {
            int drawn = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                var without = FirstMove(seed, null);
                var with = FirstMove(seed, new Memory(MemoryKind.GoodTalk, "Bob", 8f, GameClock.StartMinutes));
                Assert.AreEqual(without.nextRoll, with.nextRoll);
                if (without.decision.Agent == null || without.decision.Agent.Name == with.decision.Agent.Name)
                {
                    Assert.IsNull(with.alice.Reasons.Latest.Memory);
                    continue;
                }
                Assert.AreEqual("Bob", with.decision.Agent.Name);
                Assert.AreEqual("Looking for Bob: we had a good talk just now", with.alice.Reasons.Latest.Text);
                drawn++;
            }
            Assert.That(drawn, Is.InRange(30, 90), "a pull, not a rule");
        }

        [Test]
        public void HungerStillWins()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var move = FirstMove(seed, new Memory(MemoryKind.GoodTalk, "Bob", 10f, GameClock.StartMinutes),
                    alice => alice.Needs.Set(NeedType.Hunger, 25f));
                Assert.AreEqual("coffee_machine", move.decision.Object?.Type);
                Assert.IsNull(move.alice.Reasons.Latest.Memory);
                Assert.AreEqual("Starving: going to the coffee machine", move.alice.Reasons.Latest.Text);
            }
        }

        [Test]
        public void TheOnlyPersonAroundIsAvoidedUntilTheSnubFadesOrLonelinessWins()
        {
            var sim = new Simulation(3, spawnCast: false) { EarlySocialHook = false };
            var alice = sim.AddAgent(PersonalityProfile.Load("alice"), new Vector2(90f, 120f));
            sim.AddAgent(PersonalityProfile.Load("bob"), new Vector2(160f, 130f));
            alice.Needs.Set(NeedType.Social, 55f);
            alice.Memories.Add(Snub("Bob", GameClock.StartMinutes));
            var brain = new HeuristicBrain(sim);

            var decision = brain.Decide(alice);
            Assert.AreEqual(ActionType.Wander, decision.Action);
            Assert.AreEqual("Avoiding Bob: he ignored me just now", decision.Reason);

            alice.Needs.Set(NeedType.Social, 30f);
            decision = brain.Decide(alice);
            Assert.AreEqual("Bob", decision.Agent?.Name, "lonely enough to let it go");
            Assert.IsNull(decision.Memory);

            alice.Needs.Set(NeedType.Social, 55f);
            sim.Clock.SetTimeOfDay(14); // six hours on
            Assert.AreEqual("Bob", brain.Decide(alice).Agent?.Name, "one snub is over by the afternoon");
        }

        [Test]
        public void WithTimeOnTheirHandsTheyKeepAwayToo()
        {
            var sim = new Simulation(3, spawnCast: false) { EarlySocialHook = false };
            var alice = sim.AddAgent(PersonalityProfile.Load("alice"), new Vector2(90f, 120f));
            sim.AddAgent(PersonalityProfile.Load("bob"), new Vector2(160f, 130f));
            var brain = new HeuristicBrain(sim);
            int Chats() => Enumerable.Range(0, 200).Count(_ => brain.Decide(alice).Action == ActionType.TalkToAgent);

            Assert.Greater(Chats(), 60);
            var snub = Snub("Bob", GameClock.StartMinutes);
            alice.Memories.Add(snub);
            Assert.AreEqual(0, Chats());
            var decisions = Enumerable.Range(0, 200).Select(_ => brain.Decide(alice)).ToList();
            Assert.Greater(decisions.Count(d => d.Memory == snub), 60, "what would have been a chat says why it is not");
            Assert.Greater(decisions.Count(d => d.Memory == null), 60, "the rest had nothing to do with Bob");
        }

        [Test]
        public void AMemoryChangesWhichLineIsSaid()
        {
            (string first, string kind, float nextRoll, Simulation sim) Speak(int seed, Memory planted)
            {
                var sim = QuietSim(seed);
                var alice = sim.AgentNamed("Alice");
                if (planted != null)
                    alice.Memories.Add(planted);
                string line = sim.Conversations.Lines.Pick(sim, alice, sim.AgentNamed("Bob"), out string kind);
                return (line, kind, sim.Value(), sim);
            }

            int cold = 0;
            for (int seed = 1; seed <= 100; seed++)
            {
                var without = Speak(seed, null);
                var with = Speak(seed, Snub("Bob", GameClock.StartMinutes));
                Assert.AreEqual(without.nextRoll, with.nextRoll);
                if (without.kind == "trait")
                {
                    Assert.AreEqual(without.first, with.first);
                    continue;
                }
                Assert.AreEqual("neutral", without.kind);
                Assert.AreEqual("negative", with.kind);
                Assert.AreNotEqual(without.first, with.first);
                cold++;
            }
            Assert.Greater(cold, 50);
        }

        // --- Fading and the cap ---

        [Test]
        public void StrongMemoriesOutlastWeakOnes()
        {
            var weak = new Memory(MemoryKind.GoodTalk, "Bob", 2f, 0f);
            var strong = new Memory(MemoryKind.Ignored, "Bob", -6f, 0f);
            Assert.AreEqual(1f, weak.StrengthAt(120f), 0.001f, "two hours halve a 2");
            Assert.AreEqual(-3f, strong.StrengthAt(360f), 0.001f, "a 6 takes six");
            Assert.Less(weak.StrengthAt(600f) / weak.Strength, strong.StrengthAt(600f) / strong.Strength);

            var memories = new Memories();
            memories.Add(strong);
            memories.Add(weak);
            memories.Fade(60f);
            Assert.AreEqual(2, memories.All.Count);
            memories.Fade(5 * 60f);
            Assert.AreSame(strong, memories.All.Single());
            memories.Fade(24 * 60f);
            Assert.IsEmpty(memories.All, "and even that is gone in a day");
        }

        [Test]
        public void TheSimFadesMemoriesOnItsOwnClock()
        {
            var sim = QuietSim();
            var alice = sim.AgentNamed("Alice");
            alice.Memories.Add(new Memory(MemoryKind.GoodTalk, "Bob", 1f, sim.Clock.GameMinutes));
            sim.Clock.SetSpeed(0);
            Run(sim, 120f);
            Assert.AreEqual(1, alice.Memories.All.Count, "paused");
            sim.Clock.SetSpeed(3);
            Run(sim, 21f); // a little over an hour
            Assert.IsEmpty(alice.Memories.All);
        }

        [Test]
        public void PastTheCapTheFaintestGoesAndTheOldestOfEquals()
        {
            var memories = new Memories();
            for (int i = 0; i < Memories.Cap; i++)
                memories.Add(new Memory(MemoryKind.GoodTalk, "P" + i, i == 7 ? -2f : 5f, 100f));
            memories.Add(new Memory(MemoryKind.GoodTalk, "New", 5f, 100f));
            Assert.AreEqual(Memories.Cap, memories.All.Count);
            Assert.IsFalse(memories.All.Any(m => m.Who == "P7"), "the weak one, though it is neither first nor last");

            memories.Add(new Memory(MemoryKind.GoodTalk, "Newer", 5f, 100f));
            Assert.AreEqual("P1", memories.All[0].Who, "all equal: the first remembered goes");
            Assert.AreEqual("Newer", memories.All[Memories.Cap - 1].Who);

            memories.Add(new Memory(MemoryKind.GoodTalk, "Faint", 1f, 100f));
            Assert.IsFalse(memories.All.Any(m => m.Who == "Faint"), "a trifle does not push out something that matters");
        }

        [Test]
        public void FeelingsAboutOnePersonAreBounded()
        {
            var memories = new Memories();
            for (int i = 0; i < Memories.Cap; i++)
                memories.Add(Snub("Bob", 0f));
            Assert.AreEqual(-Memories.FeelingLimit, memories.FeelingAbout("Bob", 0f));
            Assert.AreEqual(0f, memories.FeelingAbout("Clara", 0f));
        }

        // --- Each real event ---

        static Memory Only(AgentSim agent, MemoryKind kind, string who, float strength)
        {
            var memory = agent.Memories.All.Single();
            Assert.AreEqual(kind, memory.Kind);
            Assert.AreEqual(who, memory.Who);
            Assert.AreEqual(strength, memory.Strength);
            return memory;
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
        public void ATalkThatRunsToItsEndIsRememberedByBoth()
        {
            var sim = QuietSim();
            var (alice, bob) = StandTogether(sim);
            alice.Execute(Decision.TalkTo(bob));
            Run(sim, 20f);
            Assert.IsEmpty(alice.Memories.All, "not before it is over");
            Run(sim, 10f);
            var memory = Only(alice, MemoryKind.GoodTalk, "Bob", SocialMemory.GoodTalk);
            Assert.That(memory.Minutes, Is.InRange(GameClock.StartMinutes + 27f, GameClock.StartMinutes + 29f));
            Only(bob, MemoryKind.GoodTalk, "Alice", SocialMemory.GoodTalk);
        }

        [Test]
        public void AColdReceptionIsRememberedAsOne()
        {
            var sim = QuietSim();
            var (alice, bob) = StandTogether(sim);
            alice.Memories.Add(Snub("Bob", sim.Clock.GameMinutes)); // she is cross with him
            bool wasCold = false;
            sim.Conversations.LineSpoken += (_, speaker, __, ___, kind, tone) =>
            {
                if (speaker == alice)
                    Assert.AreEqual("hostile", tone);
                wasCold |= speaker == alice && kind == "negative";
            };
            bob.Execute(Decision.TalkTo(alice));
            Run(sim, 30f);
            Assert.IsTrue(wasCold);
            Only(bob, MemoryKind.ColdTalk, "Alice", SocialMemory.ColdTalk);
            Assert.AreEqual(MemoryKind.GoodTalk, alice.Memories.All.Last().Kind, "he was friendly enough to her");
            Assert.AreEqual(1, alice.Reasons.Recent.Count(r => r.Text == "Short with Bob: he ignored me just now"), "said once, not per line");
        }

        [Test]
        public void ATalkCutShortLeavesNoMemory()
        {
            var sim = QuietSim();
            var (alice, bob) = StandTogether(sim);
            alice.Execute(Decision.TalkTo(bob));
            Run(sim, 2f);
            alice.Execute(Decision.Wander);
            Run(sim, 1f);
            Assert.IsEmpty(alice.Memories.All);
            Assert.IsEmpty(bob.Memories.All);
        }

        [Test]
        public void WalkingOverToSomeoneMidConversationFeelsLikeBeingIgnored()
        {
            var sim = QuietSim();
            var (alice, bob) = StandTogether(sim);
            var clara = sim.AgentNamed("Clara");
            alice.Execute(Decision.TalkTo(bob));
            clara.Execute(Decision.TalkTo(bob));
            Run(sim, 10f);
            Assert.AreEqual(AgentState.Idle, clara.State);
            Only(clara, MemoryKind.Ignored, "Bob", SocialMemory.Ignored);
            Assert.IsEmpty(bob.Memories.All, "it is only she who minds");
        }

        [Test]
        public void SomeoneWhoStaysAtTheirDeskTurnsYouDown()
        {
            var sim = QuietSim();
            var alice = sim.AgentNamed("Alice");
            var bob = sim.AgentNamed("Bob");
            bob.Position = sim.Office.Objects[0].UsePoint;
            bob.Execute(Decision.GoTo(sim.Office.Objects[0]));
            alice.Execute(Decision.TalkTo(bob));
            Run(sim, 5f);
            Assert.AreEqual(AgentState.Interacting, bob.State);
            Only(alice, MemoryKind.TurnedDown, "Bob", SocialMemory.TurnedDown);
        }

        [Test]
        public void LosingASeatIsHeldAgainstWhoeverTookIt()
        {
            var sim = QuietSim();
            var alice = sim.AgentNamed("Alice");
            var clara = sim.AgentNamed("Clara");
            var couch = sim.Office.Objects.Single(o => o.Type == "couch");
            alice.Execute(Decision.GoTo(couch));
            clara.Execute(Decision.GoTo(couch)); // much nearer
            Run(sim, 12f);
            Assert.IsTrue(couch.IsOccupiedBy(clara));
            var memory = Only(alice, MemoryKind.SeatTaken, "Clara", SocialMemory.SeatTaken);
            Assert.AreEqual("she took the couch I wanted just now", SocialMemory.Describe(memory, sim.Clock.GameMinutes));
            Assert.IsEmpty(clara.Memories.All);
        }

        // --- Reasons ---

        [Test]
        public void OverTwoDaysEveryDecisionHasAReasonAndEveryNamedMemoryIsReal()
        {
            var checkedReasons = new HashSet<Reason>();
            var kinds = new HashSet<MemoryKind>();
            int fromMemory = 0, fromElsewhere = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var sim = new Simulation(seed);
                sim.ActionStarted += (agent, decision) =>
                {
                    Assert.IsNotNull(decision.Reason);
                    Assert.AreEqual(decision.Reason, agent.Reasons.Latest.Text);
                    Assert.AreSame(decision.Memory, agent.Reasons.Latest.Memory);
                    // Avoiding someone never means walking over to them; looking for them always does.
                    if (decision.Reason.StartsWith("Avoiding "))
                        Assert.AreNotEqual(decision.Memory.Who, decision.Agent?.Name);
                    if (decision.Reason.StartsWith("Looking for "))
                        Assert.AreEqual(decision.Memory.Who, decision.Agent.Name);
                };
                for (int i = 0; i < 60 * 2880; i++)
                {
                    sim.Tick(Frame);
                    foreach (var agent in sim.Agents)
                    {
                        Assert.LessOrEqual(agent.Memories.All.Count, Memories.Cap);
                        Assert.LessOrEqual(agent.Reasons.Recent.Count, ReasonLog.Cap);
                        foreach (var memory in agent.Memories.All)
                            kinds.Add(memory.Kind);
                        var reason = agent.Reasons.Latest;
                        if (reason == null || !checkedReasons.Add(reason))
                            continue;
                        Assert.AreNotEqual("No particular reason", reason.Text);
                        if (reason.Memory == null)
                        {
                            fromElsewhere++;
                            StringAssert.DoesNotMatch("^(Avoiding|Looking for|Short with|Cooler with|Friendlier with) ", reason.Text);
                            continue;
                        }
                        fromMemory++;
                        CollectionAssert.Contains(agent.Memories.All, reason.Memory);
                        StringAssert.Contains($"{reason.Memory.Who}: {SocialMemory.Describe(reason.Memory, reason.Minutes)}", reason.Text);
                        bool good = reason.Text.StartsWith("Looking for ") || reason.Text.StartsWith("Friendlier with ");
                        Assert.AreEqual(good, reason.Memory.Strength > 0f, reason.Text);
                    }
                }
            }
            Assert.Greater(fromMemory, 50);
            Assert.Greater(fromElsewhere, fromMemory, "needs still run most of the day");
            Assert.AreEqual(5, kinds.Count, "every kind of memory turns up in ordinary play");
        }

        [Test]
        public void ARepeatedReasonDoesNotFillTheList()
        {
            var log = new ReasonLog();
            for (int i = 0; i < 5; i++)
                log.Add(new Reason("Nothing pressing", i));
            Assert.AreEqual(1, log.Recent.Count);
            Assert.AreEqual(4f, log.Latest.Minutes);
            for (int i = 0; i < 20; i++)
                log.Add(new Reason("Reason " + i, i));
            Assert.AreEqual(ReasonLog.Cap, log.Recent.Count);
            Assert.AreEqual("Reason 19", log.Latest.Text);
        }

        [Test]
        public void ItIsPutIntoWordsByTheTimeOfDay()
        {
            string At(float then, float now) => SocialMemory.Describe(Snub("Bob", then), now);
            Assert.AreEqual("he ignored me just now", At(540f, 545f));
            Assert.AreEqual("he ignored me this morning", At(540f, 700f));
            Assert.AreEqual("he ignored me this afternoon", At(780f, 900f));
            Assert.AreEqual("he ignored me this evening", At(1080f, 1200f));
            Assert.AreEqual("he ignored me yesterday", At(1400f, 1500f));
            Assert.AreEqual("he ignored me 2 days ago", At(1400f, 3000f));
        }

        [Test]
        public void PronounsComeFromTheCharacterDataOrAreThey()
        {
            string[] expected = { "she", "he", "she", "he", "she" };
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], SocialMemory.PronounOf(PersonalityProfile.Load(PersonalityProfile.CastIds[i])), PersonalityProfile.CastIds[i]);
            Assert.AreEqual("they", SocialMemory.PronounOf(new PersonalityProfile { Name = "Bob" }), "never from the name");
            Assert.AreEqual("they", SocialMemory.PronounOf(new PersonalityProfile { Description = "She trained under him." }));
        }

        // --- Replays ---

        static string Diary(int seed)
        {
            var sim = new Simulation(seed);
            var diary = new System.Text.StringBuilder();
            for (int i = 0; i < 60 * 1440; i++)
            {
                sim.Tick(Frame);
                if (i % 600 != 0)
                    continue;
                foreach (var agent in sim.Agents)
                {
                    diary.Append(agent.Name).Append(' ').Append(agent.Position.x.ToString("R")).Append(' ').Append(agent.State);
                    foreach (var memory in agent.Memories.All)
                        diary.Append($"|{memory.Kind} {memory.Who} {memory.Object} {memory.Minutes:R} {memory.StrengthAt(sim.Clock.GameMinutes):R}");
                    foreach (var reason in agent.Reasons.Recent)
                        diary.Append($"|{reason.Minutes:R} {reason.Text}");
                    diary.Append('\n');
                }
            }
            return diary.ToString();
        }

        [Test]
        public void TheSameSeedReplaysMemoriesAndReasonsExactly()
        {
            string first = Diary(99);
            StringAssert.Contains("ignored me", first);
            Assert.AreEqual(first, Diary(99));
            Assert.AreNotEqual(first, Diary(100));
        }
    }
}
