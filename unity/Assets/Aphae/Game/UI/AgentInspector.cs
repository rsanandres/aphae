using Aphae.Core;
using TMPro;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// The panel for the selected agent: who they are, what they are doing
    /// right now, their five needs as bars that ease to their values, and
    /// the reasons behind the last things they did.
    /// </summary>
    public sealed class AgentInspector : MonoBehaviour
    {
        const float BarSharpness = 6f, Margin = 6f, PanelWidth = 190f;
        /// <summary>How much of the left side the open panel takes up.</summary>
        public const float Width = Margin + PanelWidth;

        Simulation _sim;
        RectTransform _panel;
        TMP_Text _name, _state, _traits, _productivity;
        readonly RectTransform[] _fills = new RectTransform[NeedTypes.All.Length];
        readonly UnityEngine.UI.Image[] _fillImages = new UnityEngine.UI.Image[NeedTypes.All.Length];
        readonly float[] _shown = new float[NeedTypes.All.Length];
        ReasonList _reasons;
        AgentSim _agent;

        public AgentSim Agent => _agent;
        public bool Visible => _panel.gameObject.activeSelf;
        public RectTransform Panel => _panel;
        bool _heldAside;

        /// <summary>Hide while a narrow screen is showing the producer panel. The selection stays.</summary>
        public void HoldAside(bool hold)
        {
            _heldAside = hold;
            if (hold)
                _panel.gameObject.SetActive(false);
            else if (_agent != null)
                _panel.gameObject.SetActive(true);
        }
        public string StateText => _state.text;
        public ReasonList Reasons => _reasons;
        public float ShownValue(NeedType need) => _shown[(int)need];

        public static AgentInspector Create(Transform canvas, Simulation sim)
        {
            var go = new GameObject("AgentInspector", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            UiKit.Stretch((RectTransform)go.transform);
            var inspector = go.AddComponent<AgentInspector>();
            inspector.Build(sim);
            return inspector;
        }

        void Build(Simulation sim)
        {
            _sim = sim;
            _panel = UiKit.MakePanel("Panel", transform, Palette.UiPanel);
            UiKit.Anchor(_panel, Vector2.zero, Vector2.zero, Vector2.zero);
            _panel.anchoredPosition = new Vector2(Margin, Margin);
            _panel.sizeDelta = new Vector2(PanelWidth, 116f + ReasonList.Height);
            // Clicks stop at the panel; otherwise one lands on the floor behind it and deselects the agent it shows.
            _panel.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;

            _name = UiKit.MakeText("Name", _panel, "", 12f, Palette.WarmYellow, TextAlignmentOptions.TopLeft);
            Place(_name.rectTransform, 8f, 6f, 174f, 16f);
            _name.fontStyle = FontStyles.Bold;
            _state = UiKit.MakeText("State", _panel, "", 8.5f, Palette.UiText, TextAlignmentOptions.TopLeft);
            Place(_state.rectTransform, 8f, 22f, 174f, 12f);
            _traits = UiKit.MakeText("Traits", _panel, "", 7f, Palette.UiTextDim, TextAlignmentOptions.TopLeft);
            Place(_traits.rectTransform, 8f, 33f, 174f, 10f);
            _traits.overflowMode = TextOverflowModes.Ellipsis;

            for (int i = 0; i < NeedTypes.All.Length; i++)
            {
                float y = 48f + i * 13f;
                string label = NeedTypes.Name(NeedTypes.All[i]);
                var text = UiKit.MakeText("Label " + label, _panel, char.ToUpperInvariant(label[0]) + label.Substring(1), 7.5f,
                    Palette.UiTextDim, TextAlignmentOptions.MidlineLeft);
                Place(text.rectTransform, 8f, y, 62f, 10f);
                if (NeedTypes.All[i] == NeedType.Productivity)
                    _productivity = text;

                var track = UiKit.MakePanel("Bar " + label, _panel, Palette.WithAlpha(Palette.DarkGray, 0.9f));
                Place(track, 72f, y + 2f, 110f, 6f);
                var fill = UiKit.MakePanel("Fill", track, Palette.Green);
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = Vector2.one;
                fill.offsetMin = fill.offsetMax = Vector2.zero;
                _fills[i] = fill;
                _fillImages[i] = fill.GetComponent<UnityEngine.UI.Image>();
            }
            _reasons = ReasonList.Create(_panel);
            _panel.gameObject.SetActive(false);
        }

        // Position a rect from the panel's top-left corner.
        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            UiKit.Anchor(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        public void Show(AgentSim agent)
        {
            _agent = agent;
            _panel.gameObject.SetActive(agent != null && !_heldAside);
            if (agent == null)
                return;
            var root = GetComponentInParent<GameRoot>();
            if (root != null)
            {
                string label = root.NeedLabel(NeedType.Productivity);
                _productivity.text = char.ToUpperInvariant(label[0]) + label.Substring(1);
            }
            _name.text = VelvetCharacter.DisplayName(agent);
            _traits.text = agent.Personality.PersonalitySummary();
            for (int i = 0; i < _shown.Length; i++)
                _shown[i] = agent.Needs.Get(NeedTypes.All[i]);
            Refresh(0f);
        }

        void LateUpdate()
        {
            if (_agent != null)
                Refresh(Time.unscaledDeltaTime);
        }

        void Refresh(float delta)
        {
            _state.text = Describe(_agent);
            _reasons.Show(_agent);
            float ease = delta <= 0f ? 1f : 1f - Mathf.Exp(-BarSharpness * delta);
            for (int i = 0; i < _shown.Length; i++)
            {
                _shown[i] = Mathf.Lerp(_shown[i], _agent.Needs.Get(NeedTypes.All[i]), ease);
                float fraction = Mathf.Clamp01(_shown[i] / Config.NeedMax);
                _fills[i].anchorMax = new Vector2(fraction, 1f);
                _fillImages[i].color = _shown[i] <= Config.NeedCriticalThreshold ? Palette.Red
                    : _shown[i] <= 50f ? Palette.WarmYellow : Palette.Green;
            }
        }

        /// <summary>One line on what an agent is doing.</summary>
        public static string Describe(AgentSim agent)
        {
            switch (agent.State)
            {
                case AgentState.Walking:
                    if (agent.Action == ActionType.GoToObject && agent.TargetObject != null)
                        return "Heading to the " + agent.TargetObject.DisplayName.ToLowerInvariant();
                    if (agent.Action == ActionType.TalkToAgent && agent.TargetAgent != null)
                        return "Going to talk to " + CastNames.Of(agent.TargetAgent);
                    return "Wandering";
                case AgentState.Interacting:
                    return agent.TargetObject != null ? "Using the " + agent.TargetObject.DisplayName.ToLowerInvariant() : "Busy";
                case AgentState.Talking:
                    return agent.TalkingTo != null ? "Talking with " + CastNames.Of(agent.TalkingTo) : "Talking";
                case AgentState.Deciding:
                    return "Thinking";
                default:
                    return "Idle";
            }
        }
    }
}
