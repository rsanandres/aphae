using Aphae.Game;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>No test saves anything or finds a save, unless it names a folder of its own. So the title is always the one without a save, and nobody's game is touched.</summary>
    [SetUpFixture]
    public class NoSavesInTests
    {
        [OneTimeSetUp]
        public void Off() => SaveFolder.ForTests = "";

        [OneTimeTearDown]
        public void On() => SaveFolder.ForTests = null;
    }
}
