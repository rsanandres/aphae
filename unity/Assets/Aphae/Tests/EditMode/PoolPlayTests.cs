using System;
using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;
using static Aphae.Tests.SetStage;

namespace Aphae.Tests
{
    /// <summary>The Pool when things do not go to plan: two at the ladder, people called out of the water, the end of the day, splashes, and those who would rather stay out.</summary>
    public class PoolPlayTests
    {
        // Long enough to wait for one person on the ladder and then climb it, and shorter than a float. Walks are real seconds, which are game minutes here.
        const float LadderTurn = 16f;

        static Simulation Open(int seed) => SetStage.Open("pool", seed);
        static Simulation Quiet(int seed = 1) => SetStage.Quiet("pool", seed);

        static bool InTheWater(AgentSim agent) => agent.UsingObject?.Type == OfficeObject.SwimRing;

        static readonly PlayableSetDefinition Floor = PlayableSetDefinition.Load("pool");

        static bool OnTheLadder(AgentSim agent) =>
            agent.OffTheFloor && agent.State == AgentState.Walking && Mathf.Abs(Floor.SimToWorldXZ(agent.Position).y + 3.6f) < 1f && agent.Height > 0f;

        static void Feel(AgentSim a, AgentSim b, float affinity) =>
            a.Relationships.With(b.Name).Affinity = b.Relationships.With(a.Name).Affinity = affinity;

        // Runs on, and nobody is ever on the ladder with somebody else.
        static void RunOneAtATime(Simulation sim, float minutes)
        {
            for (int i = Mathf.RoundToInt(minutes * Minute); i > 0; i--)
            {
                sim.Tick(Frame);
                if (sim.Agents.Count(OnTheLadder) > 1)
                    Assert.Fail("two on the ladder");
            }
        }

        // --- The ladder ---

        [Test]
        public void TwoWhoWantInAtTheSameMomentGoOneAfterTheOther()
        {
            var sim = Quiet();
            AgentSim boo = Who(sim, "alice"), pip = Who(sim, "clara");
            boo.Position = At(sim, "ring_back").UsePoint;
            pip.Position = At(sim, "ring_front").UsePoint;
            boo.Execute(Decision.GoTo(At(sim, "ring_back")));
            pip.Execute(Decision.GoTo(At(sim, "ring_front")));
            for (int i = 0; i < LadderTurn * Minute && !(InTheWater(boo) && InTheWater(pip)); i++)
                RunOneAtATime(sim, 1f / Minute);
            Assert.IsTrue(InTheWater(boo) && InTheWater(pip), "both got in");
        }

        [Test]
        public void TwoWhoWantOutAtTheSameMomentGoOneAfterTheOther()
        {
            var sim = Quiet();
            AgentSim boo = Who(sim, "alice"), pip = Who(sim, "clara");
            Use(sim, boo, "ring_back");
            Use(sim, pip, "ring_front");
            boo.Execute(Decision.Idle);
            pip.Execute(Decision.Idle);
            RunOneAtATime(sim, LadderTurn);
            foreach (var who in new[] { boo, pip })
            {
                Assert.IsFalse(who.OffTheFloor, who.Name);
                Assert.AreEqual(AgentState.Idle, who.State, who.Name);
                Assert.AreEqual(0f, who.Height);
                Assert.IsTrue(sim.Nav.IsWalkable(who.Position));
            }
            Assert.IsTrue(At(sim, "ring_back").IsAvailable && At(sim, "ring_front").IsAvailable, "both rings are free again");
        }

        [Test]
        public void SomebodyGettingOutGoesBeforeSomebodyGettingIn([Values("ring_back", "ring_front")] string inUse)
        {
            var sim = Quiet();
            AgentSim boo = Who(sim, "alice"), pip = Who(sim, "clara");
            string other = inUse == "ring_back" ? "ring_front" : "ring_back";
            Use(sim, boo, inUse);
            pip.Position = At(sim, other).UsePoint;
            boo.Execute(Decision.Idle);
            pip.Execute(Decision.GoTo(At(sim, other)));
            for (int i = 0; i < LadderTurn * Minute && boo.OffTheFloor; i++)
            {
                RunOneAtATime(sim, 1f / Minute);
                Assert.IsTrue(!pip.OffTheFloor || !boo.OffTheFloor, "waits on the floor until the way is free");
            }
            Assert.IsFalse(boo.OffTheFloor);
            RunOneAtATime(sim, LadderTurn);
            Assert.IsTrue(InTheWater(pip));
        }

