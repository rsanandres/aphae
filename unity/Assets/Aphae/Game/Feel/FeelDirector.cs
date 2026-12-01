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

        GameRoot _root;
        Vfx _vfx;
        AudioDirector _audio;
        readonly Dictionary<Transform, Vector3> _popBaseline = new Dictionary<Transform, Vector3>();
        readonly Dictionary<AgentView, float> _stepTimers = new Dictionary<AgentView, float>();

        public int PopsStarted { get; private set; }
        public bool IsPopping(Transform target) => _popBaseline.ContainsKey(target);

        public static FeelDirector Create(GameRoot root, Vfx vfx, AudioDirector audio)
        {
            var feel = root.gameObject.AddComponent<FeelDirector>();
            feel._root = root;
            feel._vfx = vfx;
            feel._audio = audio;
            feel.Wire();
            return feel;
        }

        void Wire()
        {
            var sim = _root.Sim;
            sim.InteractionFinished += OnInteractionFinished;
            sim.Conversations.Started += _ => _audio.SetMurmur(true);
            sim.Conversations.Ended += (conversation, delta, completed) =>
            {
                _audio.SetMurmur(sim.Conversations.Active.Count > 1);
                if (!completed || delta < 1f)
                    return;
                var a = _root.ViewOf(conversation.A);
                var b = _root.ViewOf(conversation.B);
                if (a == null || b == null)
                    return;
                _vfx.Burst((a.FocusPoint + b.FocusPoint) * 0.5f + Vector3.up * 0.5f, Palette.Affection, 8);
                _audio.PlayBlip();
            };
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
            sim.Clock.SpeedChanged += _ => _audio.PlayClick();
        }

        void OnInteractionFinished(AgentSim agent, OfficeObject obj)
        {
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
                _root.Floating.Spawn(view.Visual.BubbleAnchor.position, $"+{Mathf.RoundToInt(bestValue)} {NeedTypes.Name(best)}", Palette.Green);
        }

        /// <summary>Scale a transform up and back, always returning to the scale it started from.</summary>
        public void Pop(Transform target)
        {
            if (target == null)
                return;
            if (!_popBaseline.ContainsKey(target))
                _popBaseline[target] = target.localScale;
            PopsStarted++;
            StartCoroutine(PopRoutine(target, _popBaseline[target]));
        }

        IEnumerator PopRoutine(Transform target, Vector3 baseline)
        {
            int ticket = PopsStarted;
            yield return Ease.Tween(PopSeconds, t =>
            {
                if (target != null)
                    target.localScale = baseline * Mathf.LerpUnclamped(PopScale, 1f, t);
            }, Ease.OutBack);
            if (target != null)
                target.localScale = baseline;
            if (ticket == PopsStarted || target == null)
                _popBaseline.Remove(target);
        }

        void Update()
        {
            // Footstep puffs, paced on game time like the walk itself.
            float simDelta = Time.deltaTime * _root.Sim.Clock.CurrentSpeed;
            foreach (var view in _root.AgentViews)
            {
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
                    _vfx.Puff(view.transform.position, Palette.FloorAlt);
                }
                _stepTimers[view] = timer;
            }
        }
    }
}
