using System.Collections.Generic;
using Aphae.Core;
using TMPro;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Speech bubbles on the overlay canvas: one per speaker, sitting above
    /// their head, clamped to the screen, at most four at once. Screen
    /// space keeps them the same size at any zoom and crisp in every look.
    /// Where they would cover each other, <see cref="BubbleLayout"/> moves them.
    /// Port of scenes/ui/speech_bubble_layer.gd.
    /// </summary>
    public sealed class SpeechBubbleLayer : MonoBehaviour
    {
        public const int MaxBubbles = 4;
        const float BubbleWidth = 150f, Padding = 5f, TopMargin = 24f, BottomMargin = 34f, SideMargin = 6f, Lift = 8f;

        sealed class Bubble
        {
            public AgentView Speaker;
            public RectTransform Frame, Fill;
            public UnityEngine.UI.Image FillImage;
            public TMP_Text Label;
            public float Remaining; // game-scaled seconds
            public int Order;
            public readonly BubbleLayout.Item Spot = new BubbleLayout.Item();
        }

        static readonly string[] Panels = { "StatusBar", EpisodeBar.Name, EpisodeNote.Name, "SetButton", "AgentInspector/Panel", "Confession/ConfessionPrompt", "Confession/ConfessionCaption", "Producer/ProducerButton", "Producer/ProducerWindow", "Producer/Result" };

        Simulation _sim;
        Camera _camera;
        RectTransform _rect;
        readonly List<Bubble> _bubbles = new List<Bubble>();
        readonly BubbleLayout _layout = new BubbleLayout();
        readonly List<BubbleLayout.Item> _spots = new List<BubbleLayout.Item>();
        readonly List<Rect> _panels = new List<Rect>();
        readonly Vector3[] _corners = new Vector3[4];
        int _order;

        public int VisibleCount => _bubbles.Count;
        /// <summary>Someone whose line is shown elsewhere. Their bubble keeps its time but is not drawn.</summary>
        public AgentView Muted;

        public string TextFor(string agentName)
        {
            foreach (var bubble in _bubbles)
                if (bubble.Speaker.Agent.Name == agentName)
                    return bubble.Label.text;
            return null;
        }

        /// <summary>Place every bubble from the camera as it is right now.</summary>
        public void Relayout()
        {
            _spots.Clear();
            foreach (var bubble in _bubbles)
            {
                if (bubble.Speaker == null)
                    continue; // dropped at the end of this frame
                Position(bubble);
                if (!bubble.Frame.gameObject.activeSelf)
                    continue; // not drawn, so it needs no room
                bubble.Spot.Wanted = bubble.Frame.anchoredPosition;
                bubble.Spot.Size = bubble.Frame.sizeDelta;
                _spots.Add(bubble.Spot);
            }
            Vector2 half = _rect.rect.size * 0.5f;
            var bounds = Rect.MinMaxRect(-half.x + SideMargin, -half.y + BottomMargin, half.x - SideMargin, half.y - TopMargin);
            FindPanels();
            _layout.Arrange(_spots, bounds, _panels);
            foreach (var bubble in _bubbles)
                if (_spots.Contains(bubble.Spot))
                    bubble.Frame.anchoredPosition = bubble.Spot.Place;
        }

        // What else is on screen that a bubble should not be pushed onto, or under.
        void FindPanels()
        {
            _panels.Clear();
            if (_spots.Count < 2 || _rect.parent == null)
                return;
            foreach (string path in Panels)
            {
                var panel = _rect.parent.Find(path) as RectTransform;
                if (panel == null || !panel.gameObject.activeInHierarchy)
                    continue;
                panel.GetWorldCorners(_corners);
                Vector2 low = _rect.InverseTransformPoint(_corners[0]), high = _rect.InverseTransformPoint(_corners[2]);
                _panels.Add(Rect.MinMaxRect(low.x, low.y, high.x, high.y));
            }
        }

        public RectTransform FrameFor(AgentView speaker)
        {
            foreach (var bubble in _bubbles)
                if (bubble.Speaker == speaker)
                    return bubble.Frame;
            return null;
        }

        public static SpeechBubbleLayer Create(Transform canvas, Simulation sim, Camera camera)
        {
            var go = new GameObject("SpeechBubbles", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            go.transform.SetSiblingIndex(1); // above the name labels, under the panels
            var layer = go.AddComponent<SpeechBubbleLayer>();
            layer._sim = sim;
            layer._camera = camera;
            layer._rect = (RectTransform)go.transform;
            UiKit.Stretch(layer._rect);
            return layer;
        }

        /// <summary>Clear bubbles and follow the simulation that is on screen.</summary>
        public void Rebind(Simulation sim)
        {
            for (int i = _bubbles.Count - 1; i >= 0; i--)
                Drop(_bubbles[i]);
            _sim = sim;
        }

        /// <summary>Show a line over a speaker for a number of game-scaled seconds.</summary>
        public void Show(AgentView speaker, string text, float duration, string tone = "")
        {
            // Hidden with the HUD on the title screen, where a bubble would not count down and
            // TextMeshPro throws when asked to measure a label that has never been active.
            if (!gameObject.activeInHierarchy)
                return;
            Bubble bubble = _bubbles.Find(b => b.Speaker == speaker);
            if (bubble == null)
            {
                bubble = Make(speaker);
                _bubbles.Add(bubble);
            }
            bubble.Order = ++_order;
            bubble.Remaining = duration;
            bubble.FillImage.color = tone == "hostile" ? Palette.BubbleHostile : Palette.Bubble;
            bubble.Label.text = text;

            // Size the bubble to its wrapped text.
            Vector2 size = bubble.Label.GetPreferredValues(text, BubbleWidth - Padding * 2f, 0f);
            float width = Mathf.Min(size.x, BubbleWidth - Padding * 2f) + Padding * 2f;
            bubble.Frame.sizeDelta = new Vector2(width + 2f, size.y + Padding * 2f + 2f);

            // Never more than four: the oldest makes way.
            while (_bubbles.Count > MaxBubbles)
            {
                Bubble oldest = _bubbles[0];
                foreach (var b in _bubbles)
                    if (b.Order < oldest.Order)
                        oldest = b;
                Drop(oldest);
            }
            Relayout();
        }

        public void Hide(AgentView speaker)
        {
            Bubble bubble = _bubbles.Find(b => b.Speaker == speaker);
            if (bubble != null)
                Drop(bubble);
        }

        Bubble Make(AgentView speaker)
        {
            // A dark frame one pixel bigger than the fill gives the bubble its outline.
            var frame = UiKit.MakePanel("Bubble " + speaker.Agent.Name, transform, Palette.Outline);
            frame.pivot = new Vector2(0.5f, 0f);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            var fill = UiKit.MakePanel("Fill", frame, Palette.Bubble);
            UiKit.Stretch(fill, 1f, 1f, 1f, 1f);
            var label = UiKit.MakeText("Line", fill, "", 8f, Palette.BubbleText, TextAlignmentOptions.Center);
            UiKit.Stretch(label.rectTransform, Padding, Padding, Padding, Padding);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.fontStyle = FontStyles.Bold;
            return new Bubble
            {
                Speaker = speaker, Frame = frame, Fill = fill, Label = label,
                FillImage = fill.GetComponent<UnityEngine.UI.Image>(),
            };
        }

        void Drop(Bubble bubble)
        {
            _bubbles.Remove(bubble);
            Destroy(bubble.Frame.gameObject);
        }

        void LateUpdate()
        {
            float simDelta = Time.deltaTime * _sim.Clock.CurrentSpeed;
            for (int i = _bubbles.Count - 1; i >= 0; i--)
            {
                var bubble = _bubbles[i];
                bubble.Remaining -= simDelta;
                if (bubble.Remaining <= 0f || bubble.Speaker == null)
                    Drop(bubble);
            }
            Relayout();
        }

        void Position(Bubble bubble)
        {
            Vector3 screen = _camera.WorldToScreenPoint(bubble.Speaker.Visual.BubbleAnchor.position);
            bool visible = screen.z > 0f && bubble.Speaker != Muted;
            if (bubble.Frame.gameObject.activeSelf != visible)
                bubble.Frame.gameObject.SetActive(visible);
            if (!visible)
                return;
            // A camera-space canvas (a frame grab) needs that camera. Null is only right for overlay.
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rect, screen, UiKit.EventCamera(_rect, _camera), out Vector2 local);
            bubble.Spot.SpeakerX = local.x;
            Vector2 half = _rect.rect.size * 0.5f;
            Vector2 size = bubble.Frame.sizeDelta;
            local.y += Lift + 10f; // clear of the name label
            local.x = Mathf.Clamp(local.x, -half.x + size.x * 0.5f + SideMargin, half.x - size.x * 0.5f - SideMargin);
            local.y = Mathf.Clamp(local.y, -half.y + BottomMargin, half.y - TopMargin - size.y);
            bubble.Frame.anchoredPosition = local;
            DropBelow("StatusBar", bubble);
            DropBelow(EpisodeBar.Name, bubble);
            DropBelow(EpisodeNote.Name, bubble);
            DropBelow("SetButton", bubble);
            local = bubble.Frame.anchoredPosition;
            local.y = Mathf.Clamp(local.y, -half.y + BottomMargin, half.y - TopMargin - size.y);
            bubble.Frame.anchoredPosition = local;
        }

        /// <summary>Keep the bubble under the clock and the set label when a head is in that corner.</summary>
        void DropBelow(string chromeName, Bubble bubble)
        {
            var chrome = _rect.parent != null ? _rect.parent.Find(chromeName) as RectTransform : null;
            if (chrome == null || !chrome.gameObject.activeInHierarchy)
                return;
            var bubbleCorners = new Vector3[4];
            var chromeCorners = new Vector3[4];
            bubble.Frame.GetWorldCorners(bubbleCorners);
            chrome.GetWorldCorners(chromeCorners);
            float bubbleLeft = bubbleCorners[0].x;
            float bubbleRight = bubbleCorners[2].x;
            float bubbleTop = bubbleCorners[1].y;
            float chromeLeft = chromeCorners[0].x;
            float chromeRight = chromeCorners[2].x;
            float chromeBottom = chromeCorners[0].y;
            if (bubbleLeft >= chromeRight || bubbleRight <= chromeLeft || bubbleTop <= chromeBottom + 2f)
                return;
            float drop = bubbleTop - chromeBottom + 4f;
            Vector3 localDrop = _rect.InverseTransformVector(new Vector3(0f, -drop, 0f));
            bubble.Frame.anchoredPosition += new Vector2(0f, localDrop.y);
        }
    }
}
