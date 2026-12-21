using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class LiveStarPlayTests : EpisodeInPlay
    {
        Transform Tab => _root.Hud.transform.Find("Live exchange");
        Button ButtonNamed(string name) => Tab.Find(name).GetComponent<Button>();

        IEnumerator Pictures(string state)
        {
            bool keep = Environment.GetEnvironmentVariable("APHAE_STAR_SHOTS") == "1";
            if (!keep && state != "live")
                yield break;
            foreach (var size in new[] { new Vector2Int(1024, 768), new Vector2Int(1280, 720) })
            {
                string path = keep ? $"{Application.dataPath}/../docs/screenshots/live-star/after-{state}-{size.x}x{size.y}.png"
                    : Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".png");
                try
                {
                    yield return Take(path, size);
                    if (state == "live")
                        CheckInk(path, size);
                }
                finally
                {
                    if (!keep)
                        File.Delete(path);
                }
            }
        }

        // A hierarchy check alone would miss a graphic that draws no pixels.
        static void CheckInk(string path, Vector2Int size)
        {
            var image = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(image.LoadImage(File.ReadAllBytes(path)));
                float scale = Mathf.Sqrt(size.x / Hud.ReferenceWidth * (size.y / Hud.ReferenceHeight));
                int dark = 0, gold = 0;
                // The 20 x 20 pencil mark at the left of the yellow action button.
                for (int y = 16; y < 36; y++)
                    for (int x = 215; x < 235; x++)
                    {
                        var pixel = image.GetPixel((int)(x * scale), (int)(y * scale));
                        if (pixel.r < 0.4f) dark++;
                        if (pixel.r > 0.8f && pixel.g > 0.55f) gold++;
                    }
                Assert.Greater(dark, 40, $"Missing star at {size}");
                Assert.Greater(gold, 80, $"Missing button behind the star at {size}");
            }
            finally
            {
                UnityEngine.Object.Destroy(image);
            }
        }

        void CheckButton()
        {
            var label = ButtonNamed("Star for desk").GetComponentInChildren<TMP_Text>();
            label.ForceMeshUpdate();
            Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, label.text);
            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height, label.text);
        }

        [UnityTest]
        public IEnumerator MarkAnExchange()
        {
            typeof(GameRoot).GetProperty("RunSeed").SetValue(_root, 42);
            _root.Episode.Begin();
            Episode.SkipOpening();
            RunTo(() => Episode.Card == null && Episode.Footage.Any(c => c.kind == "kind" || c.kind == "row" || c.kind == "joke"));
            Episode.Sim.Clock.SetSpeed(0);
            yield return new WaitForSecondsRealtime(1f);
            Assert.IsTrue(Tab.gameObject.activeInHierarchy);
            yield return Pictures("live");
            CheckButton();
            var first = Episode.LiveExchange;
            yield return Tap(Key.J);
            Assert.AreSame(first, Episode.Starred);
            yield return Pictures("starred");
            CheckButton();
            RunTo(() => Episode.LiveExchange != null && Episode.LiveExchange != first);
            yield return null;
            yield return null;
            var second = Episode.LiveExchange;
            CheckButton();
            Press(ButtonNamed("Star for desk"));
            yield return null;
            Assert.IsTrue(ButtonNamed("N   Keep old").gameObject.activeInHierarchy);
            Assert.AreSame(first, Episode.Starred);
            yield return Pictures("replace");
            foreach (var label in Tab.GetComponentsInChildren<TMP_Text>())
                Assert.IsFalse(label.isTextOverflowing, label.text);
            yield return Tap(Key.N);
            Assert.AreSame(first, Episode.Starred);
            yield return Tap(Key.J);
            Press(ButtonNamed("Y   Replace"));
            Assert.AreSame(second, Episode.Starred);
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            Episode.StartCut();
            yield return Ready();
            Assert.IsFalse(Tab.gameObject.activeInHierarchy);
            yield return Pictures("desk");
            var marked = Episode.Card.Moments.Single(m => m.Starred);
            Assert.AreEqual(second.ObservedLine, marked.Line);
            Assert.AreEqual(1, Cards.GetComponentsInChildren<PencilStar>().Length);
            yield return CheckLayout();
            Episode.PickMoment(marked.Id);
            yield return CheckLayout();
        }
    }
}
