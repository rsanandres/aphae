using System.Linq;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class PlayableLookTests
    {
        [TestCase("studio")]
        [TestCase("velvet")]
        [TestCase("arcade")]
        [TestCase("pool")]
        [TestCase("story_room")]
        public void SameFourKeysAndSameFiveIds(string set)
        {
            var data = PlayableSetDefinition.Load(set);
            Assert.AreEqual("Night", data.defaultLook);
            CollectionAssert.AreEqual(new[] { "Night", "Paper", "Noir", "Pixel" }, data.supportedLooks);
            CollectionAssert.AreEquivalent(new[] { "alice", "bob", "clara", "dave", "emma" },
                data.spawns.Select(person => person.id));
        }
    }
}
