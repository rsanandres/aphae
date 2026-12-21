using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    /// <summary>Velvet in the running game: the room, the props, the seats, the looks and the set button.</summary>
    [KeepsSavedSettings]
    public class VelvetPlayTests
    {
        static readonly string[] Keys = { "aphae.look.velvet", "aphae.look.studio" };

        GameRoot _root;

        [UnitySetUp]
        public IEnumerator Load()
        {
            foreach (string key in Keys)
                PlayerPrefs.DeleteKey(key);
            Time.captureDeltaTime = 1f / 60f;
            yield return SceneManager.LoadSceneAsync("Office");
            _root = Object.FindFirstObjectByType<GameRoot>();
        }

        [TearDown]
        public void Reset()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
        }

        /// <summary>From the skin of the closest hand to a named part of the room.</summary>
        static System.Collections.Generic.IEnumerable<MeshRenderer> Hands(AgentView view)
        {
            string[] names = view.Agent.Id switch
            {
                "clara" => new[]{"Dot","Dot.001"}, "dave" => new[]{"Paw","Paw.001"},
                "bob" => new[]{"Wing","Wing.001"}, "emma" => new[]{"Dot.009","Dot.010"},
                _ => new[]{"Hand","Hand.001"}
            };
            return view.GetComponentsInChildren<MeshRenderer>().Where(r=>names.Contains(r.name));
        }
        static System.Collections.Generic.IEnumerable<Vector3> HandPoints(AgentView view)
        {
            if(view.Visual is VelvetCharacter actor) return new[]{actor.LeftHandPoint,actor.RightHandPoint};
            return Hands(view).Select(r=>r.bounds.center);
        }
        static float Nearest(AgentView view, string part)
        {
            var target = Stage.GetComponentsInChildren<Transform>().First(t => t.name == part).GetComponentInChildren<Renderer>().bounds;
            return HandPoints(view).Min(hand => Mathf.Sqrt(target.SqrDistance(hand)));
        }

        static bool IsFoot(MeshRenderer renderer) => renderer.name is "Shoe" or "Loafer" or "Loafer.001" or "Boot" or "Boot.001" or "Feet" or "Feet.001";

        /// <summary>The sole is level with the top of a prop that is under the middle of the foot.</summary>
        static bool RestsOnSomething(Bounds shoe) =>
            Stage.transform.Find("Props").GetComponentsInChildren<Renderer>().Select(r => r.bounds).Any(b =>
                Mathf.Abs(b.max.y - shoe.min.y) < 0.05f &&
                b.Contains(new Vector3(shoe.center.x, b.center.y, shoe.center.z)));

        static bool HandIsOver(AgentView view, string part)
        {
            var target = Stage.GetComponentsInChildren<Transform>().First(t => t.name == part).GetComponentInChildren<Renderer>().bounds;
            return HandPoints(view)
                .Any(at => at.y > target.center.y && at.y < target.max.y + 0.3f && target.Contains(new Vector3(at.x, target.center.y, at.z)));
        }

        static PlayableSetStage Stage => Object.FindFirstObjectByType<PlayableSetStage>();

        void Open()
        {
            _root.Loop.StartRun();
            _root.Sets.Activate("velvet");
            _root.ActiveSim.EarlySocialHook = false;
            _root.ActiveSim.Brain = _ => Decision.Idle;
        }

        [UnityTest]
        public IEnumerator PlayStartsInTheStudioAndTheSetButtonGoesOnToVelvetTheArcadeThePoolTheStoryRoomAndTheOffice()
        {
            _root.Loop.StartRun();
            Assert.AreEqual("studio", _root.Sets.ActiveSetId);
            _root.Sets.Toggle();
            Assert.AreEqual("velvet", _root.Sets.ActiveSetId);
            Assert.AreEqual(5, _root.AgentViews.Count);
            yield return null;
            _root.Sets.Toggle();
            Assert.AreEqual("arcade", _root.Sets.ActiveSetId);
            Assert.AreEqual(5, _root.AgentViews.Count);
            yield return null;
            _root.Sets.Toggle();
            Assert.AreEqual("pool", _root.Sets.ActiveSetId);
            Assert.AreEqual(5, _root.AgentViews.Count);
            yield return null;
            _root.Sets.Toggle();
            Assert.AreEqual("story_room", _root.Sets.ActiveSetId);
            Assert.AreEqual(5, _root.AgentViews.Count);
            yield return null;
            _root.Sets.Toggle();
            Assert.AreEqual("office", _root.Sets.ActiveSetId);
            _root.Sets.Toggle();
            Assert.AreEqual("studio", _root.Sets.ActiveSetId);
        }

        [UnityTest]
        public IEnumerator EachSetRemembersItsOwnLook()
        {
            Open();
            Assert.AreEqual("Night", _root.Sets.CurrentLookName);
            _root.Sets.SelectLook("Paper");
            _root.Sets.Activate("studio");
            Assert.AreEqual("Night", _root.Sets.CurrentLookName, "the Studio took Velvet's look");
            yield return null;
            _root.Sets.Activate("velvet");
            Assert.AreEqual("Paper", _root.Sets.CurrentLookName, "Velvet forgot its look");
        }

        /// <summary>The producer panel follows the set: a move asked for here is about the people in Velvet.</summary>
        [UnityTest]
        public IEnumerator TheProducerPanelWorksHere()
        {
            Open();
            var sim = _root.ActiveSim;
            foreach (var agent in sim.Agents)
            {
                sim.Producer.SetTrust(agent, 100f);
                agent.Needs.Set(NeedType.Hunger, 100f);
                agent.Needs.Set(NeedType.Energy, 100f);
            }
            var panel = _root.Producer;
            panel.SetOpen(true);
            int left = sim.Producer.MovesLeft;
            foreach (var move in new[] { ProducerMove.SeatRivals, ProducerMove.PlantRumour })
            {
                panel.Choose(move);
                if (move == ProducerMove.SeatRivals) // the next move keeps the two people picked
                {
                    panel.Pick(sim.Agents[0]);
                    panel.Pick(sim.Agents[1]);
                }
                yield return null;
                StringAssert.Contains("refuse", panel.ForecastText, move.ToString());
                panel.Ask();
                yield return null;
                Assert.AreEqual(--left, sim.Producer.MovesLeft, move.ToString());
            }
            Assert.Greater(sim.Producer.Notes.Count, 0);
        }

        /// <summary>The cast in the model gives way to the five who live here, and the props wear the room's own colours.</summary>
        [UnityTest]
        public IEnumerator ThePosedCastIsGoneAndThePropsAreBuiltInBothLooks()
        {
            Open();
            var set = _root.Sets.ActiveDefinition;
            foreach (string look in new[] { "Night", "Paper" })
            {
                _root.Sets.SelectLook(look);
                yield return null;
                yield return null;
                foreach (string name in set.hiddenPreviewGroups)
                {
                    var group = Stage.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
                    Assert.IsNotNull(group, $"{look}: '{name}' is not in the model");
                    Assert.IsFalse(group.gameObject.activeInHierarchy, $"{look}: '{name}' is still in the room");
                }
                var props = Stage.transform.Find("Props");
                Assert.AreEqual(set.props.Length, props.childCount, look);
                foreach (var renderer in props.GetComponentsInChildren<Renderer>())
                    Assert.IsNotNull(renderer.sharedMaterial, $"{look}: {renderer.name} has no colour");
            }
        }

        [UnityTest]
        public IEnumerator BothInstrumentsGiveStagePresence()
        {
            Open();
            var sim = _root.ActiveSim;
            sim.Clock.SetSpeed(0);
            foreach (var id in new[] { "piano", "microphone" })
            {
                var instrument = sim.Office.Objects.Single(o => o.Id == id);
                Assert.AreEqual(35f, instrument.EffectOn(NeedType.Productivity));
                var performer = sim.Agents[0];
                performer.Position = instrument.UsePoint;
                performer.Execute(Decision.GoTo(instrument));
                performer.Tick(0.1f);
                Assert.AreSame(instrument, performer.UsingObject);
                performer.Tick(instrument.InteractionDuration);
            }
            yield return null;
            var labels = _root.Floating.GetComponentsInChildren<TMPro.TMP_Text>();
            Assert.AreEqual(2, labels.Length);
            foreach (var label in labels)
                Assert.AreEqual("+35 stage presence", label.text);
            _root.Inspector.Show(sim.Agents[0]);
            var bar = _root.Inspector.Panel.Find("Label productivity").GetComponent<TMPro.TMP_Text>();
            Assert.AreEqual("Stage presence", bar.text);
            Assert.LessOrEqual(bar.preferredWidth, bar.rectTransform.rect.width);
            _root.Sets.Activate("studio");
            _root.Inspector.Show(_root.ActiveSim.Agents[0]);
            Assert.AreEqual("Productivity", bar.text);
        }

        [UnityTest]
        public IEnumerator InstrumentContactsEaseInAndOutWithoutSwellingPaws()
        {
            Open();
            // Hold the simulation while sampling the rendered performer at a real station.
            _root.ActiveSim.Clock.SetSpeed(0);
            foreach(var view in _root.AgentViews)
            {
                view.enabled=false;
                var actor=(VelvetCharacter)view.Visual;
                var arm=actor.GetComponentsInChildren<Transform>().Single(t=>t.name=="ArmRight");
                foreach(string stationId in new[]{"piano","microphone"})
                {
                    var station=_root.ActiveSim.Office.Objects.Single(o=>o.Id==stationId);
                    Assert.IsTrue(Stage.TryGetUsePose(station,out var at,out var forward,out var pose));
                    view.transform.rotation=Quaternion.LookRotation(forward);
                    view.transform.position=at-Vector3.up*(pose.IsSeated()?actor.HipHeight*view.transform.lossyScale.y:0);
                    actor.SetPose(CharacterPose.Idle); actor.SetLocomotion(0);
                    for(int i=0;i<120;i++) actor.Tick(1f/60,1f/60);
                    var hands=Hands(view).Select(r=>r.transform).ToArray();
                    var sizes=hands.Select(t=>t.lossyScale).ToArray();
                    foreach(var next in new[]{pose,CharacterPose.Idle})
                    {
                        actor.SetPose(next);
                        var before=arm.localRotation;
                        for(int i=0;i<90;i++)
                        {
                            actor.Tick(1f/60,1f/60);
                            Assert.Less(Quaternion.Angle(before,arm.localRotation),40,view.Agent.Id+" snaps at "+next);
                            before=arm.localRotation;
                            if(view.Agent.Id!="bob") // A wing is the entire stretched limb, not a separate paw.
                                for(int h=0;h<hands.Length;h++)
                                    Assert.Less(Vector3.Distance(sizes[h],hands[h].lossyScale),.001f,view.Agent.Id+" paw size at "+next);
                        }
                        if(next==CharacterPose.Sing) Assert.Less(Nearest(view,"Microphone stand"),.1f);
                        if(next==CharacterPose.Play) Assert.IsTrue(HandIsOver(view,"Keyboard"));
                    }
                }
                view.enabled=true;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator EverybodyFitsEverySeatWithTheirFeetOnSomething()
        {
            Open();
            var sim = _root.ActiveSim;
            var set = _root.Sets.ActiveDefinition;
            foreach (var view in _root.AgentViews)
            {
                foreach (var station in sim.Office.Objects)
                {
                    string what = $"{view.Agent.Name} at {station.Id}";
                    view.Agent.Position = station.UsePoint;
                    view.Agent.Execute(Decision.GoTo(station));
                    for (int i = 0; i < 240 && view.Agent.UsingObject != station; i++)
                        yield return null;
                    Assert.AreSame(station, view.Agent.UsingObject, what);
                    for (int i = 0; i < 40; i++)
                        yield return null;

                    var data = set.FindStation(station.Id);
                    Assert.IsTrue(Stage.TryGetUsePose(station, out Vector3 at, out Vector3 forward, out CharacterPose pose));
                    Assert.AreEqual(data.pose, pose.ToString(), what);
                    Assert.Greater(Vector3.Dot(view.transform.forward, forward), 0.98f, what + " faces the wrong way");

                    float low = float.MaxValue, high = float.MinValue;
                    foreach (var renderer in view.GetComponentsInChildren<MeshRenderer>())
                    {
                        low = Mathf.Min(low, renderer.bounds.min.y);
                        high = Mathf.Max(high, renderer.bounds.max.y);
                    }
                    float floor = pose.IsSeated() ? 0f : data.useWorldY;
                    Assert.Greater(low, floor - 0.12f, what + ": feet through the floor");
                    Assert.Greater(high, at.y + 1f, what + " has sunk into the seat");
                    if (pose.IsSeated())
                    {
                        var feet = view.GetComponentsInChildren<MeshRenderer>().Where(IsFoot).ToArray();
                        bool separateFeet = view.Agent.Id is "bob" or "clara" or "emma";
                        if (separateFeet)
                            Assert.IsNotEmpty(feet, what + ": no foot part, so a floating seat cannot fail this check");
                        foreach (var foot in feet)
                        {
                            Assert.IsTrue(RestsOnSomething(foot.bounds), $"{what}: a foot at {foot.bounds.min.y:0.00} rests on nothing");
                            // A smug lean of the whole body makes the tallest boot's box about 0.28 tall.
                            // A knee bent up off the rest is about twice that, so this still fails.
                            Assert.Less(foot.bounds.size.y, 0.34f, what + ": a foot is tipped, not flat");
                        }
                    }
                    if (pose == CharacterPose.Play)
                        Assert.IsTrue(HandIsOver(view, "Keyboard"), what + ": hands off the keys");
                    if (pose == CharacterPose.Sing)
                        Assert.Less(Nearest(view, station.Id == "harmony" ? "Harmony stand" : "Microphone stand"), 0.1f, what + ": no hand at the microphone");
                    view.Agent.Execute(Decision.Idle);
                    yield return null;
                }
            }
        }
    }
}
