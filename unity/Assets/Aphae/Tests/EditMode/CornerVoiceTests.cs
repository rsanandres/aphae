using Aphae.Game;
using NUnit.Framework;
using System.Threading;

namespace Aphae.Tests
{
    public class CornerVoiceTests
    {
        [Test]
        public void SameWordsAndSpeakerRepeat()
        {
            var samples = CornerVoice.Render(0,"Oh, hi.");
            Assert.IsNotEmpty(samples);
            CollectionAssert.AreEqual(samples,CornerVoice.Render(0,"Oh, hi."));
            CollectionAssert.AreNotEqual(samples,CornerVoice.Render(1,"Oh, hi."));
            Assert.IsEmpty(CornerVoice.Render(0,""));
            CollectionAssert.AreEqual(CornerVoice.Render(0,"I'm at the cafe."),
                                      CornerVoice.Render(0,"I’m at the café."));
        }

        [Test]
        public void OnlyRequestedLinesPlayOnceAndCanBeInterrupted()
        {
            var speech = new CornerSpeech();
            speech.Enable(true);
            Assert.AreEqual(0,speech.Present("A conversation",out _));
            speech.Start(0,"Hi!");
            short[] samples = null;
            Assert.IsTrue(SpinWait.SpinUntil(() => speech.Present("Hi!",out samples) == 2,5000));
            Assert.IsNotEmpty(samples);
            Assert.AreEqual(0,speech.Present("Hi!",out _));
            speech.Start(1,"Wait!");
            Assert.IsTrue(SpinWait.SpinUntil(() =>
            {
                byte action = speech.Present("Wait!",out samples);
                Assert.AreNotEqual(1,action);
                return action == 2;
            },5000));
            Assert.IsNotEmpty(samples);
            Assert.AreEqual(0,speech.Present("Wait!",out _));
            speech.Start(1,"Wait!");
            Assert.AreEqual(1,speech.Present("Another caption",out _));
            Assert.AreEqual(0,speech.Present("Wait!",out _));
            speech.Start(2,"Hello!");
            speech.Enable(false);
            Assert.AreEqual(1,speech.Present("Hello!",out _));
            speech.Start(3,"Hey!");
            Assert.AreEqual(0,speech.Present("Hey!",out _));
            speech.Enable(true);
            Assert.AreEqual(0,speech.Present("Hey!",out _));
        }
    }
}
