using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Reflection;
using Aphae.Core;
using NUnit.Framework;
using static Aphae.Core.WitnessBoard;

namespace Aphae.Tests
{
    public class WitnessBoardTests
    {
        static WitnessBoard Read(Simulation sim) =>
            new WitnessBoard(sim.Witnesses, sim.Agents.Select(a => a.Id).ToArray());

        static Episode Reload(Episode episode) =>
            SaveStage.Load(SaveStage.Save(episode.Data.set, episode.Sim, episode)).Episode;

        [Test]
        public void PlantedRumourNeedsTheWrapToNameItsRecipient()
        {
            for (int seed = 1; seed < 60; seed++)
            {
                var day = EpisodeTests.Still(seed);
                day.SkipOpening();
                var sim = day.Sim;
                var a = sim.Agents[0];
                var b = sim.Agents[1];
                var deed = sim.Producer.Issue(ProducerMove.PlantRumour, a, b);
                Assert.IsEmpty(Read(sim).Links);
                if (deed.PassedTo == null)
                    continue;
                EpisodeTests.AtChoice(day);
                Assert.IsFalse(Read(sim).Links.Any(l => l.Moment.Kind == "rumour_pass"));
                EpisodeStage.Play(day, EpisodeChoice.Bury);
                var link = Read(sim).Links.Single(l => l.Moment.Kind == "rumour_pass");
                Assert.AreEqual(Tie.Told, link.Style);
                Assert.AreEqual(a.Id, link.Moment.Who);
                Assert.AreEqual(deed.PassedTo.Id, link.Moment.Other);
                Assert.AreEqual(b.Id, link.Moment.About);
                Assert.IsTrue(day.Card.Lines.Any(line => line.Text == link.Evidence));
                TestContext.WriteLine($"Seed {seed}, {link.Evidence}");
                day.StartCut();
                day = Reload(day);
                day.LeaveCut();
                day = Reload(day);
                Assert.AreEqual(1, day.Sim.Witnesses.Beats.Count(x => x.Kind == "rumour_pass"));
                Assert.AreEqual(link.Evidence, Read(day.Sim).Links.Single(l => l.Moment.Kind == "rumour_pass").Evidence);
                return;
            }
            Assert.Fail("No successful pass");
        }

        [Test]
        public void APassWithoutAVisibleNameIsStillUnknownAfterReload()
        {
            var day = EpisodeTests.Still(1);
            day.SkipOpening();
            var sim = day.Sim;
            var move = sim.Producer.Issue(ProducerMove.PlantRumour, sim.Agents[0], sim.Agents[1]);
            Assert.NotNull(move.PassedTo);
            day.Words.Shared.Single(e => e.key == "move_rumour_passed").say[0] =
                "{who} believed the rumour and passed it on.";
            EpisodeStage.Play(day, EpisodeChoice.Air);
            Assert.IsFalse(Reload(day).Sim.Witnesses.Beats.Any(b => b.Kind == "rumour_pass"));
        }

