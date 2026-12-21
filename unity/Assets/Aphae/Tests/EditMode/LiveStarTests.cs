using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class LiveStarTests
    {
        static Episode Start(int seed)
        {
            var episode = EpisodeStage.New(seed);
            SaveStage.Listen(episode);
            episode.SkipOpening();
            return episode;
        }

        static Episode Reload(Episode episode) =>
            SaveStage.Load(SaveStage.Save(episode.Data.set, episode.Sim, episode)).Episode;

        static WitnessBeat Next(Episode episode)
        {
            int last = episode.LiveExchange?.Id ?? -1;
            EpisodeStage.Until(episode, () => (episode.LiveExchange?.Id ?? -1) > last, "another exchange");
            return episode.LiveExchange;
        }

        static string Legacy([CallerFilePath] string here = "") =>
            Path.Combine(Path.GetDirectoryName(here), "SampleSaves", "before-the-first.save");

        [Test]
        public void OlderEpisodesRecoverTheirEvidenceWithoutAStar()
        {
            var episode = SaveStage.Load(File.ReadAllBytes(Legacy())).Episode;
            Assert.IsNull(episode.Starred);
            var again = Reload(episode);
            foreach (var clip in episode.Footage.Where(c => c.kind != "intro"))
            {
                var beat = again.Sim.Witnesses.Find(clip.beatId);
                Assert.IsNotNull(beat);
                Assert.AreEqual(clip.line, beat.ObservedLine);
                Assert.AreEqual(clip.who, beat.Who);
            }
            Assert.AreEqual(episode.Sim.Secrets.All.Count(s => s.Exposed),
                again.Sim.Witnesses.Beats.Count(b => b.Kind == "reveal"));
        }

        // The .NET stand-in and Unity can move agents differently. Compare runs
        // within the same runtime, including a mid-day load with the tab visible.
        [TestCase(41)]
        [TestCase(42)]
        [TestCase(43)]
        public void UnmarkedDaysKeepTheirOriginalOffer(int seed)
        {
            var plain = EpisodeStage.Play(Start(seed), EpisodeChoice.Air);
            plain.StartCut();
            var episode = Start(seed);
            Next(episode);
            episode = Reload(episode);
            EpisodeStage.Play(episode, EpisodeChoice.Air);
            episode.StartCut();
            Assert.IsNull(episode.Starred);
            CollectionAssert.AreEqual(plain.Cut.footage.Select(c => c.id), episode.Cut.footage.Select(c => c.id));
            CollectionAssert.AreEqual(plain.Footage.Select(c => c.line), episode.Footage.Select(c => c.line));
            Assert.AreEqual(107520, episode.Steps);
            // The pre-feature offer common to both runtimes.
            if (seed == 41)
                CollectionAssert.AreEqual(new[] { 7, 16, 15, 19, 25, 26, 30, 37, 45 }, episode.Cut.footage.Select(c => c.id));
        }

        [TestCase(41, false)] // outside a full desk
        [TestCase(42, true)]  // already offered
        public void OneCopyAtTheDeskEvenAfterReload(int seed, bool ranked)
        {
            var plain = EpisodeStage.Play(Start(seed), EpisodeChoice.Air);
            plain.StartCut();
            var episode = Start(seed);
            var beat = Next(episode);
            Assert.AreEqual(ranked, plain.Cut.footage.Any(c => c.beatId == beat.Id));
            Assert.IsTrue(episode.TryStar(beat.Id));
            episode = Reload(episode);
            Assert.AreSame(episode.Sim.Witnesses.Find(beat.Id), episode.Starred);
            Assert.AreEqual(beat.ObservedLine, episode.Starred.ObservedLine);
            CollectionAssert.AreEqual(new[] { beat.Who, beat.Other }, episode.Starred.Witnesses);
            EpisodeStage.Play(episode, EpisodeChoice.Air);
            CollectionAssert.AreEqual(plain.Footage.Select(c => c.line), episode.Footage.Select(c => c.line));
            Assert.IsFalse(episode.TryStar(beat.Id, true));
            episode.StartCut();
            Assert.AreEqual(plain.Cut.footage.Count, episode.Cut.footage.Count);
            var moment = episode.Card.Moments.Single(m => m.Starred);
            Assert.AreEqual(beat.ObservedLine, moment.Line);
            episode.PickMoment(moment.Id);
            episode = Reload(episode);
            Assert.AreEqual(moment.Id, episode.Card.Moments.Single(m => m.Starred).Id);
            Assert.AreEqual(0, episode.Cut.PlaceOf(moment.Id));
            episode.LeaveCut();
            episode.StartCut();
            Assert.AreEqual(moment.Id, episode.Cut.footage.Single(c => c.beatId == beat.Id).id);
            foreach (var c in episode.Cut.footage.Where(c => c.id != moment.Id).Take(2))
                episode.PickMoment(c.id);
            episode.ShowCut();
            episode.KeepWatching();
            while (episode.RunNight(4096)) { }
            Assert.AreEqual(2, episode.Sim.Clock.Day);
            Assert.IsNull(episode.Starred);
            Assert.IsNull(episode.LiveExchange);
            Assert.IsFalse(episode.TryStar(beat.Id, true));
            var game = SaveStage.Load(SaveStage.Save(episode.Data.set, episode.Sim, episode));
            Assert.AreEqual(beat.ObservedLine, game.Sim.Witnesses.Find(beat.Id).ObservedLine);
        }

        [Test]
        public void RepeatingTheSameWordsDoesNotMergeTwoExchanges()
        {
            var episode = Start(41);
            var first = Next(episode);
            var second = Next(episode);
            Assert.AreEqual(first.ObservedLine, second.ObservedLine);
            Assert.AreNotEqual(first.Id, second.Id);
            Assert.AreNotEqual(first.Who, second.Who);
            Assert.IsFalse(episode.TryStar(first.Id));
            Assert.IsTrue(episode.TryStar(second.Id));
            var saved = Reload(episode);
            Assert.AreEqual(second.Who, saved.Starred.Who);
            Assert.AreEqual(first.Who, saved.Sim.Witnesses.Find(first.Id).Who);
            Assert.IsNull(saved.Sim.Witnesses.Find(-1));
            Assert.IsNull(saved.Sim.Witnesses.Find(saved.Sim.Witnesses.Beats.Count));
        }

        [Test]
        public void ReplaceNeedsConfirmationAndTheCurrentIdentity()
        {
            var episode = Start(42);
            Assert.IsFalse(episode.TryStar(-1));
            int first = Next(episode).Id;
            Assert.IsTrue(episode.TryStar(first));
            int next = Next(episode).Id;
            Assert.IsFalse(episode.TryStar(first, true));
            Assert.IsFalse(episode.TryStar(next));
            Assert.AreEqual(first, episode.Starred.Id);
            episode = Reload(episode);
            Assert.IsTrue(episode.TryStar(next, true));
            EpisodeStage.Play(episode, EpisodeChoice.Air);
            episode.StartCut();
            Assert.AreEqual(next, episode.Cut.Clip(episode.Card.Moments.Single(m => m.Starred).Id).beatId);
        }

        [Test]
        public void TheBoothIsPrivateUntilTheTapePlaysAndOnlyOneRevealSurvives()
        {
            var episode = Start(42);
            EpisodeStage.Until(episode, () => EpisodeStage.AtChoice(episode), "choice");
            Assert.IsFalse(episode.WasKnown);
            var booth = episode.Sim.Witnesses.Beats.Single(b => b.Kind == "confession" && b.ObservedLine == episode.Tape.Text);
            Assert.IsTrue(booth.Observed);
            Assert.IsNull(booth.PublicAt);
            CollectionAssert.AreEqual(new[] { episode.Owner.Id }, booth.Witnesses);
            episode = Reload(episode);
            Assert.IsNull(episode.Sim.Witnesses.Find(booth.Id).PublicAt);
            episode.Answer(0);
            episode = Reload(episode);
            Assert.AreEqual(episode.ChoiceMinutes, episode.Sim.Witnesses.Find(booth.Id).PublicAt);
            Assert.AreEqual(1, episode.Records.Count(r => r.Kind == RecordKind.Out));
            Assert.AreEqual(episode.ChoiceMinutes, episode.Sim.Witnesses.Beats.Single(b =>
                b.Kind == "reveal" && b.Who == booth.Who).Minutes);
        }

        [Test]
        public void NoWhisperBecomesAQuoteEvenAtPublicDisclosure()
        {
            var sim = EpisodeStage.Set(1);
            var owner = sim.Agents[0];
            var hidden = sim.Secrets.HiddenBy(owner);
            var text = sim.Secrets.Say(hidden);
            for (int i = 1; i <= Secrets.ExposureCount; i++)
            {
                Assert.IsTrue((bool)typeof(Secrets).GetMethod("Confide", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(sim.Secrets, new object[] { hidden, owner, sim.Agents[i], null }));
                sim = SaveStage.Load(SaveStage.Save("studio", sim)).Sim;
                owner = sim.Agents[0];
                hidden = sim.Secrets.All.Single(s => s.Owner == owner.Id);
                Assert.AreEqual(i == Secrets.ExposureCount ? 1 : 0, sim.Witnesses.Beats.Count(b => b.Kind == "reveal"));
                Assert.IsFalse(sim.Witnesses.Beats.Any(b => b.ObservedLine == text));
                foreach (var beat in sim.Witnesses.Beats.Where(b => b.Kind == "whisper"))
                {
                    Assert.IsFalse(beat.Observed);
                    Assert.IsNull(beat.PublicAt);
                    Assert.AreEqual("", beat.ObservedLine);
                    CollectionAssert.AreEqual(new[] { beat.Who, beat.Other }, beat.Witnesses);
                }
            }
            typeof(Secrets).GetMethod("Air", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(sim.Secrets, new object[] { hidden });
            Assert.AreEqual(1, sim.Witnesses.Beats.Count(b => b.Kind == "reveal"));
        }
    }
}