        [Test]
        public void TwoWhoWantTheSameRing()
        {
            var sim = Quiet();
            AgentSim boo = Who(sim, "alice"), pip = Who(sim, "clara");
            var ring = At(sim, "ring_back");
            boo.Position = ring.UsePoint;
            pip.Position = PlayableSetDefinition.Load("pool").CellToSim(29, 30);
            boo.Execute(Decision.GoTo(ring));
            pip.Execute(Decision.GoTo(ring));
            RunOneAtATime(sim, LadderTurn);
            Assert.AreSame(ring, boo.UsingObject);
            Assert.IsTrue(pip.CanThink, "and the other does something else");
            Assert.IsFalse(pip.OffTheFloor);
        }

        [TestCase("bar")]
        [TestCase("cabin")]
        [TestCase("chat")]
        [TestCase("walk")]
        [TestCase("other ring")]
        [TestCase("edge")]
        public void SomebodyCalledOutOfARingGetsThere(string where)
        {
            var sim = Quiet();
            AgentSim boo = Who(sim, "alice"), pip = Who(sim, "clara"), peel = Who(sim, "emma");
            bool talked = false, confessed = false;
            sim.Conversations.Started += c => talked = true;
            sim.Secrets.Admitted += c => confessed |= c.Agent == boo;
            Use(sim, pip, "ring_front");
            Use(sim, boo, "ring_back");
            if (where == "other ring")
            {
                pip.Execute(Decision.Idle);
                RunOneAtATime(sim, LadderTurn);
            }
            var spot = PlayableSetDefinition.Load("pool").CellToSim(16, 12);
            switch (where)
            {
                case "bar": boo.Execute(Decision.GoTo(At(sim, "pool_bar"))); break;
                case "cabin": boo.Execute(Decision.GoTo(At(sim, "confession_booth"))); break;
                case "edge": boo.Execute(Decision.GoTo(At(sim, "edge_front"))); break;
                case "other ring": boo.Execute(Decision.GoTo(At(sim, "ring_front"))); break;
                case "chat": boo.Execute(Decision.TalkTo(peel)); break;
                default: boo.WalkTo(spot); break;
            }
            bool there = false;
            for (int i = 0; i < 60 * Minute && !there; i++)
            {
                RunOneAtATime(sim, 1f / Minute);
                there = where switch
                {
                    "bar" => boo.UsingObject == At(sim, "pool_bar"),
                    "cabin" => confessed,
                    "edge" => boo.UsingObject == At(sim, "edge_front"),
                    "other ring" => boo.UsingObject == At(sim, "ring_front"),
                    "chat" => talked,
                    _ => !boo.OffTheFloor && Vector2.Distance(boo.Position, spot) < 6f,
                };
            }
            Assert.IsTrue(there, where);
            Assert.IsTrue(At(sim, "ring_back").IsAvailable, "the ring is free again");
        }

        [Test]
        public void SomebodyHalfwayUpTheLadderCanTurnBackAndForth()
        {
            var sim = Quiet();
            var boo = Who(sim, "alice");
            var ring = At(sim, "ring_back");
            boo.Position = ring.UsePoint;
            boo.Execute(Decision.GoTo(ring));
            for (int i = 0; i < 10 * Minute && boo.Height < 0.6f; i++)
                sim.Tick(Frame);
            Assert.Greater(boo.Height, 0.5f);
            Vector2 before = boo.Position;
            boo.Execute(Decision.Idle);
            sim.Tick(Frame);
            Assert.LessOrEqual(Vector2.Distance(before, boo.Position), 1f, "from where they are, with no jump");
            Run(sim, 2f);
            boo.Execute(Decision.GoTo(ring));
            Run(sim, LadderTurn);
            Assert.AreSame(ring, boo.UsingObject);
        }

