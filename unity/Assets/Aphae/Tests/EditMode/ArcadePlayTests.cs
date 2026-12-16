using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>The Arcade when things do not go to plan: opponents who leave, dances cut short, people who would rather not, and what everybody says about it.</summary>
    public class ArcadePlayTests
    {
        const float Frame = 1f / 60f;
        const int Minute = 60;
        const int Day = Minute * 1440;

        static readonly Regex OldNames = new Regex(@"\b(Alice|Bob|Clara|Dave|Emma)\b");
        static readonly Regex OfficeReason = new Regex(@"\b(work\w*|desks?|tasks?|behind|office|deadlines?|confession booth)\b", RegexOptions.IgnoreCase);

        static Simulation Open(int seed) => PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("arcade"), seed);

        // Nobody decides anything, so only what the test asks for happens.
        static Simulation Quiet(int seed = 1)
        {
            var sim = Open(seed);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        static AgentSim Who(Simulation sim, string id) => sim.Agents.Single(a => a.Id == id);
        static OfficeObject At(Simulation sim, string id) => sim.Office.Objects.Single(o => o.Id == id);

        static void Run(Simulation sim, float minutes)
        {
            for (int i = Mathf.RoundToInt(minutes * Minute); i > 0; i--)
                sim.Tick(Frame);
        }

        static void Use(Simulation sim, AgentSim agent, string station)
        {
            var obj = At(sim, station);
            agent.Position = obj.UsePoint;
            agent.Execute(Decision.GoTo(obj));
            for (int i = 0; i < Minute && agent.UsingObject != obj; i++)
                sim.Tick(Frame);
            Assert.AreSame(obj, agent.UsingObject, $"{agent.Id} at {station}");
        }

        // Too hungry to be asked over for a game.
        static void KeepBusy(Simulation sim, params AgentSim[] except)
        {
            foreach (var agent in sim.Agents.Except(except))
                agent.Needs.Set(NeedType.Hunger, 25f);
        }

        static void Content(AgentSim agent)
        {
            foreach (var need in NeedTypes.Core)
                agent.Needs.Set(need, 95f);
        }

        static int HockeyMemories(AgentSim agent) => agent.Memories.All.Count(m => m.Kind == MemoryKind.WonMatch || m.Kind == MemoryKind.LostMatch);

        // --- Waiting for an opponent ---

        [Test]
        public void NobodyWalksOffWhileTheirOpponentIsOnTheWay()
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            var bob = Who(sim, "bob");
            KeepBusy(sim, alice);
            Use(sim, alice, "air_hockey_left");
            Run(sim, RoomActivities.AirHockeyWaitMinutes - 1.5f);
            bob.Position = PlayableSetDefinition.Load("arcade").CellToSim(5, 15);
            bob.Execute(Decision.GoTo(At(sim, "air_hockey_right")));
            Run(sim, 2f);
            Assert.AreEqual(AgentState.Walking, bob.State, "the walk has to outlast the wait for this to show anything");
            Assert.IsTrue(sim.Activities.IsWaiting(alice));
            Run(sim, 25f);
            Assert.AreEqual(1, sim.Activities.MatchesCompleted);
            Assert.AreEqual(0, sim.Activities.MatchesTimedOut);
        }

        [Test]
        public void SomeoneWithNothingToDoIsAskedOver()
        {
            int played = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                var sim = Quiet(seed);
                foreach (var agent in sim.Agents)
                    Content(agent);
                Use(sim, Who(sim, "alice"), "air_hockey_left");
                Run(sim, 35f);
                played += Math.Min(1, sim.Activities.MatchesCompleted);
            }
            Assert.GreaterOrEqual(played, 10, "with four idle people in the room somebody comes over");
        }

        [Test]
        public void SomeoneKeepingAwayIsNotAskedOver()
        {
            for (int seed = 1; seed <= 8; seed++)
            {
                var sim = Quiet(seed);
                var alice = Who(sim, "alice");
                var bob = Who(sim, "bob");
                KeepBusy(sim, alice, bob);
                Content(bob);
                bob.Memories.Add(new Memory(MemoryKind.ColdTalk, alice.Id, -8f, sim.Clock.GameMinutes));
                Assert.IsNotNull(SocialMemory.KeepsAway(bob, alice, sim.Clock.GameMinutes));
                Use(sim, alice, "air_hockey_left");
                Run(sim, 20f);
                Assert.AreEqual(1, sim.Activities.MatchesTimedOut, $"seed {seed}");
            }
        }

        static int HockeyPicks(Simulation sim, AgentSim agent, Func<AgentSim, Decision> brain, int tries = 300)
        {
            int picks = 0;
            for (int i = 0; i < tries; i++)
                if (brain(agent).Object?.Type == OfficeObject.AirHockey)
                    picks++;
            return picks;
        }

        [Test]
        public void AfterNobodyCameTheyDoNotComeStraightBack()
        {
            var sim = Open(1);
            sim.EarlySocialHook = false;
            var brain = sim.Brain;
            sim.Brain = _ => Decision.Idle;
            var alice = Who(sim, "alice");
            KeepBusy(sim, alice);
            Use(sim, alice, "air_hockey_left");
            Run(sim, 16f);
            Assert.AreEqual(1, sim.Activities.MatchesTimedOut);
            foreach (var agent in sim.Agents)
                Content(agent);
            Assert.AreEqual(0, HockeyPicks(sim, alice, brain));
            KeepBusy(sim, alice);
            Run(sim, RoomActivities.SoloWaitCooldownMinutes);
            foreach (var agent in sim.Agents)
                Content(agent);
            Assert.Greater(HockeyPicks(sim, alice, brain), 0, "and the rest from it ends");
        }

        [Test]
        public void AfterAMatchBothDoSomethingElseFirst()
        {
            var sim = Open(1);
            sim.EarlySocialHook = false;
            var brain = sim.Brain;
            sim.Brain = _ => Decision.Idle;
            var alice = Who(sim, "alice");
            var bob = Who(sim, "bob");
            KeepBusy(sim, alice, bob);
            Use(sim, alice, "air_hockey_left");
            Use(sim, bob, "air_hockey_right");
            Run(sim, 13f);
            Assert.AreEqual(1, sim.Activities.MatchesCompleted);
            foreach (var agent in sim.Agents)
                Content(agent);
            Assert.AreEqual(0, HockeyPicks(sim, alice, brain) + HockeyPicks(sim, bob, brain));
            Assert.Greater(HockeyPicks(sim, Who(sim, "clara"), brain), 0, "somebody who has not played may");
        }

        // --- Leaving in the middle ---

        [Test]
        public void AMatchEndsForBothWhenOneLeaves([Values("snack", "booth", "walk", "producer")] string how)
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            var bob = Who(sim, "bob");
            foreach (var agent in sim.Agents)
                Content(agent);
            Use(sim, alice, "air_hockey_left");
            Use(sim, bob, "air_hockey_right");
            Run(sim, 4f);
            Assert.AreSame(At(sim, "air_hockey_right"), bob.UsingObject, "still playing");

            switch (how)
            {
                case "snack": alice.Execute(Decision.GoTo(At(sim, "snack_bar"))); break;
                case "booth": alice.Execute(Decision.GoTo(At(sim, "confession_booth"))); break;
                case "walk": alice.WalkTo(PlayableSetDefinition.Load("arcade").CellToSim(37, 36)); break;
                default:
                    sim.Producer.SetTrust(alice, 100f);
                    sim.Producer.SetTrust(Who(sim, "emma"), 100f);
                    sim.Producer.Issue(ProducerMove.SeatRivals, alice, Who(sim, "emma"));
                    Run(sim, 0.1f);
                    Assert.AreNotSame(At(sim, "air_hockey_left"), alice.UsingObject, "the producer got them to leave");
                    break;
            }
            Run(sim, 0.1f);
            Assert.IsNull(bob.UsingObject, "nobody is left playing alone");
            Assert.IsFalse(sim.Activities.IsWaiting(alice) || sim.Activities.IsWaiting(bob));
            Assert.AreEqual("Air hockey cut short", bob.Reasons.Latest.Text);
            Assert.AreEqual(0, sim.Activities.MatchesCompleted);
            Assert.AreEqual(0, HockeyMemories(alice) + HockeyMemories(bob), "no winner and no loser");

            Use(sim, Who(sim, "clara"), "air_hockey_left");
            Use(sim, Who(sim, "dave"), "air_hockey_right");
            Run(sim, 13f);
            Assert.AreEqual(1, sim.Activities.MatchesCompleted, "the table is good for the next two");
        }

        [Test]
        public void SomebodyWaitingCanBeCalledAway()
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            KeepBusy(sim, alice);
            Use(sim, alice, "air_hockey_left");
            alice.Execute(Decision.GoTo(At(sim, "snack_bar")));
            Assert.IsFalse(sim.Activities.IsWaiting(alice));
            Run(sim, 20f);
            Assert.AreEqual(0, sim.Activities.MatchesTimedOut, "nobody complains about a wait they gave up");
        }

        /// <summary>A set off screen is not ticked, and a paused one stands still. Either way the match goes on from where it was.</summary>
        [Test]
        public void AMatchPicksUpWhereItWasAfterAPause()
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            var bob = Who(sim, "bob");
            KeepBusy(sim, alice, bob);
            Use(sim, alice, "air_hockey_left");
            Use(sim, bob, "air_hockey_right");
            Run(sim, 5f);
            sim.Clock.SetSpeed(0);
            Run(sim, 60f);
            Assert.AreEqual(0, sim.Activities.MatchesCompleted);
            Assert.AreSame(At(sim, "air_hockey_left"), alice.UsingObject);
            sim.Clock.SetSpeed(1);
            Run(sim, 8f);
            Assert.AreEqual(1, sim.Activities.MatchesCompleted);
        }

        // --- Dancing together ---

        [Test]
        public void ADanceIsSharedOnlyByThoseWhoWereThereForSomeOfIt([Values(2f, 8f)] float together)
        {
            var sim = Quiet();
            var clara = Who(sim, "clara");
            var emma = Who(sim, "emma");
            var pairs = new List<(string, string)>();
            sim.Activities.DancedTogether += (a, b) => pairs.Add((a.Id, b.Id));
            Use(sim, clara, "dance_1");
            Use(sim, emma, "dance_2");
            Run(sim, together);
            clara.Execute(Decision.Idle);
            Run(sim, 17f);
            bool counts = together >= RoomActivities.SharedDanceMinutes;
            Assert.AreEqual(counts ? 1 : 0, sim.Activities.SharedDances);
            Assert.AreEqual(counts ? 0 : 1, sim.Activities.SoloDances);
            CollectionAssert.AreEqual(counts ? new[] { ("emma", "clara") } : new (string, string)[0], pairs, "whoever left did not finish a dance");
        }

        [Test]
        public void PassingOnTheWayOutIsNotDancingTogether()
        {
            var sim = Quiet();
            Use(sim, Who(sim, "clara"), "dance_1");
            Run(sim, 13f);
            Use(sim, Who(sim, "emma"), "dance_2");
            Run(sim, 20f);
            Assert.AreEqual(2, sim.Activities.SoloDances);
            Assert.AreEqual(0, sim.Activities.SharedDances);
        }

        [Test]
        public void RivalsOnTheSameFloorStayRivals()
        {
            var sim = Quiet();
            var clara = Who(sim, "clara");
            var emma = Who(sim, "emma");
            clara.Relationships.With(emma.Name).Affinity = emma.Relationships.With(clara.Name).Affinity = -30f;
            Use(sim, clara, "dance_1");
            Use(sim, emma, "dance_2");
            Run(sim, 18f);
            Assert.AreEqual(2, sim.Activities.SharedDances);
            Assert.LessOrEqual(clara.Relationships.With(emma.Name).Affinity, -29.9f);
            Assert.LessOrEqual(emma.Relationships.With(clara.Name).Affinity, -29.9f);
        }

        // --- Shy people ---

        static void Crowd(Simulation sim, AgentSim around)
        {
            int i = 0;
            foreach (var agent in sim.Agents.Where(a => a != around))
                agent.Position = At(sim, "dance_" + ++i).UsePoint;
        }

        [Test]
        public void ShyPeopleDecideOnceBeforeTheySetOffAndNotAgainForAWhile()
        {
            var sim = Open(1);
            sim.EarlySocialHook = false;
            var brain = sim.Brain;
            sim.Brain = _ => Decision.Idle;
            var bob = Who(sim, "bob");
            Assert.IsTrue(RoomActivities.IsShy(bob));
            Crowd(sim, bob);
            foreach (var agent in sim.Agents)
                Content(agent);
            // Restless and right beside the floor, so it is the first thing they think of.
            bob.Position = At(sim, "dance_1").UsePoint + new Vector2(8f, 0f);
            bob.Needs.Set(NeedType.Productivity, 45f);
            for (int i = 0; i < 400; i++)
                Assert.AreNotEqual(OfficeObject.DanceFloor, brain(bob).Object?.Type);
            Assert.AreEqual(1, sim.Activities.ShyDanceDeclines, "one look, not four hundred");

            // The room clears. They were put off at the first look, and looking again since did not put it further away.
            Run(sim, RoomActivities.ShyDanceCooldownMinutes / 2f);
            bob.Needs.Set(NeedType.Productivity, 45f);
            for (int i = 0; i < 100; i++)
                brain(bob);
            Assert.AreEqual(1, sim.Activities.ShyDanceDeclines);
            Run(sim, RoomActivities.ShyDanceCooldownMinutes / 2f + 1f);
            foreach (var agent in sim.Agents.Where(a => a != bob))
                agent.Position = At(sim, "cabinet_5").UsePoint;
            Content(bob);
            Assert.IsTrue(Enumerable.Range(0, 400).Any(_ => brain(bob).Object?.Type == OfficeObject.DanceFloor), "and then they dance");
        }

        [Test]
        public void ShyPeopleWhoSetOffDanceWhoeverTurnsUp()
        {
            var sim = Quiet();
            var bob = Who(sim, "bob");
            bob.Position = PlayableSetDefinition.Load("arcade").CellToSim(62, 17);
            bob.Execute(Decision.GoTo(At(sim, "dance_4")));
            Crowd(sim, bob);
            Run(sim, 30f);
            Assert.AreEqual(1, sim.Activities.SoloDances);
        }

        // --- Going over to somebody in a game ---

        [Test]
        public void SomeoneWhoWantsCompanyWatchesAPlayerAndDoesNotInterrupt()
        {
            int watching = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                var sim = Open(seed);
                sim.EarlySocialHook = false;
                var brain = sim.Brain;
                sim.Brain = _ => Decision.Idle;
                var alice = Who(sim, "alice");
                var emma = Who(sim, "emma");
                Use(sim, alice, "cabinet_1");
                foreach (var agent in sim.Agents)
                    agent.Needs.Set(NeedType.Energy, 100f);
                Content(emma);
                emma.Needs.Set(NeedType.Social, 45f);
                emma.Position = PlayableSetDefinition.Load("arcade").CellToSim(62, 18);
                foreach (var agent in sim.Agents.Where(a => a != alice && a != emma))
                    agent.Position = PlayableSetDefinition.Load("arcade").CellToSim(3, 15 + sim.Agents.ToList().IndexOf(agent));
                var decision = brain(emma);
                Assert.IsFalse(decision.Action == ActionType.TalkToAgent && decision.Agent == alice, $"seed {seed}: {decision.Reason}");
                if (decision.Reason == "Watching Boo at the arcade cabinet")
                    watching++;
            }
            Assert.Greater(watching, 5);
        }

        [Test]
        public void NobodyCheersSomeoneTheyAreKeepingAwayFrom([Values(false, true)] bool grudge)
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            var bob = Who(sim, "bob");
            Content(bob);
            if (grudge)
                bob.Memories.Add(new Memory(MemoryKind.ColdTalk, alice.Id, -8f, sim.Clock.GameMinutes));
            int cheers = 0;
            sim.Activities.CabinetWatched += (who, _, __) => cheers += who == bob ? 1 : 0;
            Use(sim, alice, "cabinet_1");
            bob.Position = sim.Space.ClearSpot(bob, alice.Position + new Vector2(18f, 6f));
            Run(sim, 3f);
            Assert.AreEqual(grudge ? 0 : 1, cheers);
        }

        // --- Feelings ---

        /// <summary>The booth has a line about beating a rival. A memory weaker than this never reaches it.</summary>
        [Test]
        public void BeatingARivalIsWorthTellingTheBooth()
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            var dave = Who(sim, "dave");
            KeepBusy(sim, alice, dave);
            alice.Relationships.With(dave.Name).Affinity = dave.Relationships.With(alice.Name).Affinity = -30f;
            Use(sim, alice, "air_hockey_left");
            Use(sim, dave, "air_hockey_right");
            Run(sim, 13f);
            var won = new[] { alice, dave }.SelectMany(a => a.Memories.All).Single(m => m.Kind == MemoryKind.WonMatch);
            Assert.GreaterOrEqual(won.Strength, Secrets.StrongMemory);
        }

        // --- Scores and a full memory ---

        // A full memory: one faint entry, and the rest far stronger than any score.
        static Memory FillMemory(Simulation sim, AgentSim agent, string about, MemoryKind faintest, bool secret, float faint = 1f)
        {
            float now = sim.Clock.GameMinutes;
            var one = new Memory(faintest, about, faint, now, "", secret ? sim.Secrets.HiddenBy(Who(sim, about)) : null);
            agent.Memories.Add(one);
            while (agent.Memories.All.Count < Memories.Cap)
                agent.Memories.Add(new Memory(MemoryKind.Ignored, about, -8f, now));
            return one;
        }

        [TestCase(MemoryKind.AboutMe)]
        [TestCase(MemoryKind.SecretOut)]
        [TestCase(MemoryKind.HidFromMe)]
        [TestCase(MemoryKind.LeakedMine)]
        [TestCase(MemoryKind.MyLeak)]
        [TestCase(MemoryKind.TrustedMe)]
        [TestCase(MemoryKind.KeptMine)]
        public void AScoreNeverPushesOutASecretOrATrust(MemoryKind kind)
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            FillMemory(sim, alice, "clara", kind, secret: true);
            var before = alice.Memories.All.ToArray();
            Assert.IsFalse(alice.Memories.KeepScore(new Memory(MemoryKind.WonMatch, "bob", Secrets.StrongMemory, sim.Clock.GameMinutes)));
            CollectionAssert.AreEqual(before, alice.Memories.All);
        }

        [Test]
        public void AScoreTakesThePlaceOfTheFaintestLighterMemoryThatIsNoSecret()
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            float now = sim.Clock.GameMinutes;
            var talk = new Memory(MemoryKind.GoodTalk, "dave", 2f, now);
            var fainter = new Memory(MemoryKind.ColdTalk, "dave", -1.5f, now);
            alice.Memories.Add(fainter);
            alice.Memories.Add(talk);
            var trust = FillMemory(sim, alice, "clara", MemoryKind.TrustedMe, secret: true);
            var score = new Memory(MemoryKind.WonMatch, "bob", 2.5f, now);
            Assert.IsTrue(alice.Memories.KeepScore(score));
            Assert.AreEqual(Memories.Cap, alice.Memories.All.Count);
            CollectionAssert.DoesNotContain(alice.Memories.All, fainter);
            foreach (var kept in new[] { talk, trust, score })
                CollectionAssert.Contains(alice.Memories.All, kept);
        }

        [Test]
        public void AnOlderScoreAgainstSomebodyElseGoesOnlyWhenItIsLighter([Values(1f, 4f)] float older)
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            float now = sim.Clock.GameMinutes;
            var old = new Memory(MemoryKind.WonMatch, "dave", older, now);
            alice.Memories.Add(old);
            var trust = FillMemory(sim, alice, "clara", MemoryKind.TrustedMe, secret: true, faint: 0.6f);
            var score = new Memory(MemoryKind.LostMatch, "bob", -2f, now);
            Assert.AreEqual(older < 2f, alice.Memories.KeepScore(score));
            CollectionAssert.Contains(alice.Memories.All, older < 2f ? score : old);
            CollectionAssert.DoesNotContain(alice.Memories.All, older < 2f ? old : score);
            CollectionAssert.Contains(alice.Memories.All, trust);
            Assert.AreEqual(Memories.Cap, alice.Memories.All.Count);
        }

        [Test]
        public void ARematchOnlyReplacesTheScoreAgainstTheSamePerson()
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            float now = sim.Clock.GameMinutes;
            alice.Memories.Add(new Memory(MemoryKind.WonMatch, "bob", 4f, now));
            var faint = FillMemory(sim, alice, "clara", MemoryKind.GoodTalk, secret: false, faint: 0.6f);
            var score = new Memory(MemoryKind.LostMatch, "bob", -1f, now);
            Assert.IsTrue(alice.Memories.KeepScore(score));
            Assert.AreSame(score, alice.Memories.All.Single(m => m.Who == "bob"));
            CollectionAssert.Contains(alice.Memories.All, faint);
        }

        /// <summary>The same match with room for the score and without: what they say, how they feel and what the booth hears does not depend on it.</summary>
        [Test]
        public void AMatchWhoseScoreIsNotKeptGoesOnAsUsual([Values(0f, -30f)] float affinity)
        {
            (string told, Simulation sim) Match(bool full)
            {
                var sim = Quiet();
                AgentSim alice = Who(sim, "alice"), dave = Who(sim, "dave");
                KeepBusy(sim, alice, dave);
                alice.Relationships.With(dave.Name).Affinity = dave.Relationships.With(alice.Name).Affinity = affinity;
                if (full)
                    foreach (var player in new[] { alice, dave })
                        FillMemory(sim, player, "clara", MemoryKind.TrustedMe, secret: true);
                var told = new List<string>();
                int remembered = 0, remarks = 0;
                sim.Remembered += (_, __) => remembered++;
                sim.Activities.Remarked += (who, line, tone) => { remarks++; told.Add($"{who.Id}: {line} {tone}"); };
                sim.Activities.MatchFinished += (won, lost, _) => told.Add($"{won.Id} beat {lost.Id}");
                Use(sim, alice, "air_hockey_left");
                Use(sim, dave, "air_hockey_right");
                Run(sim, 13f);
                Assert.AreEqual(1, sim.Activities.MatchesCompleted);
                Assert.AreEqual(2, remarks, "both say something");
                Assert.AreEqual(full ? 0 : 2, remembered);
                foreach (var (player, other) in new[] { (alice, dave), (dave, alice) })
                {
                    Assert.AreEqual(full ? 0 : 1, HockeyMemories(player));
                    var feeling = player.Relationships.With(other.Name);
                    told.Add($"{player.Id}: {feeling.Affinity} {feeling.Trust} {feeling.Familiarity} {feeling.Interactions}");
                    var reason = player.Reasons.Recent.Single(r => r.Text.EndsWith("at air hockey"));
                    told.Add(reason.Text);
                    Assert.AreEqual(!full, reason.Memory != null, "a reason names no memory they do not have");
                }
                return (string.Join("\n", told), sim);
            }

            var (room, _) = Match(false);
            var (noRoom, after) = Match(true);
            Assert.AreEqual(room, noRoom);

            // Their own secret first, and then something they do remember.
            var confessor = Who(after, "alice");
            var said = new List<Confession>();
            after.Secrets.Admitted += said.Add;
            for (int visit = 0; visit < 2; visit++)
            {
                Use(after, confessor, "confession_booth");
                Run(after, 16f);
            }
            Assert.AreEqual(2, said.Count);
            Assert.AreEqual(MemoryKind.Ignored, said[1].Memory.Kind);
            CollectionAssert.Contains(confessor.Memories.All, said[1].Memory);
            Assert.IsFalse(said[1].Text.Contains("{"), said[1].Text);
        }

        /// <summary>The same seeds, people and start in the three sets. Games must not make a room of best friends, or turn rivals into friends.</summary>
        [Test]
        public void AWeekLeavesFeelingsMuchAsItDoesInTheOtherSets()
        {
            (double mean, double friends, double rivals, double close) Week(string set)
            {
                const int seeds = 8;
                double mean = 0, friends = 0, rivals = 0, close = 0;
                for (int seed = 1; seed <= seeds; seed++)
                {
                    foreach (bool controlled in new[] { false, true })
                    {
                        var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(set), seed);
                        AgentSim alice = Who(sim, "alice"), bob = Who(sim, "bob"), dave = Who(sim, "dave");
                        if (controlled)
                        {
                            alice.Relationships.With(bob.Name).Affinity = bob.Relationships.With(alice.Name).Affinity = 40f;
                            alice.Relationships.With(dave.Name).Affinity = dave.Relationships.With(alice.Name).Affinity = -30f;
                        }
                        Run(sim, 7 * 1440);
                        if (controlled)
                        {
                            close += (alice.Relationships.With(bob.Name).Affinity + bob.Relationships.With(alice.Name).Affinity) / 2 / seeds;
                            rivals += (alice.Relationships.With(dave.Name).Affinity + dave.Relationships.With(alice.Name).Affinity) / 2 / seeds;
                            continue;
                        }
                        var all = sim.Agents.SelectMany(a => sim.Agents.Where(b => b != a).Select(b => a.Relationships.With(b.Name).Affinity)).ToList();
                        mean += all.Average() / seeds;
                        friends += all.Count(v => v > 30f) / (double)seeds;
                    }
                }
                return (mean, friends, rivals, close);
            }

            var arcade = Week("arcade");
            var others = new[] { Week("studio"), Week("velvet") };
            string all = $"arcade {arcade}, studio {others[0]}, velvet {others[1]}";
            Assert.That(arcade.mean, Is.InRange(others.Min(o => o.mean) - 8, others.Max(o => o.mean) + 8), all);
            Assert.That(arcade.friends, Is.InRange(others.Min(o => o.friends) - 3, others.Max(o => o.friends) + 3), all);
            Assert.Less(arcade.rivals, -5, all);
            Assert.Greater(arcade.close, 40, all);
        }

        // --- What they say ---

        static void CheckReason(string text, string when)
        {
            Assert.IsFalse(OfficeReason.IsMatch(text), $"{when}: {text}");
            Assert.IsFalse(OldNames.IsMatch(text), $"{when}: {text}");
        }

        [Test]
        public void NoReasonForAnyNeedAtAnyLevelIsAboutWork([Values(false, true)] bool everythingBusy)
        {
            var sim = Open(3);
            sim.EarlySocialHook = false;
            var brain = sim.Brain;
            sim.Brain = _ => Decision.Idle;
            int asked = 0;
            if (everythingBusy)
                foreach (var station in sim.Office.Objects)
                    station.Occupy("somebody");
            foreach (var agent in sim.Agents)
            {
                foreach (var need in NeedTypes.Core)
                {
                    for (int level = 2; level <= 100; level += 7)
                    {
                        for (int again = 0; again < 12; again++)
                        {
                            Content(agent);
                            agent.Needs.Set(need, level);
                            CheckReason(brain(agent).Reason ?? "", $"{agent.Id} {need} {level}");
                            asked++;
                        }
                    }
                }
            }
            Assert.AreEqual(5 * NeedTypes.Core.Length * 15 * 12, asked);
        }

        [Test]
        public void NoReasonOrRemarkInFreePlayIsAboutWorkOrUsesAnOldName([Values(1, 2, 3)] int seed)
        {
            var sim = Open(seed);
            var rng = new System.Random(seed);
            int remarks = 0, booth = 0;
            sim.Activities.Remarked += (_, line, __) =>
            {
                remarks++;
                Assert.IsFalse(OldNames.IsMatch(line), line);
                Assert.IsFalse(line.Contains("{"), line);
            };
            for (int step = 0; step < Day * 4; step++)
            {
                sim.Tick(Frame);
                if (step % (Day / 8) == 100) // every need gets low, over and over
                    foreach (var agent in sim.Agents)
                        agent.Needs.Set(NeedTypes.Core[rng.Next(NeedTypes.Core.Length)], rng.Next(5, 100));
                if (step % (Day / 2) == Day / 4) // and the producer keeps at it, so there are memories of that too
                {
                    int a = rng.Next(5), b = (a + 1 + rng.Next(4)) % 5;
                    sim.Producer.Issue((ProducerMove)rng.Next(3), sim.Agents[a], sim.Agents[b]);
                }
                if (step % 30 != 0)
                    continue;
                foreach (var agent in sim.Agents)
                {
                    foreach (var reason in agent.Reasons.Recent)
                    {
                        CheckReason(reason.Text, $"seed {seed}");
                        booth += reason.Text.Contains("photo booth") ? 1 : 0;
                    }
                }
            }
            Assert.Greater(remarks, 20);
            Assert.Greater(booth, 0, "the booth is called what it is");
        }

        // Things people mention that the Arcade does not have. Shared answers are written for a working day in the Studio.
        static readonly Regex NotInHere = new Regex(
            @"\b(lunch|breakfast|dinner|ficus|plants?|flowers?|rota|printers?|stairs|clocks?|windows?|kitchen|fridge|microwave|chairs?|stools?|stage|microphone|piano|curtain call|olives?|coasters?|drinks?|desks?|e-?mails?|meetings?|office|any other business|columns?|bugs?|messages?)\b",
            RegexOptions.IgnoreCase);

        static readonly string[] Answers =
        {
            "seatWorks", "seatRefuses", "seatBackfire", "rumourWorks", "rumourRefuses", "rumourBackfire", "rumourPass",
            "starWorks", "starRefuses", "starBackfire", "starLeftOut",
        };

        [Test]
        public void TheProducerHearsOfNothingTheArcadeDoesNotHave()
        {
            var producer = Open(1).Producer;
            foreach (string id in PersonalityProfile.CastIds.Append("*").Append("somebody new"))
            {
                foreach (string key in Answers)
                {
                    string line = producer.Answer(id, key);
                    Assert.AreNotEqual("...", line, $"{id} {key}");
                    Assert.IsFalse(string.IsNullOrEmpty(line), $"{id} {key}");
                    Assert.IsFalse(NotInHere.IsMatch(line), $"{id} {key}: {line}");
                }
            }
            Assert.AreEqual("Fine. I'll take it. I had a gap between rounds.", producer.Answer("alice", "starWorks"));
        }

        // A sheet with two round hands, a bluebird, a frog, a cat and a banana. The bird has feet, and may forget how they work.
        static readonly Regex NotTheirBodies = new Regex(
            @"\b(hair|ponytail|beard|hands?|fingers?|fingertips|thumbs?|wrists?|elbows?|knuckles|shoes?|sneakers|laces|socks|sleeves?|pocket\w*|bag|legs?|knees?|foot)\b|" + OldNames,
            RegexOptions.IgnoreCase);

        [Test]
        public void ArcadeLinesFitTheBodiesOfTheCast()
        {
            var arcade = PlaceLines.Load("arcade");
            var lines = new List<string>();
            var shared = new HashSet<string>(DialogueLines.Load().Pools().SelectMany(p => p.Value));
            lines.AddRange(DialogueLines.Load().At(arcade).Pools().SelectMany(p => p.Value).Where(line => !shared.Contains(line)));
            Assert.Greater(lines.Count, 15, "the lines the Arcade adds for everybody");
            var sharedSecrets = new HashSet<string>(PersonalityProfile.CastIds.SelectMany(id => SecretPool.Load().For(id)).Select(s => s.text));
            foreach (string id in PersonalityProfile.CastIds)
            {
                lines.AddRange(arcade.Own(id));
                lines.AddRange(SecretPool.Load().At(arcade).For(id).Select(s => s.text).Where(text => !sharedSecrets.Contains(text)));
                foreach (string key in new[] { "watch", "airHockeyWin", "airHockeyLossSore", "airHockeyLossFriend", "airHockeyNoShow", "dance" })
                    lines.AddRange(arcade.Activity(id, key));
            }
            Assert.Greater(lines.Count, 100);
            foreach (string line in lines)
                Assert.IsFalse(NotTheirBodies.IsMatch(line), line);
        }
    }
}
