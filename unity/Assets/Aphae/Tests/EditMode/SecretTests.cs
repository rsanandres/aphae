using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>Secrets: where they come from, who hears them, what happens when they get out, and the booth.</summary>
    public class SecretTests
    {
        const float Frame = 1f / 60f;

        static void Run(Simulation sim, float seconds)
        {
            int frames = Mathf.RoundToInt(seconds / Frame);
            for (int i = 0; i < frames; i++)
                sim.Tick(Frame);
        }

        static AgentSim Who(Simulation sim, string id) => sim.Agents.Single(agent => agent.Id == id);

        /// <summary>All five, deciding nothing by themselves.</summary>
        static Simulation Quiet(int seed = 1, bool booth = true)
        {
            var sim = SecretStage.Five(seed, booth);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        static void SetTrust(AgentSim from, AgentSim to, float trust) => from.Relationships.With(to.Name).Trust = trust;

        /// <summary>One real conversation from the first line to the last. The trust given is what they have once it is over.</summary>
        static void Talk(Simulation sim, AgentSim a, AgentSim b, float trustOfA = 0f, float trustOfB = 0f)
        {
            a.Position = new Vector2(150f, 120f);
            b.Position = new Vector2(160f, 120f);
            int before = sim.Conversations.CompletedCount;
            SetTrust(a, b, 0f);
            SetTrust(b, a, 0f);
            a.Execute(Decision.TalkTo(b));
            Run(sim, 20f);
            SetTrust(a, b, trustOfA - 1.5f); // a finished talk adds one and a half
            SetTrust(b, a, trustOfB - 1.5f);
            for (int i = 0; i < 60 * 20 && sim.Conversations.CompletedCount == before; i++)
                sim.Tick(Frame);
            Assert.AreEqual(before + 1, sim.Conversations.CompletedCount, "the talk never finished");
            if (trustOfA > 0f)
                Assert.AreEqual(trustOfA, a.Relationships.With(b.Name).Trust, 0.001f);
        }

        /// <summary>Let them talk until the first has told the second this secret.</summary>
        static void TalkUntilTold(Simulation sim, Secret secret, AgentSim teller, AgentSim listener)
        {
            for (int i = 0; i < 200 && !secret.KnownBy(listener.Id); i++)
                Talk(sim, teller, listener, trustOfA: 90f);
            Assert.IsTrue(secret.KnownBy(listener.Id), $"{teller.Id} never told {listener.Id}");
            var telling = secret.Tellings.Last();
            Assert.AreEqual((teller.Id, listener.Id), (telling.From, telling.To));
        }

        static Memory Latest(AgentSim agent, MemoryKind kind, string about) =>
            agent.Memories.All.LastOrDefault(memory => memory.Kind == kind && memory.Who == about);

        // --- The words ---

        // Runs of four words, so a line that quotes part of a secret is caught as well as one that quotes it all.
        static IEnumerable<string> Phrases(string text)
        {
            var words = Regex.Matches(text.ToLowerInvariant(), @"[a-z0-9']+").Cast<Match>().Select(m => m.Value).ToArray();
            for (int i = 0; i + 4 <= words.Length; i++)
                yield return string.Join(" ", words, i, 4);
        }

        static HashSet<string> EverythingHidden(Simulation sim)
        {
            var pool = SecretPool.Load();
            var all = new HashSet<string>(pool.Characters.SelectMany(c => c.secrets).SelectMany(s => Phrases(s.text)));
            foreach (var words in pool.FromMemories)
                foreach (var agent in sim.Agents)
                    foreach (string obj in new[] { "desk", "couch", "coffee machine", "confession booth" })
                        all.UnionWith(Phrases(CastNames.Read(words.text.Replace("{who}", CastNames.Of(agent)).Replace("{object}", obj))));
            return all;
        }

        static void AssertKeepsQuiet(HashSet<string> hidden, string line) =>
            Assert.IsFalse(Phrases(line).Any(hidden.Contains), "gives a secret away: " + line);

        [Test]
        public void EveryCharacterHasThreeSecretsAndNoneNamesAnyone()
        {
            var pool = SecretPool.Load();
            CollectionAssert.AreEqual(PersonalityProfile.CastIds, pool.Characters.Select(c => c.id));
            var ids = new HashSet<string>();
            string names = string.Join("|", PersonalityProfile.CastIds.Select(id => PersonalityProfile.Load(id).Name));
            var person = new Regex($@"\b({names}|he|him|his|she|her|hers|himself|herself)\b", RegexOptions.IgnoreCase);
            foreach (var character in pool.Characters)
            {
                Assert.AreEqual(3, character.secrets.Length, character.id);
                foreach (var secret in character.secrets)
                {
                    Assert.IsTrue(ids.Add(secret.id), secret.id);
                    Assert.IsNotEmpty(secret.text);
                    StringAssert.DoesNotContain("{", secret.text);
                    Assert.IsFalse(person.IsMatch(secret.text), secret.text);
                }
            }
            foreach (var words in pool.FromMemories)
            {
                Assert.IsFalse(person.IsMatch(words.text), words.text);
                StringAssert.Contains("{who}", words.text);
            }
            foreach (MemoryKind kind in System.Enum.GetValues(typeof(MemoryKind)))
                Assert.IsNotNull(pool.For(kind), $"no words for {kind}");
            Assert.AreEqual(System.Enum.GetValues(typeof(MemoryKind)).Length, pool.FromMemories.Count);
        }

        [Test]
        public void TheLinesAroundASecretGiveNothingAway()
        {
            var pool = SecretPool.Load();
            var hidden = EverythingHidden(SecretStage.Five(1));
            foreach (var lines in new[] { pool.WhisperOwn, pool.WhisperOther, pool.BoothOpeners })
            {
                Assert.IsNotEmpty(lines);
                foreach (string line in lines)
                    AssertKeepsQuiet(hidden, line);
            }
            // Lines quote these, so a secret must not borrow their words.
            foreach (string id in PersonalityProfile.CastIds)
            {
                var person = PersonalityProfile.Load(id);
                foreach (string phrase in person.Quirks.Concat(person.Goals))
                    AssertKeepsQuiet(hidden, phrase);
            }
            foreach (var lines in DialogueLines.Load().Pools())
                foreach (string line in lines.Value)
                    AssertKeepsQuiet(hidden, line);
        }

        [Test]
        public void TheSeedPicksWhatEachStartsWith()
        {
            var seen = new HashSet<string>();
            for (int seed = 1; seed <= 40; seed++)
            {
                var sim = SecretStage.Five(seed);
                var again = SecretStage.Five(seed);
                Assert.AreEqual(5, sim.Secrets.All.Count);
                foreach (var agent in sim.Agents)
                {
                    var secret = sim.Secrets.HiddenBy(agent);
                    Assert.AreEqual(secret.Id, again.Secrets.HiddenBy(Who(again, agent.Id)).Id);
                    Assert.AreEqual(agent.Id, secret.Owner);
                    CollectionAssert.Contains(SecretPool.Load().For(agent.Id).Select(s => s.text), sim.Secrets.Say(secret));
                    seen.Add(secret.Id);
                }
            }
            Assert.AreEqual(15, seen.Count, "every secret turns up");
        }

        // --- Telling ---

        [Test]
        public void NobodyConfidesAtTheTrustGateOrBelow()
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            var bob = Who(sim, "bob");
            var secret = sim.Secrets.HiddenBy(alice);
            foreach (float trust in new[] { 10f, 39f, Secrets.ConfideTrustGate })
                for (int i = 0; i < 40; i++)
                    Talk(sim, alice, bob, trustOfA: trust, trustOfB: trust);
            Assert.IsTrue(sim.Secrets.All.All(s => s.Tellings.Count == 0));

            for (int i = 0; i < 40 && !secret.KnownBy("bob"); i++)
                Talk(sim, alice, bob, trustOfA: Secrets.ConfideTrustGate + 0.5f);
            Assert.IsTrue(secret.KnownBy("bob"), "half a point more is enough");
            Assert.AreEqual("Trusting a secret to " + CastNames.Of(bob), alice.Reasons.Latest.Text);
            Assert.IsNotNull(Latest(bob, MemoryKind.TrustedMe, "alice"));
            Assert.AreEqual(0, sim.Secrets.HiddenBy(bob).Tellings.Count, "his own he keeps: he does not trust her");
        }

        [Test]
        public void ASecretIsPassedOnOnlyToSomeoneTrustedMore()
        {
            var sim = Quiet();
            var (alice, bob, clara) = (Who(sim, "alice"), Who(sim, "bob"), Who(sim, "clara"));
            var secret = sim.Secrets.HiddenBy(alice);
            TalkUntilTold(sim, secret, alice, bob);
            for (int i = 0; i < 80; i++)
                Talk(sim, bob, clara, trustOfA: Secrets.PassTrustGate);
            Assert.IsFalse(secret.KnownBy("clara"));
            TalkUntilTold(sim, secret, bob, clara);
            Assert.AreEqual("Passing on a secret to " + CastNames.Of(clara), bob.Reasons.Latest.Text);
            Assert.IsTrue(secret.PassedOnBy("bob"));
            Assert.IsFalse(secret.PassedOnBy("alice"), "it was hers to tell");
        }

        [Test]
        public void SomeoneWhoHurtThemIsNotConfidedIn()
        {
            var sim = Quiet();
            var (alice, bob) = (Who(sim, "alice"), Who(sim, "bob"));
            for (int i = 0; i < 40; i++)
            {
                alice.Memories.Add(new Memory(MemoryKind.LeakedMine, "bob", -10f, sim.Clock.GameMinutes));
                Talk(sim, alice, bob, trustOfA: 90f);
            }
            Assert.AreEqual(0, sim.Secrets.HiddenBy(alice).Tellings.Count);
        }

        // --- Exposure and fallout ---

        [Test]
        public void TheThirdPersonToLearnExposesItAndOnlyOnce()
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            var secret = sim.Secrets.HiddenBy(alice);
            var exposed = new List<Secret>();
            sim.Secrets.Exposed += exposed.Add;

            TalkUntilTold(sim, secret, alice, Who(sim, "bob"));
            TalkUntilTold(sim, secret, alice, Who(sim, "clara"));
            Assert.IsFalse(secret.Exposed, "two people know");
            Assert.IsEmpty(exposed);
            TalkUntilTold(sim, secret, alice, Who(sim, "dave"));
            Assert.IsTrue(secret.Exposed);
            Assert.AreSame(secret, exposed.Single());
            Assert.AreNotSame(secret, sim.Secrets.HiddenBy(alice));

            for (int i = 0; i < 60; i++)
                Talk(sim, alice, Who(sim, "emma"), trustOfA: 90f);
            for (int i = 0; i < 60; i++)
                Talk(sim, Who(sim, "bob"), Who(sim, "emma"), trustOfA: 90f);
            Assert.AreEqual(3, secret.Tellings.Count, "nobody whispers what is out already");
            Assert.AreEqual(1, exposed.Count(s => s == secret));
        }

        [Test]
        public void WhenTheOwnerToldEveryoneThemselvesNobodyIsBlamed()
        {
            var sim = Quiet();
            var alice = Who(sim, "alice");
            var secret = sim.Secrets.HiddenBy(alice);
            foreach (string id in new[] { "bob", "clara", "dave" })
                TalkUntilTold(sim, secret, alice, Who(sim, id));
            Assert.IsTrue(secret.Exposed);
            foreach (var agent in sim.Agents)
            {
                Assert.IsFalse(agent.Memories.All.Any(m => m.Kind == MemoryKind.LeakedMine || m.Kind == MemoryKind.MyLeak), agent.Id);
                Assert.IsFalse(agent.Reasons.Recent.Any(r => r.Text.Contains("let ")), agent.Id);
            }
            foreach (string id in new[] { "bob", "clara", "dave" })
            {
                Assert.AreEqual(Secrets.KeptMine, Latest(alice, MemoryKind.KeptMine, id).Strength);
                Assert.AreEqual(Secrets.SecretOut, Latest(Who(sim, id), MemoryKind.SecretOut, "alice").Strength);
            }
            Assert.IsFalse(Who(sim, "emma").Memories.All.Any(m => m.Kind >= MemoryKind.TrustedMe), "she had no part in it");
        }

        [Test]
        public void OnlyPeopleWhoPassedItOnAreBlamed()
        {
            var sim = Quiet();
            var (alice, bob, clara, dave) = (Who(sim, "alice"), Who(sim, "bob"), Who(sim, "clara"), Who(sim, "dave"));
            var secret = sim.Secrets.HiddenBy(alice);
            TalkUntilTold(sim, secret, alice, bob);
            TalkUntilTold(sim, secret, bob, clara);
            TalkUntilTold(sim, secret, clara, dave);
            Assert.IsTrue(secret.Exposed);

            Assert.AreEqual(Secrets.LeakedMine, Latest(alice, MemoryKind.LeakedMine, "bob").Strength, "she told him herself");
            Assert.AreEqual(Secrets.LeakedMineHeard, Latest(alice, MemoryKind.LeakedMine, "clara").Strength, "she only heard it");
            Assert.IsNull(Latest(alice, MemoryKind.LeakedMine, "dave"), "he told nobody");
            Assert.IsNotNull(Latest(bob, MemoryKind.MyLeak, "alice"));
            Assert.IsNotNull(Latest(clara, MemoryKind.MyLeak, "alice"));
            Assert.IsNotNull(Latest(dave, MemoryKind.HidFromMe, "alice"));
            float now = sim.Clock.GameMinutes;
            Assert.AreEqual("he let my secret out just now", SocialMemory.Describe(Latest(alice, MemoryKind.LeakedMine, "bob"), bob, now));
            Assert.AreEqual("I let her secret out just now", SocialMemory.Describe(Latest(bob, MemoryKind.MyLeak, "alice"), alice, now));
        }

        // Two runs alike up to the end of one last talk. In one, Bob trusts Dave enough to pass it on; in the other he does not.
        static (Simulation sim, bool exposed, Decision decision, float nextRoll) AfterTheLastTalk(int seed, float trust)
        {
            var sim = Quiet(seed);
            var (alice, bob, clara, dave) = (Who(sim, "alice"), Who(sim, "bob"), Who(sim, "clara"), Who(sim, "dave"));
            var secret = sim.Secrets.HiddenBy(alice);
            TalkUntilTold(sim, secret, alice, bob);
            TalkUntilTold(sim, secret, alice, clara);
            Run(sim, 8 * 60f); // the pleasant chats wear off
            Talk(sim, bob, dave, trustOfA: trust);
            foreach (var need in NeedTypes.Core)
                alice.Needs.Set(need, 100f);
            alice.Needs.Set(NeedType.Social, 55f);
            Decision first = default;
            sim.ActionStarted += (_, decision) => first = decision;
            sim.Brain = new HeuristicBrain(sim).Decide;
            alice.RequestThink();
            return (sim, secret.Exposed, first, sim.Value());
        }

        [Test]
        public void BeingFoundOutChangesWhoSheGoesTo()
        {
            int leaks = 0, changed = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var leaked = AfterTheLastTalk(seed, trust: 90f);
                if (!leaked.exposed)
                    continue;
                leaks++;
                var quiet = AfterTheLastTalk(seed, trust: Secrets.ConfideTrustGate);
                Assert.IsFalse(quiet.exposed);
                Assert.AreEqual(quiet.nextRoll, leaked.nextRoll, $"seed {seed}: secrets drew from the sim's own random numbers");
                if (quiet.decision.Agent.Id == leaked.decision.Agent.Id)
                    continue;
                var reason = Who(leaked.sim, "alice").Reasons.Latest;
                if (reason.Memory?.Kind != MemoryKind.LeakedMine)
                    continue; // it came down to someone who kept quiet instead
                changed++;
                Assert.AreEqual("bob", quiet.decision.Agent.Id, $"seed {seed}");
                Assert.AreEqual($"Avoiding {CastNames.Of(Who(leaked.sim, "bob"))}: he let my secret out just now", reason.Text);
            }
            Assert.Greater(leaks, 10);
            Assert.Greater(changed, 2);
        }

        // --- Secrets that grow out of memories ---

        [Test]
        public void AStrongMemoryTheyStillHaveBecomesASecretAndOnlyOneAtATime()
        {
            var sim = new Simulation(1, secrets: SecretPool.FromJson("{\"from_memories\":" +
                "[{\"memory\":\"SeatTaken\",\"warm\":false,\"text\":\"Not over {who} and the {object}.\"}," +
                "{\"memory\":\"GoodTalk\",\"warm\":true,\"text\":\"Fond of {who}.\"}]}"))
            { EarlySocialHook = false, Brain = _ => Decision.Idle };
            var alice = Who(sim, "alice");
            Assert.IsNull(sim.Secrets.HiddenBy(alice), "an empty pool");
            float now = sim.Clock.GameMinutes;
            alice.Memories.Add(new Memory(MemoryKind.GoodTalk, "clara", SocialMemory.GoodTalk, now));
            Run(sim, 65f);
            Assert.IsNull(sim.Secrets.HiddenBy(alice), "too slight to hide");

            now = sim.Clock.GameMinutes;
            var couch = new Memory(MemoryKind.SeatTaken, "bob", SocialMemory.SeatTaken, now, "couch");
            var desk = new Memory(MemoryKind.SeatTaken, "clara", SocialMemory.SeatTaken, now + 5f, "desk");
            alice.Memories.Add(couch);
            alice.Memories.Add(desk);
            Run(sim, 50f);
            Assert.IsNull(sim.Secrets.HiddenBy(alice), "not yet an hour old");
            Run(sim, 12f);
            var secret = sim.Secrets.HiddenBy(alice);
            Assert.AreSame(couch, secret.Source);
            Assert.AreEqual("bob", secret.About);
            Assert.AreEqual($"Not over {CastNames.Of(Who(sim, "bob"))} and the couch.", sim.Secrets.Say(secret));
            Run(sim, 60f);
            Assert.AreSame(secret, sim.Secrets.All.Single(), "one at a time");
        }

        [Test]
        public void SomeoneIsNeverToldWhatIsHiddenAboutThemButMindsWhenItComesOut()
        {
            foreach (bool warm in new[] { false, true })
            {
                var pool = SecretPool.FromJson("{\"from_memories\":[{\"memory\":\"SeatTaken\",\"warm\":" + (warm ? "true" : "false") +
                    ",\"text\":\"Not over {who} and the {object}.\"}]}");
                var sim = SecretStage.Five(1, pool: pool);
                sim.EarlySocialHook = false;
                sim.Brain = _ => Decision.Idle;
                var (alice, emma) = (Who(sim, "alice"), Who(sim, "emma"));
                alice.Memories.Add(new Memory(MemoryKind.SeatTaken, "emma", SocialMemory.SeatTaken, sim.Clock.GameMinutes, "couch"));
                Run(sim, 61f);
                var secret = sim.Secrets.HiddenBy(alice);
                for (int i = 0; i < 40; i++)
                    Talk(sim, alice, emma, trustOfA: 90f);
                Assert.AreEqual(0, secret.Tellings.Count);
                TalkUntilTold(sim, secret, alice, Who(sim, "bob"));
                for (int i = 0; i < 40; i++)
                    Talk(sim, Who(sim, "bob"), emma, trustOfA: 90f);
                Assert.IsFalse(secret.KnownBy("emma"), "not from him either");
                TalkUntilTold(sim, secret, alice, Who(sim, "clara"));
                Assert.IsNull(Latest(emma, MemoryKind.AboutMe, "alice"));
                TalkUntilTold(sim, secret, alice, Who(sim, "dave"));

                var memory = Latest(emma, MemoryKind.AboutMe, "alice");
                Assert.AreEqual(warm ? Secrets.AboutMe : -Secrets.AboutMe, memory.Strength);
                Assert.AreEqual(warm ? "her kind secret about me came out just now" : "her secret about me came out just now",
                    SocialMemory.Describe(memory, alice, sim.Clock.GameMinutes));
            }
        }

        // --- The booth ---

        static OfficeObject BoothOf(Simulation sim) => sim.Office.Objects.Single(o => o.Type == OfficeObject.ConfessionBooth);

        static AgentSim SendToBooth(Simulation sim, string id)
        {
            var agent = Who(sim, id);
            agent.Position = BoothOf(sim).UsePoint;
            agent.Execute(Decision.GoTo(BoothOf(sim)));
            Run(sim, 0.1f);
            Assert.AreSame(BoothOf(sim), agent.UsingObject);
            return agent;
        }

        [Test]
        public void AnAdmissionIsSaidInTheBoothAndNobodyElseLearnsIt()
        {
            var sim = Quiet();
            var lines = new List<string>();
            var order = new List<string>();
            sim.Secrets.ConfessionStarted += _ => order.Add("started");
            sim.Secrets.BoothLine += (_, line, __) => { order.Add("line"); lines.Add(line); };
            sim.Secrets.Admitted += _ => order.Add("admitted");
            sim.Secrets.ConfessionEnded += c => { order.Add("ended"); Assert.IsTrue(c.Said); };
            sim.Conversations.LineSpoken += (_, __, ___, ____, _____, ______) => Assert.Fail("spoken on the floor");
            var secret = sim.Secrets.HiddenBy(Who(sim, "alice"));
            string before = string.Join("|", sim.Agents.Select(a => a.Memories.All.Count));
            Who(sim, "bob").Position = BoothOf(sim).UsePoint + new Vector2(12f, 0f); // right outside

            var alice = SendToBooth(sim, "alice");
            Assert.AreSame(alice, sim.Secrets.InBooth.Single().Agent);
            Run(sim, 3f);
            Assert.AreEqual(1, lines.Count);
            CollectionAssert.Contains(SecretPool.Load().BoothOpeners, lines[0]);
            Run(sim, 8f);
            Assert.AreEqual(sim.Secrets.Say(secret), lines[1]);
            Assert.IsFalse(secret.Admitted, "she has not got to the end of it");
            Run(sim, 2f);
            Assert.IsTrue(secret.Admitted);
            Assert.AreSame(secret, sim.Secrets.Admissions.Single().Secret);
            Run(sim, 5f);

            CollectionAssert.AreEqual(new[] { "started", "line", "line", "admitted", "ended" }, order);
            Assert.IsEmpty(sim.Secrets.InBooth);
            Assert.AreEqual("Said my piece: leaving the booth", alice.Reasons.Latest.Text);
            Assert.AreNotEqual(BoothOf(sim).UsePoint, alice.Position, "she makes room for the next");
            Assert.AreEqual(0, secret.Tellings.Count);
            Assert.AreSame(secret, sim.Secrets.HiddenBy(alice), "still hidden from the cast");
            Assert.AreEqual(before, string.Join("|", sim.Agents.Select(a => a.Memories.All.Count)));
        }

        [Test]
        public void PulledAwayBeforeTheEndItDoesNotCount()
        {
            foreach (string how in new[] { "leaves", "booth removed" })
            {
                foreach (float after in new[] { 2f, 11.5f })
                {
                    var sim = Quiet();
                    sim.Secrets.Admitted += _ => Assert.Fail("admitted " + how);
                    Confession ended = null;
                    sim.Secrets.ConfessionEnded += c => ended = c;
                    var alice = SendToBooth(sim, "alice");
                    Run(sim, after);
                    if (how == "leaves")
                        alice.Execute(Decision.Wander);
                    else
                        sim.Office.RemoveObject(BoothOf(sim));
                    Run(sim, 20f);
                    Assert.IsFalse(ended.Said);
                    Assert.IsFalse(sim.Secrets.HiddenBy(alice).Admitted);
                    Assert.IsEmpty(sim.Secrets.Admissions);
                    Assert.IsEmpty(sim.Secrets.InBooth);
                }
            }
        }

        [Test]
        public void OnePersonAtATime()
        {
            var sim = Quiet();
            SendToBooth(sim, "alice");
            var bob = Who(sim, "bob");
            bob.Position = BoothOf(sim).UsePoint;
            bob.Execute(Decision.GoTo(BoothOf(sim)));
            Run(sim, 0.5f);
            Assert.AreEqual(1, sim.Secrets.InBooth.Count);
            Assert.IsNull(bob.UsingObject);
        }

        [Test]
        public void WithTheSecretSaidAMemoryIsNextAndTheReasonNamesIt()
        {
            var sim = Quiet();
            var alice = SendToBooth(sim, "alice");
            Run(sim, 20f);
            Assert.AreEqual(1, sim.Secrets.Admissions.Count);
            sim.Clock.SetTimeOfDay(20);
            foreach (var need in NeedTypes.Core)
                alice.Needs.Set(need, 100f);
            var brain = new HeuristicBrain(sim);
            for (int i = 0; i < 100; i++)
                Assert.AreNotEqual(OfficeObject.ConfessionBooth, brain.Decide(alice).Object?.Type, "nothing to say");

            var snub = new Memory(MemoryKind.Ignored, "bob", SocialMemory.Ignored, sim.Clock.GameMinutes);
            alice.Memories.Add(snub);
            Decision visit = default;
            for (int i = 0; i < 100 && visit.Object == null; i++)
            {
                var decision = brain.Decide(alice);
                if (decision.Object?.Type == OfficeObject.ConfessionBooth)
                    visit = decision;
            }
            Assert.AreSame(snub, visit.Memory);
            Assert.AreEqual($"To the confession booth about {CastNames.Of(Who(sim, "bob"))}: he ignored me just now", visit.Reason);
            SendToBooth(sim, "alice");
            Run(sim, 20f);
            var said = sim.Secrets.Admissions.Last();
            Assert.AreSame(snub, said.Memory);
            Assert.IsNull(said.Secret);
            StringAssert.Contains(CastNames.Of(Who(sim, "bob")), said.Text);
        }

        [Test]
        public void ABoothReasonNamesAMemoryOnlyIfItSetWhatTheyCameToSay()
        {
            Decision Visit(params Memory[] memories)
            {
                var sim = Quiet();
                var alice = SendToBooth(sim, "alice");
                Run(sim, 20f);
                sim.Clock.SetTimeOfDay(20);
                foreach (var need in NeedTypes.Core)
                    alice.Needs.Set(need, 100f);
                foreach (var memory in memories)
                    alice.Memories.Add(memory);
                var brain = new HeuristicBrain(sim);
                for (int i = 0; i < 100; i++)
                {
                    var decision = brain.Decide(alice);
                    if (decision.Object?.Type == OfficeObject.ConfessionBooth)
                        return decision;
                }
                Assert.Fail("never went");
                return default;
            }
            Memory By(string who) => new Memory(MemoryKind.Ignored, who, SocialMemory.Ignored, 1200f);
            string bob = CastNames.Of(Who(Quiet(), "bob"));

            Memory one = By("clara"), other = By("bob");
            Assert.AreSame(other, Visit(one, other).Memory, "without it she would have talked about someone else");
            var twice = Visit(By("bob"), By("bob"));
            Assert.IsNull(twice.Memory, "without either she would have said the very same thing");
            Assert.AreEqual($"To the confession booth about {bob}: he ignored me more than once", twice.Reason);
        }

        [Test]
        public void TheBoothIsNotAnOptionWhenThereIsNoneOrANeedIsPressing()
        {
            int visits = 0;
            for (int seed = 1; seed <= 30; seed++)
            {
                foreach (bool booth in new[] { false, true })
                {
                    var sim = Quiet(seed, booth);
                    var brain = new HeuristicBrain(sim);
                    foreach (var agent in sim.Agents)
                    {
                        foreach (var need in NeedTypes.Core)
                            agent.Needs.Set(need, 71f);
                        for (int i = 0; i < 20; i++)
                        {
                            var decision = brain.Decide(agent);
                            if (decision.Object?.Type != OfficeObject.ConfessionBooth)
                                continue;
                            Assert.IsTrue(booth);
                            Assert.AreEqual("A secret to get off my chest: going to the confession booth", decision.Reason);
                            visits++;
                        }
                        foreach (var need in NeedTypes.Core)
                        {
                            agent.Needs.Set(need, 70f);
                            for (int i = 0; i < 10; i++)
                                Assert.AreNotEqual(OfficeObject.ConfessionBooth, brain.Decide(agent).Object?.Type, $"{need} is pressing");
                            agent.Needs.Set(need, 71f);
                        }
                    }
                }
            }
            Assert.Greater(visits, 100);
        }

        // --- Whole runs ---

        // Friends from the start, so that a few days hold everything that can happen.
        static Simulation Friends(int seed, bool booth = true)
        {
            var sim = SecretStage.Five(seed, booth);
            foreach (var a in sim.Agents)
                foreach (var b in sim.Agents)
                    if (a != b)
                        SetTrust(a, b, 55f);
            return sim;
        }

        [Test]
        public void OverManySeedsTheTruthIsHeardOnlyInTheBooth()
        {
            int admissions = 0, exposures = 0, blamed = 0, passed = 0, grown = 0, pressing = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var sim = Friends(seed);
                var hidden = EverythingHidden(sim);
                var heard = new HashSet<Reason>();
                void InBooth(Confession c) => Assert.AreEqual(OfficeObject.ConfessionBooth, c.Agent.UsingObject?.Type, "said outside the booth");
                sim.Conversations.LineSpoken += (_, __, ___, line, ____, _____) => AssertKeepsQuiet(hidden, line);
                sim.Secrets.Whispered += (_, __, line) => AssertKeepsQuiet(hidden, line);
                sim.Secrets.BoothLine += (c, _, __) => InBooth(c);
                sim.Secrets.Admitted += c =>
                {
                    InBooth(c);
                    Assert.IsTrue(c.Speaking);
                    if (c.Memory != null)
                        CollectionAssert.Contains(c.Agent.Memories.All, c.Memory);
                    admissions++;
                };
                sim.ActionStarted += (agent, decision) =>
                {
                    if (decision.Object?.Type != OfficeObject.ConfessionBooth)
                        return;
                    foreach (var need in NeedTypes.Core)
                        Assert.Greater(agent.Needs.Get(need), 70f);
                    pressing++;
                };
                sim.Secrets.Exposed += secret =>
                {
                    Assert.AreEqual(Secrets.ExposureCount, secret.Tellings.Count);
                    Assert.AreEqual(3, secret.Tellings.Select(t => t.To).Distinct().Count());
                    exposures++;
                    var owner = Who(sim, secret.Owner);
                    foreach (var memory in owner.Memories.All.Where(m => m.Kind == MemoryKind.LeakedMine && m.Minutes == sim.Clock.GameMinutes))
                    {
                        blamed++;
                        Assert.IsTrue(sim.Secrets.All.Any(s => s.Owner == owner.Id && s.Exposed && s.PassedOnBy(memory.Who)), "blamed for nothing");
                    }
                };
                int known = 0;
                for (int i = 0; i < 60 * 1440 * 5; i++)
                {
                    sim.Tick(Frame);
                    foreach (var agent in sim.Agents)
                        if (agent.Reasons.Latest != null && heard.Add(agent.Reasons.Latest))
                            AssertKeepsQuiet(hidden, agent.Reasons.Latest.Text);
                    for (; known < sim.Secrets.All.Count; known++)
                    {
                        var secret = sim.Secrets.All[known];
                        Assert.AreEqual(1, sim.Secrets.All.Count(s => s.Owner == secret.Owner && !s.Exposed), "one hidden at a time");
                        if (secret.Source == null)
                            continue;
                        grown++;
                        CollectionAssert.Contains(Who(sim, secret.Owner).Memories.All, secret.Source, "it came from nowhere");
                        Assert.AreEqual(1, sim.Secrets.All.Count(s => s.Source == secret.Source));
                    }
                }
                foreach (var secret in sim.Secrets.All)
                {
                    passed += secret.Tellings.Count(t => t.From != secret.Owner);
                    Assert.IsFalse(secret.KnownBy(secret.Owner));
                    if (secret.About != "")
                        Assert.IsFalse(secret.KnownBy(secret.About));
                    for (int i = 0; i < secret.Tellings.Count; i++)
                    {
                        string from = secret.Tellings[i].From;
                        Assert.IsTrue(from == secret.Owner || secret.Tellings.Take(i).Any(t => t.To == from), "told by someone who did not know");
                    }
                }
            }
            Assert.Greater(admissions, 100);
            Assert.Greater(exposures, 40);
            Assert.Greater(passed, 20);
            Assert.Greater(blamed, 10);
            Assert.Greater(grown, 20);
            Assert.Greater(pressing, 100);
        }

        static string Diary(Simulation sim, int days, bool withSecrets = true)
        {
            var diary = new StringBuilder();
            sim.Secrets.BoothLine += (c, line, _) => diary.Append($"{sim.Clock.GameMinutes:R} {c.Agent.Id} in the booth: {line}\n");
            sim.Secrets.Whispered += (a, b, line) => diary.Append($"{sim.Clock.GameMinutes:R} {a.Id} to {b.Id}: {line}\n");
            for (int i = 0; i < 60 * 1440 * days; i++)
            {
                sim.Tick(Frame);
                if (i % 600 != 0)
                    continue;
                foreach (var agent in sim.Agents)
                {
                    diary.Append($"{agent.Name} {agent.Position.x:R} {agent.Position.y:R} {agent.State}");
                    foreach (var memory in agent.Memories.All)
                        diary.Append($"|{memory.Kind} {memory.Who} {memory.Object} {memory.Minutes:R} {memory.StrengthAt(sim.Clock.GameMinutes):R}");
                    foreach (var reason in agent.Reasons.Recent)
                        diary.Append($"|{reason.Minutes:R} {reason.Text}");
                    diary.Append('\n');
                }
            }
            if (!withSecrets)
                return diary.ToString();
            foreach (var secret in sim.Secrets.All)
                diary.Append($"{secret.Owner} {secret.Id} {sim.Secrets.Say(secret)} {secret.Minutes:R} {secret.Exposed} {secret.Admitted} " +
                    string.Join(",", secret.Tellings.Select(t => $"{t.From}>{t.To}@{t.Minutes:R}")) + "\n");
            foreach (var admission in sim.Secrets.Admissions)
                diary.Append($"{admission.Agent.Id} {admission.Minutes:R} {admission.Text}\n");
            return diary.ToString();
        }

        [Test]
        public void TheSameSeedReplaysSecretsAndAdmissionsExactly()
        {
            string first = Diary(Friends(99), 3);
            StringAssert.Contains("in the booth", first);
            StringAssert.Contains(">", first);
            StringAssert.Contains(" True ", first);
            Assert.AreEqual(first, Diary(Friends(99), 3));
            Assert.AreNotEqual(first, Diary(Friends(100), 3));
        }

        static SecretPool AtRate(string rate)
        {
            string json = Resources.Load<TextAsset>("Data/secrets").text;
            StringAssert.Contains("\"telling_rate\": 1.0", json, "the default everything was measured at");
            return SecretPool.FromJson(json.Replace("\"telling_rate\": 1.0", "\"telling_rate\": " + rate));
        }

        [Test]
        public void HavingASecretChangesNothingUntilItIsTold()
        {
            for (int seed = 1; seed <= 5; seed++)
            {
                string without = Diary(new Simulation(seed, secrets: SecretPool.FromJson("{}")), 2, withSecrets: false);
                string untold = Diary(new Simulation(seed, secrets: AtRate("0")), 2, withSecrets: false);
                Assert.AreEqual(without, untold, $"seed {seed}");
            }
        }

        [Test]
        public void TheRateTurnsExposuresDown()
        {
            int Exposures(string rate)
            {
                int count = 0;
                for (int seed = 1; seed <= 6; seed++)
                {
                    var sim = SecretStage.Five(seed, pool: AtRate(rate));
                    sim.Secrets.Exposed += secret =>
                    {
                        Assert.AreEqual(Secrets.ExposureCount, secret.Tellings.Count);
                        count++;
                    };
                    Run(sim, 1440f * 8f);
                }
                return count;
            }
            int full = Exposures("1.0"), quarter = Exposures("0.25");
            Assert.Greater(quarter, 0);
            Assert.Less(quarter, full / 2);
            Assert.AreEqual(0, Exposures("0"));
        }

        [Test]
        public void TheyStartWithTheTrustInTheDataAndNoAffinity()
        {
            var start = StartingTrust.Load();
            var sim = SecretStage.Five(1);
            foreach (var a in sim.Agents)
                foreach (var b in sim.Agents)
                {
                    if (a == b)
                        continue;
                    var feels = a.Relationships.With(b.Name);
                    Assert.Greater(feels.Trust, 0f, $"{a.Id} to {b.Id} is missing");
                    Assert.AreEqual(start.Between(a.Id, b.Id), feels.Trust);
                    Assert.AreEqual(0f, feels.Affinity);
                    Assert.AreEqual(0f, feels.Familiarity);
                }
            Assert.AreEqual(60f, start.Between("emma", "alice"));
            Assert.AreEqual(30f, start.Between("alice", "emma"), "it need not be mutual");
            Assert.AreEqual(0f, start.Between("alice", "nobody"));
        }
    }
}