        [TestCase(ProducerOutcome.Refused)]
        [TestCase(ProducerOutcome.Backfired)]
        [TestCase(ProducerOutcome.Worked)]
        public void RumourWithoutANamedRecipientLeavesNoLink(ProducerOutcome outcome)
        {
            for (int seed = 1; seed <= 60; seed++)
            {
                var day = EpisodeTests.Still(seed);
                day.SkipOpening();
                var sim = day.Sim;
                var note = sim.Producer.Issue(ProducerMove.PlantRumour, sim.Agents[0], sim.Agents[1]);
                if (note.Outcome != outcome || note.PassedTo != null)
                    continue;
                EpisodeStage.Play(day, EpisodeChoice.Air);
                foreach (var state in new[] { day, Reload(day) })
                {
                    Assert.IsFalse(state.Sim.Witnesses.Beats.Any(b => b.Kind == "rumour_pass"));
                    Assert.IsFalse(Read(state.Sim).Links.Any(l => l.Style == Tie.Told));
                }
                return;
            }
            Assert.Fail($"Missing scenario for {outcome}");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OnlyANewAudibleOwnerHandoffGetsANamedLink(bool listened)
        {
            var day = EpisodeTests.Still(9);
            if (listened)
                SaveStage.Listen(day);
            EpisodeStage.Until(day, () => day.Tape != null, "a recording");
            var secret = day.Tape.Secret;
            var listener = EpisodeTests.Others(day).First(a => a.Id != secret.About);
            EpisodeTests.Confide(day, secret, listener);
            var duplicate = typeof(Secrets).GetMethod("Confide", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsFalse((bool)duplicate.Invoke(day.Sim.Secrets, new object[] { secret, day.Owner, listener, null }));

            foreach (var state in new[] { day, Reload(Reload(day)) })
            {
                var log = state.Sim.Witnesses;
                Assert.AreEqual(1, log.Beats.Count(b => b.Kind == "whisper"));
                Assert.AreEqual(listened ? 1 : 0, log.Beats.Count(b => b.Kind == "confide_told"));
                var links = Read(state.Sim).Links.Where(l => l.Style == Tie.Told).ToList();
                Assert.AreEqual(listened ? 1 : 0, links.Count);
                if (!listened)
                    continue;
                var beat = links.Single().Moment;
                Assert.IsNull(beat.PublicAt);
                Assert.AreEqual($"{CastNames.Of(day.Owner)} told {CastNames.Of(listener)}.", links.Single().Evidence);
                var clip = state.Footage.Single(c => c.kind == "confide");
                Assert.AreEqual(clip.beatId, beat.Id);
                Assert.AreEqual(clip.line, beat.ObservedLine);
            }
        }

        [Test]
        public void ReplayingTheOwnersRoomNoteDoesNotDuplicateItOrExposeAWhisper()
        {
            var day = EpisodeTests.Still(9);
            SaveStage.Listen(day);
            EpisodeStage.Until(day, () => day.Tape != null, "a recording");
            var listener = EpisodeTests.Others(day).First(a => a.Id != day.Tape.Secret.About);
            EpisodeTests.Confide(day, day.Tape.Secret, listener);
            var beat = Read(day.Sim).Links.Single(l => l.Style == Tie.Told).Moment;
            EpisodeStage.Play(day, EpisodeChoice.Air);
            day.StartCut();
            var scene = day.Footage.Single(c => c.beatId == beat.Id);
            if (!day.Cut.footage.Any(c => c.id == scene.id))
                day.Cut.footage.Add(scene);
            day.PickMoment(scene.id);
            foreach (var clip in day.Cut.footage.Where(c => c.id != scene.id).Take(2))
                day.PickMoment(clip.id);
            day.ShowCut();
            day.KeepWatching();
            day = Reload(day);
            Assert.IsNull(day.Sim.Witnesses.Find(beat.Id).PublicAt);
            while (day.RunNight(4096)) { }
            var sim = SaveStage.Load(SaveStage.Save(day.Data.set, day.Sim)).Sim;
            Assert.AreEqual(sim.Clock.GameMinutes, sim.Witnesses.Find(beat.Id).PublicAt);
            Assert.AreEqual(1, Read(sim).Links.Count(l => l.Moment.Id == beat.Id));
            Assert.IsTrue(sim.Witnesses.Beats.Where(b => b.Kind == "whisper").All(b =>
                !b.Observed && b.PublicAt == null));
        }

        static Episode LegacyDesk([CallerFilePath] string here = "") =>
            SaveStage.Load(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(here),
                "SampleSaves", "quiet-desk.bytes"))).Episode;

        [Test]
        public void OldFootageCannotTurnAnAttemptIntoANamedTransfer()
        {
            var day = LegacyDesk();
            Assert.IsTrue(day.Footage.Any(c => c.kind == "confide"));
            foreach (var state in new[] { day, Reload(day) })
            {
                Assert.IsFalse(Read(state.Sim).Links.Any(l => l.Moment.Kind == "confide" ||
                    l.Moment.Kind == "confide_told"));
                Assert.IsFalse(state.Sim.Witnesses.Beats.Any(b => b.Kind == "rumour_pass"));
            }
        }

        [Test]
        public void PrivateWhispersStayBlankEvenWhenTheSecretGetsOut()
        {
            var day = EpisodeTests.Still(17);
            day.SkipOpening();
            var secret = day.Sim.Secrets.All.First();
            foreach (var listener in day.Sim.Agents.Where(a => a.Id != secret.Owner).Take(Secrets.ExposureCount))
            {
                EpisodeTests.Confide(day, secret, listener);
                Assert.IsEmpty(Read(day.Sim).Links);
                Assert.AreEqual(secret.Exposed ? 1 : 0, Read(day.Sim).Revelations);
            }
            var loaded = Reload(Reload(day));
            Assert.AreEqual(1, Read(loaded.Sim).Revelations);
            Assert.IsEmpty(Read(loaded.Sim).Links);
            Assert.IsTrue(loaded.Sim.Witnesses.Beats.Where(x => x.Kind == "whisper").All(x => !x.Observed));
        }

