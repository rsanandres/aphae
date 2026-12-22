using System;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class WeekTests
    {
        static Episode Open(int seed, string venue)
        {
            var e = new Episode(EpisodeStage.Set(seed, venue));
            SaveStage.Listen(e);
            e.SkipOpening();
            return e;
        }

        static Episode Reload(Episode e) =>
            SaveStage.Load(SaveStage.Save(e.Sim.SetId, e.Sim, e)).Episode;

        static Episode Screen(Episode e, EpisodeChoice choice, bool reload = false)
        {
            int day = e.Sim.Clock.Day;
            EpisodeStage.Play(e, choice);
            e.StartCut();
            foreach (var clip in e.Cut.footage.Take(3)) e.PickMoment(clip.id);
            e.ShowCut();
            Assert.AreEqual(day - 1, e.Week.Count);
            e.StartCut();
            e.SwapMoments(1);
            e.ShowCut();
            int[] ids = Enumerable.Range(0, 3).Select(i => e.Cut.At(i).beatId).ToArray();
            e.BroadcastCut();
            e.RunNight(1000);
            if (reload) e = Reload(e);
            Assert.IsFalse(e.RunNight(80000));
            Assert.AreEqual(day, e.Week.Count);
            Assert.AreEqual(EpisodeCardKind.LastTime, e.Card.Kind);
            var log = e.Sim.Witnesses;
            var last = e.Week.Last();
            CollectionAssert.AreEqual(ids, Enumerable.Range(0, 3).Select(i => last.At(log, i).Id));
            Assert.AreEqual(ids[2], e.Reply().beat.Id);
            Assert.IsNotEmpty(e.Reply().line);
            Assert.AreEqual(e.Sim.SetId, last.Venue);
            Assert.AreEqual(e.Cut.grades.Single(g => g.audience == "blankets").letter, last.Blankets);
            Assert.AreEqual(e.Cut.grades.Single(g => g.audience == "keyholes").letter, last.Keyholes);
            foreach (var b in log.Beats.Where(b => b.Kind == "whisper"))
            {
                Assert.IsFalse(b.Observed);
                Assert.IsNull(b.PublicAt);
            }
            e.ShowWeek();
            return e;
        }

        static Episode Move(Episode e, string venue)
        {
            var next = e.NextDay(PlayableSetDefinition.Load(venue));
            Assert.IsNull(next.Starred);
            Assert.AreEqual(e.Sim.Clock.Day, next.Sim.Clock.Day);
            Assert.AreEqual("08:00", next.Sim.Clock.TimeString);
            SaveStage.Listen(next);
            return next;
        }

        [Test]
        public void AiringFromTheDeskLocksTheRequestsAndTheCostBeforeMorning()
        {
            var e = Open(3, "studio");
            EpisodeStage.Play(e, EpisodeChoice.Warn);
            e.StartCut();
            var cut = e.Cut;
            FootageClip Asked(string audience) => cut.footage.First(c =>
                e.CutRules.Of(c.kind).tag == CutScreening.Request(e.CutRules, cut, audience));
            var first = Asked("keyholes");
            var last = Asked("blankets");
            e.PickMoment(first.id);
            e.PickMoment(cut.footage.First(c => c != first && c != last && e.PrivateClip(c)).id);
            e.PickMoment(last.id);
            Assert.IsEmpty(cut.grades);
            var hurt = e.TrustCosts().Select(m => m.who).ToArray();
            Assert.IsNotEmpty(hurt);
            var cards = new System.Collections.Generic.List<EpisodeCardKind>();
            e.CardChanged += () => cards.Add(e.Card.Kind);
            e.BroadcastCut();
            CollectionAssert.AreEqual(new[] { EpisodeCardKind.Night }, cards);
            Assert.AreEqual(1, cut.grades.SelectMany(g => g.reasons).Count(r => r.what == "scoop"));
            foreach (var grade in cut.grades)
                Assert.AreEqual(Asked(grade.audience).id, grade.reasons.Single(r => r.what == "request").clip);
            var copy = Reload(e);
            CollectionAssert.AreEqual(hurt, copy.TrustCosts().Select(m => m.who));
            Assert.IsNotEmpty(copy.Objection(copy.TrustCosts().First()));
            copy.RunNight(80000);
            Assert.AreEqual(1, copy.Week.Count);
            Assert.AreEqual("08:00", Move(copy, "velvet").Sim.Clock.TimeString);
        }

        [Test]
        public void DayTwoContinueAndUninterruptedReachTheSameVerdict()
        {
            var two = Move(Screen(Open(3, "studio"), EpisodeChoice.Warn), "velvet");
            EpisodeStage.Until(two, () => two.LiveExchange != null || EpisodeStage.AtChoice(two), "a live moment");
            Assert.IsTrue(two.TryStar(two.LiveExchange.Id));
            var continued = Reload(two);
            Episode Finish(Episode e) => Screen(Move(Screen(e, EpisodeChoice.Air), "pool"), EpisodeChoice.Bury);
            var straight = Finish(two);
            var loaded = Finish(continued);
            StateOf.AreSame(straight, loaded, "day 3");
            Assert.IsNull(loaded.NextDay(PlayableSetDefinition.Load("studio")));
        }

        [Test]
        public void MoveKeepsTheCastAndEvidenceIncludingPrivateBeats()
        {
            var e = Screen(Open(1, "studio"), EpisodeChoice.Air, true);
            var again = Reload(Reload(e));
            var next = Move(again, "arcade");
            var log = next.Sim.Witnesses;
            Assert.IsTrue(log.Beats.Any(b => b.Kind == "whisper"));
            Assert.IsTrue(log.Beats.Any(b => b.Kind == "reveal"));
            StateOf.AreSame(e.Sim.Witnesses, again.Sim.Witnesses, "two reloads");
            foreach (var beat in e.Sim.Witnesses.Beats)
                StateOf.AreSame(beat, log.Find(beat.Id), "public time and original participants");
            StateOf.AreSame(e.Week[0], next.Week[0], "broadcast order");
            CollectionAssert.AreEqual(e.Sim.Secrets.All.Select(s => s.Id), next.Sim.Secrets.All.Select(s => s.Id));
            foreach (var a in e.Sim.Agents)
            {
                var b = next.Sim.Agents.Single(person => person.Id == a.Id);
                Assert.AreEqual(e.Desk.TrustOf(a), next.TrustAtStart(b));
                StateOf.AreSame(a.Memories, b.Memories, a.Id);
                StateOf.AreSame(a.Relationships, b.Relationships, a.Id);
                Assert.AreEqual(e.Sim.Secrets.HiddenBy(a)?.Id, next.Sim.Secrets.HiddenBy(b)?.Id);
            }
        }

        [Test]
        public void OnlyTheFinalCutSpeaksEvenWhenTheDraftAndTapeChange()
        {
            var e = Open(11, "studio");
            EpisodeStage.Play(e, EpisodeChoice.Air);
            e.StartCut();
            var offered = e.Cut.footage;
            var ending = offered.First(c => c.who != offered[2].who);
            var common = offered.Where(c => c != ending && c != offered[2]).Take(2).ToArray();
            foreach (var clip in common) e.PickMoment(clip.id);
            e.PickMoment(offered[2].id);
            e.ShowCut();
            Assert.IsNull(e.Reply().beat);
            e.StartCut();
            e.PickMoment(offered[2].id);
            e.PickMoment(ending.id);
            e.ShowCut();
            e.BroadcastCut();
            e.BroadcastCut();
            Assert.IsEmpty(e.Week);
            Assert.IsFalse(e.RunNight(80000));
            Assert.AreEqual(1, e.Week.Count);
            var reply = e.Reply();
            Assert.AreEqual(ending.who, reply.beat.Who);
            var copy = Reload(e);
            // Only the published ids and witness log may be read, even if
            // transient footage disagrees with the actual screening.
            copy.Cut.At(2).line = "a private whisper";
            copy.Cut.At(2).who = "nobody";
            copy.Cut.At(2).kind = "whisper";
            Assert.AreEqual(reply.beat.Id, copy.Reply().beat.Id);
            Assert.AreEqual(reply.beat.Who, copy.Reply().beat.Who);
            Assert.AreEqual(reply.line, copy.Reply().line);
            copy.ShowWeek();
            var next = Move(copy, "studio");
            Assert.AreEqual(reply.beat.Id, next.Reply().beat.Id);
            Assert.AreEqual(reply.line, next.Reply().line);
            var log = Reload(next).Sim.Witnesses;
            Assert.AreEqual(e.Sim.Witnesses.Beats.Count(b => b.Kind == "reveal"),
                log.Beats.Count(b => b.Kind == "reveal"));
            Assert.IsTrue(log.Beats.Where(b => b.Kind == "whisper").All(b => !b.Observed && b.PublicAt == null));
        }

        [Test]
        public void RefusalSurvivesTheMoveAndContinueWithoutAnotherChargeOrPrivateEvidence()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var e = Open(seed, "studio");
                var who = e.Sim.Agents[0];
                var desk = e.Sim.Producer;
                if (desk.CallToBooth(who, BoothQuestion.Bluff).Outcome != ProducerOutcome.Waiting) continue;
                EpisodeStage.Until(e, () => desk.Notes.Last().Outcome != ProducerOutcome.Waiting, "booth response");
                if (desk.Notes.Last().Outcome != ProducerOutcome.Refused) continue;
                Assert.IsTrue(who.Memories.All.Any(m => m.Kind == MemoryKind.ProducerRefused));
                var aired = Screen(Reload(e), EpisodeChoice.Air, true);
                float trust = aired.Desk.TrustOf(aired.Sim.Agents.Single(a => a.Id == who.Id));
                var tomorrow = Reload(Reload(Move(aired, "story_room")));
                var person = tomorrow.Sim.Agents.Single(a => a.Id == who.Id);
                Assert.AreEqual(trust, tomorrow.Desk.TrustOf(person));
                Assert.AreEqual(2, tomorrow.Desk.MovesLeft);
                Assert.IsEmpty(tomorrow.Desk.Deeds);
                Assert.AreEqual(1, person.Memories.All.Count(m => m.Kind == MemoryKind.ProducerRefused));
                var sim = tomorrow.Sim;
                Assert.IsTrue(sim.Witnesses.Beats.Any(b => b.Kind == "whisper"));
                foreach (var a in sim.Agents)
                    foreach (var question in new[] { BoothQuestion.Ask, BoothQuestion.Press })
                        foreach (var beat in sim.Producer.EvidenceFor(a, question))
                        {
                            Assert.IsTrue(beat.Observed);
                            Assert.AreSame(beat, sim.Witnesses.Find(beat.Id));
                            CollectionAssert.DoesNotContain(new[] { "whisper", "confession", "reveal", "told", "confide" }, beat.Kind);
                        }
                return;
            }
            Assert.Fail("No refusal in seeds 1 to 20");
        }

        [Test, Explicit("Three days through each rotation of the venues")]
        public void ThreeDaySoak()
        {
            int complete = 0, stuck = 0, choices = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var venues = Enumerable.Range(0, 3).Select(i => SaveStage.Sets[(seed - 1 + i) % 5]).ToArray();
                try
                {
                    var e = Open(seed, venues[0]);
                    for (int i = 0; i < 3; i++)
                    {
                        if (i > 0) e = Move(e, venues[i]);
                        e = Screen(e, (EpisodeChoice)(1 + (seed + i) % 3));
                        if (e.Choice != EpisodeChoice.None) choices++;
                    }
                    complete++;
                }
                catch (Exception error)
                {
                    stuck++;
                    TestContext.WriteLine(error.ToString());
                }
                TestContext.WriteLine($"Seed {seed} {string.Join(" / ", venues)} completed {complete} stuck {stuck} choices {choices}");
            }
            Assert.AreEqual(0, stuck);
        }
    }
}
