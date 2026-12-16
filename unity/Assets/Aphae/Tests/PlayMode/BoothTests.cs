using System.Collections;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    /// <summary>The running office with a stand-in confession booth put in it.</summary>
    [KeepsSavedSettings]
    public class BoothTests
    {
        GameRoot _root;
        OfficeObject _booth;

        [UnitySetUp]
        public IEnumerator LoadOffice()
        {
            yield return SceneManager.LoadSceneAsync("Office");
            _root = Object.FindFirstObjectByType<GameRoot>();
            // Play opens on the Studio. This test drives the old office and its booth.
            _root.Sets.Activate(PlayableSetController.OfficeSetId);
            _root.Loop.StartRun();
            _root.Sim.EarlySocialHook = false;
            _root.Sim.Brain = _ => Decision.Idle;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsFalse(_root.Sim.Office.Objects.Any(o => o.Type == OfficeObject.ConfessionBooth), "the live office has none");
            _booth = _root.Sim.Office.Place(OfficeObject.ConfessionBooth, new Vector2(140f, 48f));
        }

        [TearDown]
        public void Reset() => Time.timeScale = 1f;

        IEnumerator Until(System.Func<bool> done, string what)
        {
            for (float waited = 0f; !done(); waited += Time.unscaledDeltaTime)
            {
                Assert.Less(waited, 20f, what);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TheAdmissionShowsInABubbleOverWhoeverIsInTheBooth()
        {
            var sim = _root.Sim;
            var alice = sim.Agents[0];
            var secret = sim.Secrets.HiddenBy(alice);
            alice.Position = _booth.UsePoint;
            alice.Execute(Decision.GoTo(_booth));
            yield return Until(() => sim.Secrets.InBooth.Count == 1, "never sat down");
            yield return null;
            string opener = _root.Bubbles.TextFor(alice.Name);
            CollectionAssert.Contains(SecretPool.Load().BoothOpeners, opener);

            yield return Until(() => _root.Bubbles.TextFor(alice.Name) != opener, "never got past the opener");
            Assert.AreEqual(sim.Secrets.Say(secret), _root.Bubbles.TextFor(alice.Name));
            Assert.AreEqual(1, _root.Bubbles.VisibleCount);
            Assert.Less(Vector3.Distance(_root.ViewOf(alice).transform.position, _root.Office.ViewOf(_booth).UseAnchor.position), 0.2f);

            alice.Execute(Decision.Wander);
            yield return null;
            yield return null;
            Assert.IsNull(_root.Bubbles.TextFor(alice.Name), "pulled away, and the words hang in the air");
            Assert.IsFalse(secret.Admitted);
        }
    }
}