        [Test]
        public void TheProducerCanSeatSomebodyWhoIsInARing()
        {
            var sim = Quiet();
            AgentSim boo = Who(sim, "alice"), mona = Who(sim, "dave");
            Use(sim, boo, "ring_back");
            sim.Producer.SetTrust(boo, 100f);
            sim.Producer.SetTrust(mona, 100f);
            for (int tries = 0; tries < 3 && !sim.Producer.IsOnTheWayToSit(boo); tries++)
                sim.Producer.Issue(ProducerMove.SeatRivals, boo, mona);
            Assert.IsTrue(sim.Producer.IsOnTheWayToSit(boo));
            bool both = false;
            for (int i = 0; i < 60 * Minute && !both; i++)
            {
                sim.Tick(Frame);
                both = boo.UsingObject?.Type == OfficeObject.DrinkTable && mona.UsingObject?.Type == OfficeObject.DrinkTable;
            }
            Assert.IsTrue(both);
        }

        /// <summary>Three people and two rings: somebody is in the water or on the ladder when the day ends, over and over, and everybody gets out.</summary>
        [Test]
        public void TheDayEndsWithPeopleInTheWater()
        {
            var sim = Quiet();
            AgentSim boo = Who(sim, "alice"), pip = Who(sim, "clara"), peel = Who(sim, "emma");
            Run(sim, 1440f - sim.Clock.GameMinutes % 1440f - 9f);
            Use(sim, boo, "ring_back");
            int day = sim.Clock.Day;
            pip.Position = At(sim, "ring_front").UsePoint;
            pip.Execute(Decision.GoTo(At(sim, "ring_front")));
            for (int i = 0; i < 20 * Minute && sim.Clock.Day == day; i++)
                RunOneAtATime(sim, 1f / Minute);
            Assert.AreEqual(day + 1, sim.Clock.Day);
            Assert.IsTrue(boo.OffTheFloor, "somebody was in the water when the day ended");
            RunOneAtATime(sim, 60f);
            foreach (var agent in sim.Agents)
            {
                Assert.IsFalse(agent.OffTheFloor, agent.Name);
                Assert.IsTrue(agent.CanThink, agent.Name);
            }
            Use(sim, peel, "ring_back");
        }

        /// <summary>Anybody sent anywhere at any moment, for days. Nobody is left in the water, and nobody waits for ever.</summary>
        [Test]
        public void WhateverTheyAreToldNobodyIsLeftInTheWater([Values(1, 2)] int seed)
        {
            var sim = Quiet(seed);
            var rng = new System.Random(seed);
            var away = new int[sim.Agents.Count];
            for (int step = 0; step < Day; step++)
            {
                sim.Tick(Frame);
                if (rng.Next(6 * Minute) == 0)
                {
                    var who = sim.Agents[rng.Next(5)];
                    switch (rng.Next(6))
                    {
                        case 0: who.Execute(Decision.Idle); break;
                        case 1: who.Execute(Decision.Wander); break;
                        case 2: who.Execute(Decision.TalkTo(sim.Agents[(sim.Agents.ToList().IndexOf(who) + 1 + rng.Next(4)) % 5])); break;
                        default: who.Execute(Decision.GoTo(sim.Office.Objects[rng.Next(2) == 0 ? rng.Next(2) : rng.Next(10)])); break;
                    }
                }
                Assert.LessOrEqual(sim.Agents.Count(OnTheLadder), 1, "two on the ladder");
                for (int i = 0; i < 5; i++)
                {
                    var agent = sim.Agents[i];
                    if (agent.Id == "dave" && InTheWater(agent))
                        Assert.Fail("Mona in the water");
                    away[i] = agent.OffTheFloor && agent.UsingObject == null ? away[i] + 1 : 0;
                    if (away[i] >= 40 * Minute)
                        Assert.Fail($"{agent.Name} is still on the way");
                }
            }
            for (int i = 0; i < 90 * Minute && sim.Agents.Any(a => a.OffTheFloor); i++)
                sim.Tick(Frame);
            Assert.IsFalse(sim.Agents.Any(a => a.OffTheFloor));
            foreach (var ring in sim.Office.Objects.Where(o => o.Way != null))
                Assert.IsTrue(ring.IsAvailable, ring.Id);
        }

        // --- Mona stays out ---

