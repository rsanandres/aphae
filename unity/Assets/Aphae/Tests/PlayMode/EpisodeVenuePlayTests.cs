using System;
using System.Collections;
using System.IO;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class EpisodeVenuePlayTests : EpisodeInPlay
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator Pictures()
        {
            string folder = Environment.GetEnvironmentVariable("APHAE_VENUE_SHOTS");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("Set APHAE_VENUE_SHOTS to take pictures");
            Directory.CreateDirectory(folder);
            yield return new WaitForSecondsRealtime(0.45f);
            yield return Shoot("title");
            _root.Episode.Begin();
            yield return Ready();
            yield return Shoot("opening");
            Episode.SkipOpening();
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Choice);
            Episode.Answer(2);
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            Episode.StartCut();
            yield return Ready();
            yield return Shoot("desk");

            IEnumerator Shoot(string name)
            {
                foreach (var size in new[] { new Vector2Int(1024, 768), new Vector2Int(1280, 720) })
                    yield return Take(Path.Combine(folder, $"{name}-{size.x}x{size.y}.png"), size);
            }
        }

        [UnityTest]
        public IEnumerator Locations()
        {
            string folder = Environment.GetEnvironmentVariable("APHAE_VENUE_SHOTS");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("Set APHAE_VENUE_SHOTS for location photographs");
            Directory.CreateDirectory(folder);
            _root.Loop.StartRun();
            yield return new WaitForSecondsRealtime(0.5f);
            foreach (var id in new[] { "studio", "velvet", "arcade", "pool", "story_room" })
            {
                _root.Sets.Activate(id);
                _root.ActiveSim.Clock.SetSpeed(0);
                _root.Hud.Canvas.enabled = false;
                yield return new WaitForSecondsRealtime(0.25f);
                yield return Take(Path.Combine(folder, id + ".png"), new Vector2Int(1024, 768));
            }
        }
    }
}
