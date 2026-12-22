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
    /// Whose turn it is, and which lines small talk cannot take away, is in <see cref="BubbleTurns"/>.
    /// Where they would cover each other, <see cref="BubbleLayout"/> moves them.
    /// Port of scenes/ui/speech_bubble_layer.gd.
    /// </summary>
    public sealed class SpeechBubbleLayer : MonoBehaviour
    {
        public const int MaxBubbles = BubbleTurns.Most;
        const float BubbleWidth = 150f, Padding = 5f, TopMargin = 24f, BottomMargin = 34f, SideMargin = 6f, Lift = 8f;

        sealed class Bubble
        {
            public AgentView Speaker;
            public RectTransform Frame, Fill;
            public UnityEngine.UI.Image FillImage;
            public TMP_Text Label;
            public BubbleLine Line;
            public readonly BubbleLayout.Item Spot = new BubbleLayout.Item();
        }

        static readonly string[] Panels = { "StatusBar", EpisodeBar.Name, EpisodeNote.Name, LiveStarTab.PanelName, "SetButton", "DuetButton", "AgentInspector/Panel", "Confession/ConfessionPrompt", "Confession/ConfessionCaption", "Producer/ProducerButton", "Producer/ProducerWindow", "Producer/Result" };

        Simulation _sim;
        Camera _camera;
        RectTransform _rect;
        readonly List<Bubble> _bubbles = new List<Bubble>();
        readonly BubbleTurns _turns = new BubbleTurns();
        readonly BubbleLayout _layout = new BubbleLayout();
        readonly List<BubbleLayout.Item> _spots = new List<BubbleLayout.Item>();
        readonly List<Rect> _panels = new List<Rect>();
        readonly Vector3[] _corners = new Vector3[4], _bubbleCorners = new Vector3[4];

        public int VisibleCount => _bubbles.Count;
        /// <summary>
        /// Someone whose line is shown elsewhere. Their bubble keeps its time but is not drawn,
        /// unless it is a line that matters and not one from the booth.
        /// </summary>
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
            _turns.Clear();
            ShowWhatIsUp();
            _sim = sim;
        }

        /// <summary>Show small talk over a speaker for a number of game-scaled seconds. It is left out if they are saying something that matters.</summary>
        public void Show(AgentView speaker, string text, float duration, string tone = "") =>
            Say(new BubbleLine { Speaker = speaker, Text = text, Seconds = duration, Tone = tone });

        /// <summary>Show a line that matters: it has all of its time, after the one before it if need be.</summary>
        /// <param name="part">The talk or the confession it belongs to, if any.</param>
        public void ShowInFull(AgentView speaker, string text, float duration, string tone = "", object part = null) =>
            Say(new BubbleLine { Speaker = speaker, Text = text, Seconds = duration, Tone = tone, Matters = true, Part = part });

        public void ShowReply(AgentView speaker, string text, float duration, bool warm) =>
            Say(new BubbleLine { Speaker = speaker, Text = text, Seconds = duration,
                Tone = warm ? "warm" : "hostile", Matters = true, Reply = true });

        void Say(BubbleLine line)
        {
            // Hidden with the HUD on the title screen, where a bubble would not count down and
            // TextMeshPro throws when asked to measure a label that has never been active.
            if (!gameObject.activeInHierarchy)
                return;
            _turns.Say(line);
            ShowWhatIsUp();
            Relayout();
        }

        /// <summary>A confession is over, and what was not said of it stays unsaid.</summary>
        public void End(object part, bool saidToTheEnd)
        {
            _turns.End(part, saidToTheEnd);
            ShowWhatIsUp();
        }

        public void Hide(AgentView speaker)
        {
            _turns.Drop(speaker);
            ShowWhatIsUp();
        }

        // A bubble for every line that is up, and for no other.
        void ShowWhatIsUp()
        {
            for (int i = _bubbles.Count - 1; i >= 0; i--)
                if (_turns.UpFor(_bubbles[i].Speaker) == null)
                    Drop(_bubbles[i]);
            foreach (var line in _turns.Up)
            {
                var speaker = (AgentView)line.Speaker;
                Bubble bubble = _bubbles.Find(b => b.Speaker == speaker);
                if (bubble == null)
                {
                    bubble = Make(speaker);
                    _bubbles.Add(bubble);
                }
                if (bubble.Line != line)
                    Write(bubble, line);
            }
        }

        static void Write(Bubble bubble, BubbleLine line)
        {
            bubble.Line = line;
            bubble.FillImage.color = line.Tone == "hostile" ? Palette.BubbleHostile : line.Reply ? Palette.WarmYellow : Palette.Bubble;
            bubble.Label.text = line.Text;

            // Size the bubble to its wrapped text.
            Vector2 size = bubble.Label.GetPreferredValues(line.Text, BubbleWidth - Padding * 2f, 0f);
            float width = Mathf.Min(size.x, BubbleWidth - Padding * 2f) + Padding * 2f;
            bubble.Frame.sizeDelta = new Vector2(width + 2f, size.y + Padding * 2f + 2f);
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
            // Views go with their set. Nobody is left to say what they had to say.
            for (int i = _turns.Up.Count - 1; i >= 0; i--)
                if (i < _turns.Up.Count && (AgentView)_turns.Up[i].Speaker == null)
                    _turns.Drop(_turns.Up[i].Speaker);
            _turns.Tick(Time.deltaTime * _sim.Clock.CurrentSpeed);
            ShowWhatIsUp();
            Relayout();
        }

        void Position(Bubble bubble)
        {
            Vector3 screen = _camera.WorldToScreenPoint(bubble.Speaker.Visual.BubbleAnchor.position);
            bool elsewhere = bubble.Speaker == Muted && (!bubble.Line.Matters || bubble.Line.Part is Confession);
            bool visible = screen.z > 0f && !elsewhere;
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
            DropBelow("DuetButton", bubble);
            local = bubble.Frame.anchoredPosition;
            // Layout protects panels when moving bubbles. Keep even a single
            // bubble's initial position clear of the tab at the foot of the HUD.
            float floor = -half.y + BottomMargin;
            var tab = _rect.parent?.Find(LiveStarTab.PanelName) as RectTransform;
            if (tab != null && tab.gameObject.activeInHierarchy)
            {
                tab.GetWorldCorners(_corners);
                Vector2 right = _rect.InverseTransformPoint(_corners[2]);
                if (local.x - size.x * 0.5f < right.x)
                    floor = Mathf.Max(floor, right.y + BubbleLayout.Gap);
            }
            local.y = Mathf.Clamp(local.y, floor, half.y - TopMargin - size.y);
            bubble.Frame.anchoredPosition = local;
        }

        /// <summary>Keep the bubble under the clock and the set label when a head is in that corner.</summary>
        void DropBelow(string chromeName, Bubble bubble)
        {
            var chrome = _rect.parent != null ? _rect.parent.Find(chromeName) as RectTransform : null;
            if (chrome == null || !chrome.gameObject.activeInHierarchy)
                return;
            bubble.Frame.GetWorldCorners(_bubbleCorners);
            chrome.GetWorldCorners(_corners);
            float bubbleLeft = _bubbleCorners[0].x;
            float bubbleRight = _bubbleCorners[2].x;
            float bubbleTop = _bubbleCorners[1].y;
            float chromeLeft = _corners[0].x;
            float chromeRight = _corners[2].x;
            float chromeBottom = _corners[0].y;
            if (bubbleLeft >= chromeRight || bubbleRight <= chromeLeft || bubbleTop <= chromeBottom + 2f)
                return;
            float drop = bubbleTop - chromeBottom + 4f;
            Vector3 localDrop = _rect.InverseTransformVector(new Vector3(0f, -drop, 0f));
            bubble.Frame.anchoredPosition += new Vector2(0f, localDrop.y);
        }
    }
}