        [Test]
        public void NobodyCanSendMonaIntoTheWater()
        {
            var sim = Quiet();
            var mona = Who(sim, "dave");
            foreach (string ring in new[] { "ring_back", "ring_front" })
            {
                mona.Position = At(sim, ring).UsePoint;
                mona.Execute(Decision.GoTo(At(sim, ring)));
                for (int i = 0; i < LadderTurn * Minute; i++)
                {
                    sim.Tick(Frame);
                    Assert.IsFalse(mona.OffTheFloor);
                }
            }
        }

        [Test]
        public void NoProducerMovePutsMonaInTheWater([Values(1, 2, 3)] int seed)
        {
            var sim = Open(seed);
            var mona = Who(sim, "dave");
            var others = sim.Agents.Where(a => a != mona).ToList();
            int moves = 0;
            for (int step = 0; step < Day * 4; step++)
            {
                if (step % (2 * 60 * Minute) == 0)
                {
                    foreach (var agent in sim.Agents)
                        sim.Producer.SetTrust(agent, 100f);
                    var move = (ProducerMove)(moves % 3);
                    var other = others[moves / 3 % 4];
                    sim.Producer.Issue(move, moves % 2 == 0 ? mona : other, moves % 2 == 0 ? other : mona);
                    moves++;
                }
                sim.Tick(Frame);
                Assert.IsFalse(mona.OffTheFloor && mona.TargetObject?.Type == OfficeObject.SwimRing);
                Assert.IsFalse(At(sim, "ring_back").IsOccupiedBy(mona) || At(sim, "ring_front").IsOccupiedBy(mona), "no ring is kept for Mona either");
            }
        }

        // --- Splashes ---

