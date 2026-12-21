using System.Collections;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class BoothQuestionTests
    {
        GameRoot _root;
        Simulation _sim;
        ProducerPanel Panel => _root.Producer;
        Button Chip(string name) => Panel.WindowRect.Find(name).GetComponent<Button>();
        string Quote => Panel.WindowRect.Find("Questions/Cue/Quote").GetComponent<TMP_Text>().text;

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Office");
            _root = Object.FindFirstObjectByType<GameRoot>();
            _root.Loop.StartRun();
            _sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("studio"), 17);
            _sim.EarlySocialHook = false;
            _sim.Brain = _ => Decision.Idle;
            _sim.Clock.SetSpeed(0);
            _root.Sets.Show("studio", _sim);
            _root.CloseUp.Mode = ConfessionCamera.Ask;
            yield return null;
        }

        [UnityTest]
        public IEnumerator AskAndPressShowTheActualLineAndChangingSetsForgetsIt()
        {
            var pip = _sim.Agents.Single(a => a.Id == "clara");
            var boo = _sim.Agents.Single(a => a.Id == "alice");
            _sim.Producer.SetTrust(pip, 100);
            var rumour = _sim.Producer.Issue(ProducerMove.PlantRumour, pip, boo);
            Assert.AreEqual(ProducerOutcome.Worked, rumour.Outcome);
            Panel.SetOpen(true);
            Chip("MoveBooth").onClick.Invoke();
            Chip("People/Person alice").onClick.Invoke();
            Assert.IsFalse(Chip("Questions/Call").interactable);
            StringAssert.DoesNotContain(rumour.Said, Quote);
            Chip("People/Person clara").onClick.Invoke();
            StringAssert.Contains(rumour.Said, Quote);
            Chip("Questions/Press").onClick.Invoke();
            StringAssert.Contains(rumour.Said, Quote);
            Assert.IsTrue(Chip("Questions/Call").interactable);
            Assert.AreEqual(1, _sim.Producer.MovesLeft);
            _root.Sets.Activate("velvet");
            Panel.SetOpen(true);
            Panel.Choose(ProducerMove.Booth);
            Panel.Pick(_root.ActiveSim.Agents.Single(a => a.Id == "clara"));
            yield return null;
            StringAssert.DoesNotContain(rumour.Said, Quote);
            Assert.IsFalse(Chip("Questions/Call").interactable);
        }

        [UnityTest]
        public IEnumerator PressShowsTheViewerForOneVisit()
        {
            var pip = _sim.Agents.Single(a => a.Id == "clara");
            var boo = _sim.Agents.Single(a => a.Id == "alice");
            _sim.Producer.SetTrust(pip, 100);
            _sim.Producer.Issue(ProducerMove.PlantRumour, pip, boo);
            Panel.SetOpen(true);
            Panel.Choose(ProducerMove.Booth);
            Panel.Pick(pip);
            Chip("Questions/Press").onClick.Invoke();
            yield return Interview(pip, BoothQuestion.Press);
            Assert.IsEmpty(_sim.Secrets.Admissions);
            Assert.AreEqual(0, _sim.Producer.MovesLeft);
        }

        [UnityTest]
        public IEnumerator BluffWarnsBeforeChargingAndHasNoViewer()
        {
            var pip = _sim.Agents.Single(a => a.Id == "clara");
            Panel.SetOpen(true);
            Panel.Choose(ProducerMove.Booth);
            Panel.Pick(pip);
            Chip("Questions/Bluff").onClick.Invoke();
            StringAssert.Contains(Producer.BluffCost.ToString(), Quote);
            yield return Interview(pip, BoothQuestion.Bluff);
            Assert.AreEqual(1, _sim.Producer.MovesLeft);
        }

        IEnumerator Interview(AgentSim agent, BoothQuestion question)
        {
            Assert.IsTrue(Chip("Questions/Call").interactable);
            Chip("Questions/Call").onClick.Invoke();
            Assert.IsFalse(Panel.Open);
            _sim.Clock.SetSpeed(1);
            for (int i = 0; i < 1800 && _sim.Secrets.InBooth.Count == 0; i++) _sim.Tick(1f / 60);
            _sim.Clock.SetSpeed(0);
            yield return null;
            Assert.AreEqual(question, _sim.Secrets.InBooth.Single().Question);
            var view = _root.ViewOf(agent);
            var viewer = view.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Evidence");
            Assert.AreEqual(question == BoothQuestion.Press, viewer.gameObject.activeInHierarchy);
            var table = view.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Writing table"));
            _root.CloseUp.Overlay.Prompt.GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(_root.CloseUp.Active);
            Assert.AreSame(view, _root.CloseUp.Subject);
            Assert.IsFalse(table.GetComponent<Renderer>().forceRenderingOff);
            if (question == BoothQuestion.Press)
            {
                var camera = _root.CameraRig.Camera;
                var frame = viewer.GetComponentsInChildren<Renderer>().Single(r => r.name.StartsWith("Frame rail"));
                foreach (float aspect in new[] { 4f / 3f, 16f / 9f })
                {
                    camera.aspect = aspect;
                    yield return null;
                    var box = frame.localBounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = new Vector3((i & 1) == 0 ? box.min.x : box.max.x,
                            (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z);
                        var point = camera.WorldToViewportPoint(frame.transform.TransformPoint(corner));
                        Assert.That(point.x, Is.InRange(0f, 1f), $"viewer clipped at aspect {aspect}");
                        Assert.That(point.y, Is.InRange(.18f, 1f), "viewer must clear the caption");
                    }
                }
                camera.ResetAspect();
            }
            _sim.Clock.SetSpeed(1);
            for (int i = 0; i < 1000; i++) _sim.Tick(1f / 60);
            _sim.Clock.SetSpeed(0);
            yield return null;
            Assert.IsFalse(table.gameObject.activeInHierarchy);
            Assert.IsFalse(_root.CloseUp.Active);
        }
    }
}
