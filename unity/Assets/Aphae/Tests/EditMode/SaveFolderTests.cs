using Aphae.Game;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>Only a game the player started may use the player's save.</summary>
    public class SaveFolderTests
    {
        const string Own = "/own", Temporary = "/tmp/t", Library = "/project/Library";

        static string For(bool editor, params string[] args) => SaveFolder.For(args, editor, Own, Temporary, Library);

        [Test]
        public void OnlyAnOrdinaryStartUsesThePlayersFolder()
        {
            Assert.AreEqual(Own, For(false, "Aphae"));
            Assert.AreEqual(Own, For(false, "Aphae", "--seed=4", "--fixed-step"));
        }

        [TestCase("--play-episode", "warn", "/out")]
        [TestCase("--play-episode", "warn")]
        [TestCase("--play-episode")]
        [TestCase("--build-check", "/out")]
        [TestCase("--build-check")]
        [TestCase("--smoke-test", "/out")]
        [TestCase("--smoke-test")]
        [TestCase("--save-check", "/out")]
        [TestCase("--save-check")]
        [TestCase("--skip-title")]
        [TestCase("--episode")]
        [TestCase("--save-folder", "/out")]
        public void ACheckNeverDoes(params string[] flags)
        {
            foreach (bool editor in new[] { false, true })
            {
                string folder = For(editor, flags);
                Assert.IsNotNull(folder);
                StringAssert.DoesNotStartWith(Own, folder);
            }
        }

        [Test]
        public void ACheckDoesNotLookForTheSaveOfTheLastOne()
        {
            foreach (string flag in new[] { "--play-episode", "--build-check", "--smoke-test" })
            {
                Assert.IsTrue(SaveFolder.IsCheckWith(new[] { "Aphae", flag, "air", "/out" }), flag);
                Assert.IsFalse(SaveFolder.IsCheckWith(new[] { "Aphae", flag, "air", "/out", "--save-folder", "/mine" }), flag);
            }
            // This one is there to find it.
            Assert.IsFalse(SaveFolder.IsCheckWith(new[] { "Aphae", "--save-check", "/out" }));
            Assert.IsFalse(SaveFolder.IsCheckWith(new[] { "Aphae", "--episode" }));
            Assert.IsFalse(SaveFolder.IsCheckWith(new[] { "Aphae" }));
        }

        [Test]
        public void TheEditorHasItsOwn() => StringAssert.StartsWith(Library, For(true, "Unity"));

        [Test]
        public void ThisEditorIsNotUsingThePlayersNow() => StringAssert.DoesNotStartWith(UnityEngine.Application.persistentDataPath, SaveFolder.Path ?? "");
    }
}