        // Two in the rings until one splashes the other, with only these two having anything to do.
        static (AgentSim from, AgentSim to, bool funny, List<string> said) SplashBetween(float affinity, out Simulation sim, Action<Simulation, AgentSim, AgentSim> first = null)
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                sim = Quiet(seed);
                AgentSim boo = Who(sim, "alice"), pip = Who(sim, "clara");
                Feel(boo, pip, affinity);
                (AgentSim from, AgentSim to, bool funny)? splash = null;
                var said = new List<string>();
                sim.Activities.Splashed += (a, b, funny) => splash ??= (a, b, funny);
                sim.Activities.Remarked += (who, line, _) => { if (splash != null || said.Count == 0) said.Add(who.Id + ": " + line); };
                Use(sim, boo, "ring_back");
                Use(sim, pip, "ring_front");
                first?.Invoke(sim, boo, pip);
                for (int i = 0; i < 12 * Minute && splash == null; i++)
                    sim.Tick(Frame);
                if (splash == null)
                    continue;
                Run(sim, 2f);
                return (splash.Value.from, splash.Value.to, splash.Value.funny, said);
            }
            Assert.Fail("nobody splashed anybody in 40 tries");
            sim = null;
            return default;
        }

        [Test]
        public void ASplashIsFunnyFromAFriendAndAnnoyingFromARival([Values(40f, -30f)] float affinity)
        {
            var (from, to, funny, said) = SplashBetween(affinity, out var sim);
            bool friends = affinity > 0f;
            Assert.AreEqual(friends, funny);
            var memory = to.Memories.All.Single(m => m.Kind == MemoryKind.Splashed);
            Assert.AreEqual(from.Id, memory.Who);
            var feeling = to.Relationships.With(from.Name);
            if (friends)
            {
                Assert.Greater(memory.Strength, 0f);
                Assert.Greater(feeling.Affinity, affinity);
            }
            else
            {
                Assert.LessOrEqual(memory.Strength, -Secrets.StrongMemory, "enough to bring up in the cabin");
                Assert.Less(feeling.Affinity, affinity);
            }
            Assert.IsFalse(from.Memories.All.Any(m => m.Kind == MemoryKind.Splashed), "whoever did it has nothing to hold against anybody");
            var lines = PlaceLines.Load("pool").Activity(to.Id, friends ? "splashedFriend" : "splashedRival").Select(l => $"{to.Id}: " + l.Replace("{other}", CastNames.Of(from)));
            Assert.IsTrue(said.Any(lines.Contains), string.Join(" / ", said));
            Assert.IsTrue(InTheWater(from) && InTheWater(to), "nobody leaves over it");
        }

        /// <summary>One bad talk is enough. The cross one does the splashing, and it is no joke to either, though they like each other well enough.</summary>
        [Test]
        public void SomebodyWhoIsCrossSplashesAndItIsNotFunny()
        {
            var (from, to, funny, said) = SplashBetween(20f, out var sim, (pool, boo, pip) =>
                boo.Memories.Add(new Memory(MemoryKind.ColdTalk, pip.Id, -6f, pool.Clock.GameMinutes)));
            Assert.AreEqual("alice", from.Id);
            Assert.IsFalse(funny);
            Assert.AreEqual(0, from.Memories.All.Count(m => m.Kind == MemoryKind.Splashed));
            Assert.Less(to.Memories.All.Single(m => m.Kind == MemoryKind.Splashed).Strength, 0f);
            Assert.Greater(to.Relationships.With(from.Name).Affinity, 18f, "and it costs them little");
            var lines = PlaceLines.Load("pool").Activity(to.Id, "splashedRival").Select(l => $"{to.Id}: " + l.Replace("{other}", CastNames.Of(from)));
            Assert.IsTrue(said.Any(lines.Contains), string.Join(" / ", said));
        }

        /// <summary>The same splash with room to remember it and without. A secret and a trust stay, and everything else goes on as usual.</summary>
        [TestCase(MemoryKind.AboutMe)]
        [TestCase(MemoryKind.TrustedMe)]
        [TestCase(MemoryKind.LeakedMine)]
        public void ASplashNeverPushesOutASecretOrATrust(MemoryKind kind)
        {
            Memory[] full = null;
            var (_, to, _, said) = SplashBetween(40f, out var sim, (pool, boo, pip) =>
            {
                // Faint, and the rest far stronger than any splash.
                float now = pool.Clock.GameMinutes;
                foreach (var who in new[] { boo, pip })
                {
                    who.Memories.Add(new Memory(kind, "emma", 1f, now, "", pool.Secrets.HiddenBy(Who(pool, "emma"))));
                    while (who.Memories.All.Count < Memories.Cap)
                        who.Memories.Add(new Memory(MemoryKind.GoodTalk, "emma", 8f, now));
                }
                full = boo.Memories.All.ToArray();
            });
            Assert.AreEqual(Memories.Cap, full.Length);
            CollectionAssert.AreEqual(full.Select(m => m.Kind), to.Memories.All.Select(m => m.Kind));
            Assert.IsFalse(to.Memories.KeepScore(new Memory(MemoryKind.Splashed, "bob", -4.5f, sim.Clock.GameMinutes)), "not even the worst one");
            Assert.IsTrue(to.Reasons.Recent.Any(r => r.Text.EndsWith("splashed me") && r.Memory == null), "a reason names no memory they do not have");
            Assert.Greater(said.Count, 1);
        }

        /// <summary>Often enough to hear those lines, and not so often that the Pool is a place for quarrels. WeekTable.PrintSplashes measures it properly.</summary>
        [Test, Explicit("Plays twelve weeks. PrintSplashes measures it properly.")]
        public void AnnoyingSplashesComeNowAndThen()
        {
            var (all, annoying, _) = WeekTable.SplashesOf(12);
            Assert.That(annoying, Is.InRange(1 / 30.0, 1 / 2.5), $"{annoying:0.000} a day");
            Assert.That(all, Is.InRange(2.0, 5.0));
        }

        [Test]
        public void NobodySplashesSomebodyOnTheLadderOrAlone()
        {
            var sim = Quiet(4);
            int splashes = 0;
            sim.Activities.Splashed += (a, b, _) =>
            {
                splashes++;
                Assert.IsTrue(InTheWater(a) && InTheWater(b));
            };
            AgentSim boo = Who(sim, "alice"), pip = Who(sim, "clara");
            for (int i = 0; i < 10; i++)
                Use(sim, boo, "ring_back");
            Run(sim, 60f);
            Assert.AreEqual(0, splashes + sim.Activities.PoolChats, "nobody to splash or to talk to");
            for (int i = 0; i < 12; i++)
            {
                Use(sim, boo, "ring_back");
                Use(sim, pip, "ring_front");
                Run(sim, 60f);
            }
            Assert.Greater(splashes, 0);
        }

        // --- Being together ---

        [TestCase("ring_back", "ring_front")]
        [TestCase("edge_back", "edge_front")]
        [TestCase("table_side", "table_front")]
        public void TwoSideBySideTalk(string one, string other)
        {
            var sim = Quiet(2);
            AgentSim dot = Who(sim, "bob"), peel = Who(sim, "emma");
            var said = new HashSet<string>();
            sim.Activities.Remarked += (who, _, __) => said.Add(who.Id);
            Use(sim, dot, one);
            Use(sim, peel, other);
            Run(sim, 11f);
            CollectionAssert.AreEquivalent(new[] { "bob", "emma" }, said);
        }

        [Test]
        public void SharingAPlaceIsBetterCompanyAndRivalsStayRivals([Values(0f, -30f)] float affinity)
        {
            var sim = Quiet(5);
            AgentSim boo = Who(sim, "alice"), peel = Who(sim, "emma");
            Feel(boo, peel, affinity);
            Use(sim, boo, "edge_back");
            Use(sim, peel, "edge_front");
            Run(sim, 15f);
            Assert.AreEqual(2, sim.Activities.Dips);
            if (affinity < 0f)
                Assert.LessOrEqual(boo.Relationships.With(peel.Name).Affinity, affinity);
            else
                Assert.GreaterOrEqual(boo.Relationships.With(peel.Name).Affinity, affinity);
        }

        // --- Shy people ---

        [Test]
        public void ShyPeopleStayOutWhileOthersAreAboutAndSwimWhenTheyAreGone()
        {
            var sim = Open(1);
            sim.EarlySocialHook = false;
            var brain = sim.Brain;
            sim.Brain = _ => Decision.Idle;
            var dot = Who(sim, "bob");
            Assert.IsTrue(RoomActivities.IsShy(dot));
            Use(sim, Who(sim, "dave"), "edge_back");
            Use(sim, Who(sim, "emma"), "edge_front");
            foreach (var agent in sim.Agents)
                Content(agent);
            for (int tries = 0; tries < 400; tries++)
                Assert.AreNotEqual(OfficeObject.SwimRing, brain(dot).Object?.Type);

            Run(sim, RoomActivities.ShyDanceCooldownMinutes + 1f);
            int i = 0;
            foreach (var other in sim.Agents.Where(a => a != dot))
                other.Position = PlayableSetDefinition.Load("pool").CellToSim(new[] { 2, 6, 10, 14 }[i++], 15);
            Content(dot);
            Assert.IsTrue(Enumerable.Range(0, 400).Any(_ => brain(dot).Object?.Type == OfficeObject.SwimRing), "and then they get in");
        }

        [Test]
        public void ASwimmerStaysInWhoeverTurnsUp()
        {
            var sim = Quiet();
            var dot = Who(sim, "bob");
            Use(sim, dot, "ring_back");
            int i = 0;
            foreach (var other in sim.Agents.Where(a => a != dot))
                other.Position = At(sim, new[] { "edge_back", "edge_front", "ring_front", "lounger_left" }[i++]).UsePoint;
            Run(sim, 15f);
            Assert.IsTrue(InTheWater(dot));
        }

        // --- Feelings ---

        /// <summary>What WeekTable.Print measures over 30 seeds, on a few. The other sets end at a mean of 39 to 40, 13 to 15 friends, about 4 confessions and one secret out a day.</summary>
        [Test]
        public void AWeekLeavesFeelingsMuchAsItDoesInTheOtherSets()
        {
            var pool = WeekTable.Of("pool", 2);
            string all = $"mean {pool.Mean:0.0}, friends {pool.Friends:0.0}, from -30 {pool.Rivals:0.0}, from +40 {pool.Close:0.0}, confessions {pool.Confessions:0.0}, out {pool.Out:0.0}";
            Assert.That(pool.Mean, Is.InRange(31, 48), all);
            Assert.That(pool.Friends, Is.InRange(10, 18), all);
            Assert.That(pool.Confessions, Is.InRange(3, 5.5), all);
            Assert.That(pool.Out, Is.InRange(0.4, 1.5), all);
            Assert.Less(pool.Rivals, -5, all);
            Assert.Greater(pool.Close, 40, all);
        }
    }
}
