using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    public class ShellTests
    {
        [Test]
        public void TheLoopDrivesWhichScreenShows()
        {
            // The shell needs a whole game root; this test exercises the loop it reads.
            var loop = new GameLoop();
            Assert.AreEqual(RunState.Title, loop.State);
            loop.StartRun();
            Assert.IsTrue(loop.IsPlaying);
            loop.Pause();
            Assert.AreEqual(RunState.Paused, loop.State);
            loop.StartRun();
            Assert.AreEqual(RunState.Paused, loop.State, "starting a run only works from the title");
            loop.Resume();
            Assert.IsTrue(loop.IsPlaying);
        }

        [Test]
        public void HudTextIsTheStockFontDeliberatelySpaced()
        {
            var root = new GameObject("Canvas", typeof(RectTransform));
            try
            {
                var label = UiKit.MakeText("Label", root.transform, "Aphae", 10f, Palette.UiText, TMPro.TextAlignmentOptions.Center);
                Assert.Greater(label.characterSpacing, 0f);
                Assert.AreEqual(Palette.UiText, label.color);
                Assert.IsFalse(label.raycastTarget);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