        [Test]
        public void ReadingTheBoardCannotChangeTheSaveOrTheRestOfTheDay()
        {
            var day = EpisodeStage.New(42);
            SaveStage.Listen(day);
            day.SkipOpening();
            EpisodeStage.Until(day, () => day.LiveExchange != null, "a live line");
            var before = SaveStage.Save(day.Data.set, day.Sim, day);
            var control = SaveStage.Load(before).Episode;
            for (int i = 0; i < 3; i++)
                foreach (var link in Read(day.Sim).Links)
                    Assert.IsNotEmpty(link.Evidence);
            CollectionAssert.AreEqual(before, SaveStage.Save(day.Data.set, day.Sim, day));
            EpisodeStage.Play(control, EpisodeChoice.Air);
            EpisodeStage.Play(day, EpisodeChoice.Air);
            CollectionAssert.AreEqual(control.Footage.Select(x => (x.id, x.line, x.minutes)),
                day.Footage.Select(x => (x.id, x.line, x.minutes)));
            Assert.AreEqual(control.Steps, day.Steps);
        }

        [Test]
        public void OnlyPipsHeardDeclarationPointsToTheNamedPersonAcrossReloads()
        {
            var day = EpisodeTests.Still(7);
            day.SkipOpening();
            var pip = day.Sim.Agents.Single(a => a.Id == "clara");
            var boo = day.Sim.Agents.Single(a => a.Id == "alice");
            var words = EpisodeWords.Load(7).With("owner", boo);
            string line = Enumerable.Range(0, 60).Select(_ => words.Say(pip, "kind"))
                .First(l => l.Contains("crush on Boo"));

            void Remark(string text, string target, bool heard = true)
            {
                var clip = new FootageClip { kind = "side_kind", who = pip.Id, other = target, line = text };
                Record(day.Sim, clip, heard);
            }
            Remark("I love Boo more now! Is that allowed?", boo.Id);
            Remark(line, boo.Id, heard: false);
            Remark(line, "bob");
            Remark(line.Replace("Boo", "Pip"), pip.Id);
            day = Reload(day);
            Assert.IsEmpty(Read(day.Sim).Links);

            Remark(line, boo.Id);
            foreach (var state in new[] { day, Reload(day) })
            {
                var crush = Read(state.Sim).Links.Single();
                Assert.AreEqual(Tie.Crush, crush.Style);
                Assert.IsTrue(crush.Directed);
                Assert.AreEqual(pip.Id, crush.Moment.Who);
                Assert.AreEqual(boo.Id, crush.Moment.Other);
                Assert.AreEqual(line, crush.Evidence);
            }
        }

        // Feed the production recorder the same clips as the episode.
        static void Record(Simulation sim, FootageClip clip, bool heard) =>
            typeof(WitnessLog).GetMethod("Record", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(sim.Witnesses, new object[] { clip, heard });

        [Test]
        public void OnlyObservedPairsWithDirectEvidenceCount()
        {
            var sim = EpisodeTests.Still(3).Sim;
            var cast = sim.Agents;
            void Say(string kind, int a, int b, string line = "Hello", int about = -1, bool heard = true)
            {
                var clip = new FootageClip { kind = kind, who = cast[a].Id, other = cast[b].Id,
                    about = about < 0 ? "" : cast[about].Id, line = line };
                Record(sim, clip, heard);
            }
            Say("side_kind", 0, 1, "I like you.");
            Say("whisper", 0, 1);
            Say("rumour", 1, 0);
            Say("confide", 1, 0, "Can I tell you a thing?");
            Say("row", 0, 1, heard: false);
            Say("kind", 2, 2);
            Say("cold", 0, 1);
            Say("refusal", 0, 1);
            Say("thanks_false", 0, 1);
            Say("joke", 1, 0);
            Say("grumble", 0, 3, about: 4);
            Say("praise", 1, 2, about: 0);
            Assert.IsEmpty(Read(sim).Links);
            Say("kind", 0, 1);
            Say("kind", 1, 0, "Latest kind words.");
            Say("row", 2, 3);
            Say("side_kind", 3, 4, $"I have a crush on {CastNames.Of(cast[4])}! Is that allowed?");
            Say("told", 0, 3, "Never quote this", about: 4);
            Say("told", 3, 0, "Never quote this");
            Say("out", 3, 0, "Never quote this");
            var board = Read(sim);
            CollectionAssert.AreEqual(new[] { Tie.Told, Tie.Told, Tie.Crush, Tie.Rivals, Tie.Friends },
                board.Links.Select(l => l.Style));
            Assert.AreEqual(cast[3].Id, board.Links[1].Moment.Other);
            Assert.IsFalse(board.Links.Any(l => l.Evidence.Contains("Never quote")));
            Assert.AreEqual("Latest kind words.", board.Links.Last().Evidence);
            Assert.AreEqual(0, new WitnessBoard(sim.Witnesses, new[] { cast[4].Id }).Links.Count);
        }
    }
}
