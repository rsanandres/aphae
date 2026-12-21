using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class WeekPlayTests : EpisodeInPlay
    {
        IEnumerator Photo(string scene)
        {
            string folder = Environment.GetEnvironmentVariable("APHAE_WEEK_SHOTS");
            if (string.IsNullOrEmpty(folder)) yield break;
            Directory.CreateDirectory(folder);
            yield return new WaitForSecondsRealtime(0.5f);
            foreach (int width in new[] { 1024, 1280 })
            {
                int height = width == 1024 ? 768 : 720;
                yield return Take(Path.Combine(folder, $"{scene}-{width}x{height}.png"), new Vector2Int(width, height));
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator FromTitleToScreening()
        {
            yield return null;
            yield return Photo("title");
            Press(_root.Shell.EpisodeButton);
            yield return Ready();
            yield return Photo("opening");
            Episode.SkipOpening();
            Episode.Sim.Clock.SetSpeed(0);
            _root.Sets.PreviewLook("Night");
            yield return Photo("night-room");
            _root.Sets.PreviewLook("Noir");
            yield return Photo("noir-room");
            _root.Sets.PreviewLook("Night");
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Choice || Episode.Card?.Kind == EpisodeCardKind.Wrap);
            if (Episode.Card.Kind == EpisodeCardKind.Choice) Episode.Answer(2);
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            Episode.StartCut();
            foreach (var clip in Episode.Cut.footage.Take(3)) Episode.PickMoment(clip.id);
            yield return Ready();
            yield return Photo("desk");
            Press(Cards.Buttons[0]);
            yield return Ready();
            yield return Photo("grades");
            Press(Cards.Buttons[2]);
            while (Episode.Phase == EpisodePhase.Night) yield return null;
            yield return Photo("morning-2");
        }
    }
}
