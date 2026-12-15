using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>What keeps the day from going quiet after 11:00, and that free play knows nothing of it.</summary>
    public class EpisodePaceTests
    {
        static readonly FieldInfo PaceOf = typeof(Simulation).GetField("Pace", BindingFlags.Instance | BindingFlags.NonPublic);

        static EpisodePace Paced(Simulation sim, EpisodeData.Pace data = null)
        {
            var pace = (EpisodePace)typeof(EpisodePace).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single()
                .Invoke(new object[] { sim, data ?? EpisodeData.Load().pace });
            PaceOf.SetValue(sim, pace);
            return pace;
        }

        static string Say(EpisodePace pace, AgentSim speaker, AgentSim listener, bool first = true, string smallTalk = "Nice weather.", string kind = "neutral") =>
            (string)typeof(EpisodePace).GetMethod("Say", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pace, new object[] { speaker, listener, first, smallTalk, kind });

        static Simulation Still(int seed = 1)
        {
            var sim = EpisodeStage.Set(seed);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        static void Remembers(AgentSim who, MemoryKind kind, AgentSim about, float strength, Secret over = null) =>
            who.Memories.Add(new Memory(kind, about.Id, strength, 480f, over != null ? "" : "pouf", over));

        static void Tell(Simulation sim, AgentSim teller, AgentSim listener) =>
            Assert.IsTrue((bool)typeof(Secrets).GetMethod("Confide", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(sim.Secrets, new object[] { sim.Secrets.HiddenBy(teller) ?? sim.Secrets.All.Single(s => s.Owner == teller.Id), teller, listener, null }));

        // What nobody but the booth said before: the lines made out of memories.
        static bool IsNews(Simulation sim, string line) => SecretPool.Load().FromMemories.Any(m => sim.Agents.Any(a =>
            line.StartsWith(m.text.Replace("{who}", a.Personality.Name).Split('{')[0]) && line.EndsWith(m.text.Replace("{who}", a.Personality.Name).Split('}').Last())));

        [Test]
        public void FreePlayIsLeftAsItWas([Values("studio", "velvet")] string set, [Values(1, 2, 3)] int seed)
        {
            var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(set), seed);
            int decisions = 0;
            var brain = sim.Brain;
            sim.Brain = agent => { decisions++; return brain(agent); };
            var lines = new List<string>();
            sim.Conversations.LineSpoken += (_, __, ___, line, ____, _____) => lines.Add(line);
            while (sim.Clock.GameMinutes < EpisodeData.Minutes("22:00"))
                sim.Tick(1f / 60f);
            Assert.IsNull(PaceOf.GetValue(sim));
            Assert.LessOrEqual(decisions, sim.ThinkCount, "somebody decided out of turn");
            Assert.IsNotEmpty(lines);
            Assert.IsEmpty(lines.Where(line => IsNews(sim, line)), "the news is for episodes");
        }

        [Test]
        public void NobodyStrollsAgainSoSoonButAnythingElseStillCallsThemAway()
        {
            var left = new HashSet<string>();
            int strolls = 0, stood = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                var episode = EpisodeStage.New(seed);
                var sim = episode.Sim;
                float gap = episode.Data.pace.strollMinutes;
                var last = new Dictionary<AgentSim, float>();
                var wants = new HashSet<AgentSim>();
                bool paced = false;
                var brain = sim.Brain;
                sim.Brain = agent =>
                {
                    var decision = brain(agent);
                    if (decision.Action == ActionType.Wander && paced)
                        wants.Add(agent);
                    return decision;
                };
                sim.ActionStarted += (who, decision) =>
                {
                    if (last.TryGetValue(who, out float at) && sim.Clock.GameMinutes < at + gap)
                        left.Add(decision.Object?.Type == OfficeObject.ConfessionBooth ? "booth" : decision.Action == ActionType.TalkToAgent ? "chat" : "need");
                };
                EpisodeStage.Until(episode, () =>
                {
                    paced = PaceOf.GetValue(sim) != null;
                    foreach (var agent in wants)
                    {
                        if (agent.State != AgentState.Walking || agent.Action != ActionType.Wander)
                        {
                            stood++;
                            continue;
                        }
                        strolls++;
                        if (last.TryGetValue(agent, out float at))
                            Assert.GreaterOrEqual(sim.Clock.GameMinutes, at + gap - 0.1f, $"seed {seed}, {sim.Clock.TimeString}: {agent.Name} strolls again");
                        last[agent] = sim.Clock.GameMinutes;
                    }
                    wants.Clear();
                    return EpisodeStage.AtChoice(episode);
                }, "the choice");
            }
            Assert.Greater(strolls, 0);
            Assert.Greater(stood, 0, "nobody ever had to stand still");
            CollectionAssert.IsSupersetOf(left, new[] { "chat", "need", "booth" });
        }

        [Test]
        public void SomeoneWhoHasJustStrolledStillComesWhenCalled()
        {
            var sim = Still();
            Paced(sim);
            sim.Brain = _ => Decision.Wander.Because("Nothing pressing: stretching my legs");
            foreach (var agent in sim.Agents)
                foreach (var need in NeedTypes.Core)
                    agent.Needs.Set(need, 100f);
            while (sim.Clock.GameMinutes < EpisodeData.Minutes("08:09"))
                sim.Tick(1f / 60f);
            var standing = sim.Agents.Where(a => a.State == AgentState.Idle).Take(2).ToArray();
            Assert.AreEqual(2, standing.Length, "they should be standing by now");
            Assert.IsTrue(standing.All(a => a.Reasons.Latest.Text == "Nothing pressing"), standing[0].Reasons.Latest.Text);
            // An errand of the episode and a producer's call are both this.
            standing[0].Execute(Decision.TalkTo(standing[1]));
            Assert.AreEqual(AgentState.Walking, standing[0].State);
            standing[1].Execute(Decision.GoTo(sim.Office.Objects.First(o => o.Type == "coffee_machine")));
            Assert.AreEqual(AgentState.Walking, standing[1].State);
        }

        [Test]
        public void AnEpisodeHasItFromElevenUntilItLetsGo()
        {
            var episode = EpisodeStage.New(1);
            var sim = episode.Sim;
            bool news = false;
            float idle = 0f, since = 0f;
            sim.Conversations.LineSpoken += (_, __, ___, line, ____, _____) =>
            {
                if (!IsNews(sim, line))
                    return;
                news = true;
                Assert.IsNotNull(PaceOf.GetValue(sim), $"{sim.Clock.TimeString}: {line}");
            };
            sim.Clock.TimeTick += _ =>
            {
                // Counted from a little after eleven, so that everyone has had their first turn.
                bool stands = sim.Clock.GameMinutes > EpisodeData.Minutes("11:05") && sim.Agents.First().State == AgentState.Idle && sim.Agents.First().Reasons.Latest.Minutes < sim.Clock.GameMinutes - 1f;
                since = stands ? since + 1f : 0f;
                idle = UnityEngine.Mathf.Max(idle, since);
            };
            EpisodeStage.Until(episode, () => sim.Clock.GameMinutes >= EpisodeData.Minutes("10:59"), "eleven");
            Assert.IsNull(PaceOf.GetValue(sim), "the morning is as it was");
            EpisodeStage.Play(episode, EpisodeChoice.Air);
            Assert.IsTrue(news, "nothing that happened was ever talked about");
            Assert.Less(idle, 4f, "somebody stood about");
            episode.KeepWatching();
            Assert.IsNull(PaceOf.GetValue(sim), "free play goes on as free play");
        }

        [Test]
        public void TheTapeComesBeforeAMoveAndAMoveBeforeWhoTookWhichSeat()
        {
            var sim = Still();
            var pace = Paced(sim);
            AgentSim a = sim.Agents[0], b = sim.Agents[1], c = sim.Agents[2], d = sim.Agents[3];
            foreach (var to in new[] { b, c, d })
                Tell(sim, a, to);
            var secret = sim.Secrets.All.Single(s => s.Owner == a.Id);
            Assert.IsTrue(secret.Exposed);
            foreach (var old in b.Memories.All.ToList())
                b.Memories.Fade(float.MaxValue);
            Remembers(b, MemoryKind.SeatTaken, d, -4f);
            Remembers(b, MemoryKind.ProducerMadeUp, d, 3f);
            Remembers(b, MemoryKind.StoodByThem, a, 2f, secret);
            StringAssert.Contains($"stuck up for {a.Personality.Name}", Say(pace, b, c));
            StringAssert.Contains($"made up with {d.Personality.Name}", Say(pace, b, c));
            StringAssert.Contains($"forgiven {d.Personality.Name}. That pouf", Say(pace, b, c));
            Assert.AreEqual("Nice weather.", Say(pace, b, c), "everything has been told");
        }

        [Test]
        public void SomeThingsAreNotNews()
        {
            var sim = Still();
            AgentSim a = sim.Agents[0], b = sim.Agents[1], c = sim.Agents[2];
            string Told(System.Action remember, AgentSim to = null, bool first = true, string kind = "neutral")
            {
                foreach (var agent in sim.Agents)
                    agent.Memories.Fade(float.MaxValue);
                remember();
                return Say(Paced(sim), b, to ?? c, first, kind: kind);
            }
            Assert.AreNotEqual("Nice weather.", Told(() => Remembers(b, MemoryKind.SeatTaken, a, -4f)));
            Assert.AreEqual("Nice weather.", Told(() => Remembers(b, MemoryKind.SeatTaken, a, -4f), to: a), "not to their face");
            Assert.AreEqual("Nice weather.", Told(() => Remembers(b, MemoryKind.SeatTaken, a, -4f), first: false), "once a talk");
            Assert.AreEqual("Nice weather.", Told(() => Remembers(b, MemoryKind.SeatTaken, a, -4f), kind: "negative"), "not to someone they are being cold to");
            Assert.AreEqual("Nice weather.", Told(() => Remembers(b, MemoryKind.SeatTaken, a, -1f)), "hardly worth telling");
            // A secret that is still in: not a word of it, nor that there is one.
            Tell(sim, a, b);
            var secret = sim.Secrets.All.Single(s => s.Owner == a.Id);
            Assert.IsFalse(secret.Exposed);
            Assert.AreEqual("Nice weather.", Told(() => Remembers(b, MemoryKind.TrustedMe, a, 4f, secret)));
            StringAssert.Contains("straight question", Told(() => Remembers(b, MemoryKind.DodgedMe, a, -3f, secret)), "that they asked is their own business");
        }

        [Test]
        public void NoStoryIsToldTooOften()
        {
            var sim = Still();
            var pace = Paced(sim);
            var about = sim.Agents[4];
            int told = 0;
            foreach (var who in sim.Agents.Take(4))
            {
                Remembers(who, MemoryKind.TurnedDown, who == sim.Agents[0] ? sim.Agents[3] : about, -4f);
                told += Say(pace, who, sim.Agents.First(x => x != who && x != about && x != sim.Agents[3])) != "Nice weather." ? 1 : 0;
            }
            Assert.AreEqual(EpisodeData.Load().pace.newsTimes, told);
        }

        [Test]
        public void NobodyStopsSomeoneWhoHasToEat()
        {
            var sim = Still();
            AgentSim a = sim.Agents[0], b = sim.Agents[1];
            foreach (var far in sim.Agents.Skip(2))
                far.Position = new UnityEngine.Vector2(10000f, 10000f);
            b.Position = a.Position + new UnityEngine.Vector2(30f, 0f);
            int Chats()
            {
                int chats = 0;
                for (int i = 0; i < 200; i++)
                    chats += new HeuristicBrain(sim).Decide(a).Action == ActionType.TalkToAgent ? 1 : 0;
                return chats;
            }
            b.Needs.Set(NeedType.Hunger, 50f);
            Assert.Greater(Chats(), 20, "in free play they would");
            Paced(sim);
            Assert.AreEqual(0, Chats());
            b.Needs.Set(NeedType.Hunger, 90f);
            Assert.Greater(Chats(), 20, "there is time now");
            b.Needs.Set(NeedType.Social, 40f);
            Assert.Greater(Chats(), 20, "company is what they are short of");
        }
    }
}
