using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class CastNameTests
    {
        [Test]
        public void DisplayNamesMatchTheCast()
        {
            var sim = new Simulation(1);
            foreach (var agent in sim.Agents)
            {
                Assert.AreEqual(CastNames.Of(agent), VelvetCharacter.DisplayName(agent));
                Assert.IsFalse(CastNames.HasOldName(VelvetCharacter.DisplayName(agent)), agent.Id);
            }
        }
    }
}
