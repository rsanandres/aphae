using System.Collections;
using System.Collections.Generic;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Answers what happens in the office so nothing passes unremarked:
    /// finishing with an object pops the agent, bursts particles, floats
    /// the gain and blips; a good chat bursts and blips; footsteps puff;
    /// moving furniture lands with a pop or a thud. It only listens to the
    /// sim and the views; neither knows it exists.
    /// </summary>
    public sealed class FeelDirector : MonoBehaviour
    {
        [Header("Tunables")]
        public float PopScale = 1.25f;
        public float PopSeconds = 0.18f;
        public float StepSeconds = 0.42f;

        const float WaterLevel = 1.1f; // of the Pool, the only set with water

        GameRoot _root;
        Vfx _vfx;
        AudioDirector _audio;
        Simulation _listened;
        readonly Dictionary<Transform, (Vector3 baseline, int ticket)> _pops = new();
        readonly Dictionary<AgentView, float> _stepTimers = new Dictionary<AgentView, float>();
        readonly List<AgentView> _staleSteps = new List<AgentView>();

        public int PopsStarted { get; private set; }
        public bool IsPopping(Transform target) => _pops.ContainsKey(target);

        public static FeelDirector Create(GameRoot root, Vfx vfx, AudioDirector audio)
        {
            var feel = root.gameObject.AddComponent<FeelDirector>();
            feel._root = root;
            feel._vfx = vfx;
            feel._audio = audio;
            feel.Wire();
            return feel;
        }

        /// <summary>Listen to the simulation on screen. The office sim is not that simulation.</summary>
        public void Rebind(Simulation sim)
        {
            if (sim == null || sim == _listened)
                return;
            Unlisten();
            Listen(sim);
        }

        void Wire()
        {
            Listen(_root.Sim);
            _root.Drag.Dropped += (view, moved) =>
            {
                if (moved)
                {
                    Pop(view.transform);
                    _vfx.Burst(view.transform.position + Vector3.up * 0.2f, Palette.FloorAlt, 8);
                    _audio.PlayBlip();
                }
                else if (_root.Drag.Candidate != view.Model.Position)
                {
                    _audio.PlayThud();
                }
            };
            _root.Drag.Refused += _ => _audio.PlayThud();
            _root.Styles.StyleChanged += _ => _audio.PlayClick();
        }

        void Listen(Simulation sim)
        {
            _listened = sim;
            sim.InteractionStarted += OnInteractionStarted;
            sim.InteractionFinished += OnInteractionFinished;
            sim.Conversations.Started += OnConversationStarted;
            sim.Conversations.Ended += OnConversationEnded;
            sim.Clock.SpeedChanged += OnSpeedChanged;
            if (sim.Activities != null)
            {
                sim.Activities.Splashed += OnSplashed;
                sim.Activities.Pitched += OnPitched;
                sim.Activities.PitchAnswered += OnPitchAnswered;
                sim.Activities.CardPlaced += OnCardPlaced;
            }
        }

        void Unlisten()
        {
            if (_listened == null)
                return;
            _listened.InteractionStarted -= OnInteractionStarted;
            _listened.InteractionFinished -= OnInteractionFinished;
            _listened.Conversations.Started -= OnConversationStarted;
            _listened.Conversations.Ended -= OnConversationEnded;
            _listened.Clock.SpeedChanged -= OnSpeedChanged;
            if (_listened.Activities != null)
            {
                _listened.Activities.Splashed -= OnSplashed;
                _listened.Activities.Pitched -= OnPitched;
                _listened.Activities.PitchAnswered -= OnPitchAnswered;
                _listened.Activities.CardPlaced -= OnCardPlaced;
            }
            _listened = null;
        }

        VelvetCharacter Performer(AgentSim who) => _root.ViewOf(who)?.Visual as VelvetCharacter;

        void OnPitched(AgentSim who) => Performer(who)?.Pitch();

        void OnPitchAnswered(AgentSim pitcher, AgentSim who, PitchAnswer answer) => Performer(who)?.Answer(answer);

        void OnCardPlaced(AgentSim who, Card card, bool pin)
        {
            if (card == null) return;
            if (pin) _audio.Station("card");
            var actor = Performer(who);
            if (actor != null)
                FindFirstObjectByType<CardWallView>()?.Carry(actor, card, pin);
        }

        void OnConversationStarted(Conversation _) => _audio.SetMurmur(!_root.Hushed);

        void OnConversationEnded(Conversation conversation, float delta, bool completed)
        {
            if (_root.Hushed)
                return;
            _audio.SetMurmur(_listened != null && _listened.Conversations.Active.Count > 1);
            if (!completed || delta < 1f)
                return;
            var a = _root.ViewOf(conversation.A);
            var b = _root.ViewOf(conversation.B);
            if (a == null || b == null)
                return;
            _vfx.Burst((a.FocusPoint + b.FocusPoint) * 0.5f + Vector3.up * 0.5f, Palette.Affection, 8);
            _audio.PlayBlip();
        }

        // In front of whoever gets it, on the side it came from.
        void OnSplashed(AgentSim from, AgentSim to, bool funny)
        {
            if (_root.Hushed)
                return;
            var wet = _root.ViewOf(to);
            var dry = _root.ViewOf(from);
            if (wet == null || dry == null)
                return;
            if (dry.Visual is VelvetCharacter thrower) thrower.Splash(wet.transform.position, true, funny);
            if (wet.Visual is VelvetCharacter receiver) receiver.Splash(dry.transform.position, false, funny);
            Vector3 towards = dry.transform.position - wet.transform.position;
            towards.y = 0f;
            towards.Normalize();
            _vfx.Splash(OnTheWater(wet) + towards * 0.8f);
            _vfx.Ripple(OnTheWater(dry) - towards * 0.8f);
            _audio.Station("splash");
        }

        static Vector3 OnTheWater(AgentView view) => new Vector3(view.transform.position.x, WaterLevel, view.transform.position.z);

        void OnSpeedChanged(int _)
        {
            if (!_root.Hushed)
                _audio.PlayClick();
        }

        void OnInteractionStarted(AgentSim agent, OfficeObject obj)
        {
            if (_root.Sets == null || _root.Sets.IsOffice) return;
            string cue = obj.Id switch
            {
                OfficeObject.PianoId => "piano",
                "microphone" => null, // also a desk in the sim
                _ => obj.Type switch
                {
                    "desk" => "keys",
                    "coffee_machine" => "cup",
                    "cabinet" => "credit",
                    "air_hockey" => "puck",
                    "swim_ring" or "pool_edge" => "splash",
                    _ => null
                }
            };
            if (cue != null) _audio.Station(cue);
        }

        void OnInteractionFinished(AgentSim agent, OfficeObject obj)
        {
            if (_root.Hushed)
                return;
            var view = _root.ViewOf(agent);
            if (view == null)
                return;
            Pop(view.Visual.Root);
            _vfx.Burst(view.FocusPoint, Palette.Green);
            _audio.PlayBlip();

            // Float the biggest thing the agent got out of it.
            NeedType best = NeedType.Energy;
            float bestValue = 0f;
            foreach (var effect in obj.NeedEffects)
            {
                if (effect.Value > bestValue)
                {
                    bestValue = effect.Value;
                    best = effect.Key;
                }
            }
            if (bestValue > 0f)
                _root.Floating.Spawn(view.Visual.BubbleAnchor.position, $"+{Mathf.RoundToInt(bestValue)} {_root.NeedLabel(best)}", Palette.Green);
        }

        /// <summary>Scale a transform up and back, always returning to the scale it started from.</summary>
        public void Pop(Transform target)
        {
            if (target == null)
                return;
            var baseline = _pops.TryGetValue(target, out var previous) ? previous.baseline : target.localScale;
            _pops[target] = (baseline, ++PopsStarted);
            StartCoroutine(PopRoutine(target, baseline, PopsStarted));
        }

        void OnDisable()
        {
            StopAllCoroutines();
            foreach (var pop in _pops)
                if (pop.Key != null)
                    pop.Key.localScale = pop.Value.baseline;
            _pops.Clear();
        }

        IEnumerator PopRoutine(Transform target, Vector3 baseline, int ticket)
        {
            bool Current() => _pops.TryGetValue(target, out var pop) && pop.ticket == ticket;
            yield return Ease.Tween(PopSeconds, t =>
            {
                if (target != null && Current())
                    target.localScale = baseline * Mathf.LerpUnclamped(PopScale, 1f, t);
            }, Ease.OutBack);
            if (!Current()) yield break;
            if (target != null)
                target.localScale = baseline;
            _pops.Remove(target);
        }

        void Update()
        {
            // Footstep puffs, paced on game time like the walk itself.
            float simDelta = Time.deltaTime * (_root.ActiveSim ?? _root.Sim).Clock.CurrentSpeed;
            _staleSteps.Clear();
            foreach (var pair in _stepTimers)
                if (pair.Key == null)
                    _staleSteps.Add(pair.Key);
            foreach (var dead in _staleSteps)
                _stepTimers.Remove(dead);
            foreach (var view in _root.AgentViews)
            {
                if (view == null || _root.Hushed)
                    continue;
                if (view.Agent.State != AgentState.Walking)
                {
                    _stepTimers[view] = 0f;
                    continue;
                }
                _stepTimers.TryGetValue(view, out float timer);
                timer += simDelta;
                if (timer >= StepSeconds)
                {
                    timer -= StepSeconds;
                    // Walking along the bottom of the pool, with the head above the water.
                    if (view.Agent.InTheWater)
                        _vfx.Ripple(OnTheWater(view));
                    else if (view.Agent.Height <= 0f)
                        _vfx.Puff(view.transform.position, Palette.FloorAlt);
                }
                _stepTimers[view] = timer;
            }
        }
    }
}
