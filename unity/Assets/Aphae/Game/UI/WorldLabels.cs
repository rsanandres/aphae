using System.Collections.Generic;
using Aphae.Core;
using TMPro;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Name tags that float over each agent, drawn on the overlay canvas so
    /// they stay crisp in every look. Dim until the agent is hovered or
    /// selected. A short glyph beside the name shows a pressing need.
    /// </summary>
    public sealed class WorldLabels : MonoBehaviour
    {
        Camera _camera;
        AgentSelection _selection;
        RectTransform _rect;
        bool _outlinePending = true;
        bool _pool;
        const float PoolLift = 9f;
        sealed class LabelRow
        {
            public readonly AgentView View;
            public readonly TMP_Text Label;
            public readonly string Name;
            public string Glyph;
            public RectTransform Backing;
            public LabelRow(AgentView view, TMP_Text label) { View = view; Label = label; Name = label.text; }
            public void Deconstruct(out AgentView view, out TMP_Text label) { view = View; label = Label; }
        }
        static readonly string NeedColor = ColorUtility.ToHtmlStringRGB(Palette.Red);
        readonly List<LabelRow> _labels = new List<LabelRow>();

        public static WorldLabels Create(Transform canvas, Camera camera, IReadOnlyList<AgentView> views, AgentSelection selection)
        {
            var go = new GameObject("WorldLabels", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            go.transform.SetAsFirstSibling(); // under the panels
            var labels = go.AddComponent<WorldLabels>();
            labels._camera = camera;
            labels._selection = selection;
            labels._rect = (RectTransform)go.transform;
            UiKit.Stretch(labels._rect);
            labels.Rebuild(views);
            return labels;
        }

        /// <summary>Drop the old names and follow a new cast, after a set change.</summary>
        public void Rebuild(IReadOnlyList<AgentView> views, bool pool = false)
        {
            foreach (var row in _labels)
            {
                if (row.Backing != null)
                    Destroy(row.Backing.gameObject);
                if (row.Label != null)
                    Destroy(row.Label.gameObject);
            }
            _labels.Clear();
            _pool = pool;
            foreach (var view in views)
            {
                var label = UiKit.MakeText("Label " + view.Agent.Name, transform, VelvetCharacter.DisplayName(view.Agent), 8f, Palette.UiText, TextAlignmentOptions.Center);
                label.rectTransform.sizeDelta = new Vector2(90f, 12f);
                var row = new LabelRow(view, label);

                _labels.Add(row);
            }
            SetNoir(false);
            _outlinePending = true;
            TryApplyOutlines();
        }

        // On silver bodies the idle, translucent name washes out. The Pool
        // already uses a plate, so restore its normal tint when leaving Noir.
        public void SetNoir(bool noir)
        {
            foreach (var row in _labels)
            {
                if (!noir && !_pool)
                {
                    if (row.Backing == null) continue;
                    row.Backing.gameObject.SetActive(false);
                    Destroy(row.Backing.gameObject);
                    row.Backing = null;
                    continue;
                }
                if (row.Backing == null)
                {
                    row.Backing = UiKit.MakePanel("Name Plate", transform, Palette.UiPanel);
                    row.Backing.SetAsFirstSibling();
                }
                row.Backing.GetComponent<UnityEngine.UI.Image>().color = noir ? Palette.NoirBlack : Palette.UiPanel;
            }
        }

        /// <summary>
        /// The title screen hides the HUD, so a label built then has not had Awake
        /// and has no canvas renderer yet. Outline waits until the tag is active.
        /// </summary>
        void TryApplyOutlines()
        {
            if (!isActiveAndEnabled)
                return;
            foreach (var (_, label) in _labels)
            {
                if (label == null || !label.isActiveAndEnabled)
                    return;
                label.fontStyle = FontStyles.Bold;
                if (label.fontSharedMaterial == null && TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
                    label.font = TMP_Settings.defaultFontAsset;
                if (label.fontSharedMaterial == null)
                    return;
                label.outlineWidth = 0.2f;
                label.outlineColor = Palette.Outline;
            }
            _outlinePending = false;
        }

        /// <summary>The Godot build's mood glyphs: asleep on their feet, hungry, behind on work.</summary>
        public static string MoodGlyph(Needs needs)
        {
            if (needs.Get(NeedType.Energy) < 25f) return "zzZ";
            if (needs.Get(NeedType.Hunger) < 25f) return "!";
            if (needs.Get(NeedType.Productivity) < 20f) return "!!";
            return "";
        }

        public string TextFor(string agentName)
        {
            foreach (var (view, label) in _labels)
                if (view.Agent.Name == agentName)
                    return label.text;
            return null;
        }

        // The Pool cutaway uses the same projected heads and measured names as the HUD.
        internal bool CastOverlaps(Rect area)
        {
            foreach (var (view, label) in _labels)
            {
                Vector3 head = _camera.WorldToScreenPoint(view.Visual.BubbleAnchor.position);
                if (head.z <= 0f)
                    continue;
                // The wrap and edit desk disable the HUD canvas. The Pool still
                // checks its parasol against the cast behind the card.
                float scale = label.canvas != null ? label.canvas.scaleFactor : 1f;
                float halfName = (label.preferredWidth + 4f) * scale / 2f;
                float top = head.y + (PoolLift + label.rectTransform.rect.height / 2f) * scale;
                Vector3 foot = _camera.WorldToScreenPoint(view.transform.position);
                // Half a model unit covers the widest member of the cast.
                Vector3 side = _camera.transform.right * (0.5f * view.transform.lossyScale.x);
                float radius = Mathf.Abs(_camera.WorldToScreenPoint(view.transform.position + side).x - foot.x);
                float half = Mathf.Max(radius, halfName);
                if (area.Overlaps(Rect.MinMaxRect(Mathf.Min(head.x, foot.x) - half, foot.y,
                    Mathf.Max(head.x, foot.x) + half, top)))
                    return true;
            }
            return false;
        }

        void LateUpdate()
        {
            if (_outlinePending)
                TryApplyOutlines();
            foreach (var row in _labels)
            {
                var (view, label) = row;
                Vector3 screen = _camera.WorldToScreenPoint(view.Visual.BubbleAnchor.position);
                bool visible = screen.z > 0f;
                if (label.gameObject.activeSelf != visible)
                    label.gameObject.SetActive(visible);
                if (row.Backing != null)
                    row.Backing.gameObject.SetActive(visible);
                if (!visible)
                    continue;

                RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screen, UiKit.EventCamera(_rect, _camera), out Vector2 local);
                label.rectTransform.anchoredPosition = local + new Vector2(0f, row.Backing != null ? PoolLift : 2f);
                bool emphasised = view.Selected || (_selection != null && _selection.Hovered == view);
                string glyph = MoodGlyph(view.Agent.Needs);
                if (glyph != row.Glyph)
                {
                    row.Glyph = glyph;
                    label.text = glyph.Length > 0 ? $"{row.Name} <color=#{NeedColor}>{glyph}</color>" : row.Name;
                }
                if (row.Backing != null)
                {
                    row.Backing.anchoredPosition = label.rectTransform.anchoredPosition;
                    row.Backing.sizeDelta = new Vector2(label.preferredWidth + 4f, label.rectTransform.rect.height);
                }
                label.alpha = emphasised || row.Backing != null ? 1f : 0.65f;
            }
        }
    }
}
