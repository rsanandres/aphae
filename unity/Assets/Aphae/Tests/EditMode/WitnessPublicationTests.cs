using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class WitnessPublicationTests
    {
        static Episode Reload(Episode episode) =>
            SaveStage.Load(SaveStage.Save(episode.Data.set, episode.Sim, episode)).Episode;

        // Saved at this desk by 4dee837, before the witness fields existed.
        static Episode QuietDesk(bool legacy, bool skip = true, [CallerFilePath] string here = "")
        {
            if (legacy)
                return SaveStage.Load(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(here), "SampleSaves", "quiet-desk.bytes"))).Episode;
            var episode = EpisodeTests.Still(41);
            if (skip)
                episode.SkipOpening();
            EpisodeStage.Play(episode, EpisodeChoice.Bury);
            episode.StartCut();
            return episode;
        }

        static Simulation Screen(Episode episode, FootageClip first)
        {
            episode.PickMoment(first.id);
            foreach (var clip in episode.Cut.footage.Where(c => c != first && c.secret == "").Take(2))
                episode.PickMoment(clip.id);
            episode.ShowCut();
            episode.KeepWatching();
            episode = Reload(episode);
            Assert.AreEqual(EpisodePhase.Night, episode.Phase);
            while (episode.RunNight(4096)) { }
            return SaveStage.Load(SaveStage.Save(episode.Data.set, episode.Sim)).Sim;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AnUnseenIntroCanBeScreenedWithoutClaimingThePlayerHeardIt(bool legacy)
        {
            var episode = QuietDesk(legacy);
            var intro = episode.Cut.footage.First(c => c.kind == "intro");
            int id = intro.beatId;
            Assert.GreaterOrEqual(id, 0);
            episode = Reload(Reload(episode));
            episode.LeaveCut();
            episode.StartCut();
            intro = episode.Cut.Clip(intro.id);
            Assert.AreEqual(id, intro.beatId);
            Assert.AreEqual(intro.line, episode.Card.Moments.Single(m => m.Id == intro.id).Line);
            var beat = episode.Sim.Witnesses.Find(id);
            Assert.IsFalse(beat.Observed);
            Assert.IsNull(beat.PublicAt);
            var sim = Screen(episode, intro);
            var screened = sim.Witnesses.Find(id);
            Assert.AreEqual(sim.Clock.GameMinutes, screened.PublicAt);
            Assert.IsFalse(screened.Observed);
            Assert.AreEqual("", screened.ObservedLine);
            Assert.AreEqual(1, sim.Witnesses.Beats.Count(b => b.Kind == "intro" && b.Who == intro.who));
        }

        [Test]
        public void SkippingChangesOnlyTheObservedIntroText()
        {
            var seen = QuietDesk(false, skip: false);
            var skipped = QuietDesk(false);
            CollectionAssert.AreEqual(seen.Footage.Select(c => (c.id, c.beatId, c.line)), skipped.Footage.Select(c => (c.id, c.beatId, c.line)));
            CollectionAssert.AreEqual(seen.Cut.footage.Select(c => c.id), skipped.Cut.footage.Select(c => c.id));
            Assert.AreEqual(seen.Steps, skipped.Steps);
            foreach (var intro in seen.Footage.Where(c => c.kind == "intro"))
            {
                Assert.AreEqual(intro.line, seen.Sim.Witnesses.Find(intro.beatId).ObservedLine);
                Assert.IsNull(seen.Sim.Witnesses.Find(intro.beatId).PublicAt);
                Assert.IsFalse(skipped.Sim.Witnesses.Find(intro.beatId).Observed);
            }
        }

        // Supply the clip to the same recorder as a live event. Keep the real
        // tape, cast, clock, private secret and screening machinery from the desk.
        static FootageClip Record(Episode episode, string kind, bool pair, string about = "")
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var recorder = typeof(Episode).GetProperty("Recorder", flags).GetValue(episode);
            var other = pair ? EpisodeTests.Others(episode)[0] : null;
            recorder.GetType().GetMethod("Add", flags).Invoke(recorder, new object[] {
                kind, episode.Sim.Clock.GameMinutes, episode.Owner, other, "I wanted to say something.", about, null, -1 });
            return episode.Footage.Last();
        }

        [TestCase("owns_up", true)]
        [TestCase("confront", true)]
        [TestCase("thanks", true)]
        [TestCase("thanks_false", true)]
        [TestCase("answer_air", false)]
        [TestCase("answer_warn", false)]
        [TestCase("answer_bury", false)]
        [TestCase("rumour", false)]
        [TestCase("refusal", false)]
        [TestCase("last_word_up", false)]
        [TestCase("last_word_same", false)]
        [TestCase("last_word_down", false)]
        public void OnlyTheScreenedLineIsPublished(string kind, bool pair)
        {
            var episode = QuietDesk(true);
            Assert.IsFalse(episode.Tape.Secret.Exposed);
            var clip = Record(episode, kind, pair);
            var unused = Record(episode, kind, pair);
            if (pair)
                Assert.AreEqual(episode.Tape.Secret.Id, clip.secret);
            episode.Cut.footage.Add(clip);
            episode = Reload(episode);
            var beat = episode.Sim.Witnesses.Find(clip.beatId);
            Assert.AreEqual(clip.line, beat.ObservedLine);
            Assert.IsNull(beat.PublicAt);
            CollectionAssert.AreEqual(pair ? new[] { clip.who, clip.other } : new[] { clip.who }, beat.Witnesses);
            var sim = Screen(episode, episode.Cut.Clip(clip.id));
            Assert.AreEqual(sim.Clock.GameMinutes, sim.Witnesses.Find(beat.Id).PublicAt);
            Assert.IsNull(sim.Witnesses.Find(unused.beatId).PublicAt);
            Assert.IsTrue(sim.Witnesses.Beats.Where(b => b.Kind == "whisper").All(b =>
                !b.Observed && b.PublicAt == null && b.About == ""));
            if (pair)
            {
                Assert.AreEqual(1, sim.Witnesses.Beats.Count(b => b.Kind == "reveal" && b.Who == clip.owner));
                Assert.IsNull(sim.Witnesses.Beats.Single(b => b.Kind == "confession" && b.Who == clip.owner).PublicAt);
            }
        }

        [Test]
        public void AnOvernightRevealAndTheMorningScreeningPublishDifferentThingsOnce()
        {
            var episode = QuietDesk(true);
            var scene = episode.Cut.footage.Single(c => c.kind == "thanks");
            episode.PickMoment(scene.id);
            foreach (var clip in episode.Cut.footage.Where(c => c.secret == "").Take(2))
                episode.PickMoment(clip.id);
            episode.ShowCut();
            episode.KeepWatching();
            Assert.AreEqual(1, episode.Cut.letsOut.Count);
            var secret = episode.Tape.Secret;
            foreach (var listener in EpisodeTests.Others(episode))
                if (!secret.Exposed && !secret.KnownBy(listener.Id) && listener.Id != secret.About)
                    EpisodeTests.Confide(episode, secret, listener);
            Assert.IsTrue(secret.Exposed);
            float leaked = episode.Sim.Clock.GameMinutes;
            episode = Reload(episode);
            Assert.IsNull(episode.Sim.Witnesses.Find(scene.beatId).PublicAt);
            while (episode.RunNight(4096)) { }
            var log = episode.Sim.Witnesses;
            Assert.AreEqual(leaked, log.Beats.Single(b => b.Kind == "reveal" && b.Who == secret.Owner).PublicAt);
            Assert.AreEqual(episode.Sim.Clock.GameMinutes, log.Find(scene.beatId).PublicAt);
            Assert.IsTrue(log.Beats.Where(b => b.Kind == "whisper").All(b => b.PublicAt == null && !b.Observed));
        }

        [Test]
        public void AThirdPersonIsNotAWitnessAndRoomRemarksKeepTheirFirstPublicTime()
        {
            var episode = QuietDesk(true);
            var about = EpisodeTests.Others(episode)[1].Id;
            var gossip = Record(episode, "praise", true, about);
            var remark = Record(episode, "side_kind", true);
            episode.Cut.footage.Add(remark);
            var sim = Screen(episode, remark);
            var beat = sim.Witnesses.Find(gossip.beatId);
            Assert.AreEqual(about, beat.About);
            CollectionAssert.DoesNotContain(beat.Witnesses, about);
            Assert.IsNull(beat.PublicAt);
            Assert.AreEqual(remark.minutes, sim.Witnesses.Find(remark.beatId).PublicAt);
        }
    }
}
