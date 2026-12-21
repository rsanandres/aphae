using System.Collections.Generic;
using System.Text;
using Aphae.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aphae.Game
{
    /// <summary>
    /// Producer moves, their forecasts and the result strip. Booth questions have their own page.
    /// </summary>
    public sealed partial class ProducerPanel : MonoBehaviour
    {
        // --- Look. Sizes are in the 640x360 HUD space. ---

        const float Margin = 6f, ButtonW = 78f, ButtonH = 18f, Gap = 4f;
        const float PanelW = 228f, PanelH = 286f, TopReserve = 28f;
        const float ResultSeconds = 6f, ResultW = 228f;
        // Inspector on the left plus this panel on the right, with a gap between them.
        const float BothFitWidth = AgentInspector.Width + PanelW + Margin * 3f;
        static readonly Color ButtonFace = Palette.UiPanel;
        static readonly Color MoveOff = Palette.DarkGray;
        static readonly Color MoveOn = Palette.Cream;
        static readonly Color PersonOff = Palette.DarkGray;
        static readonly Color PersonA = Palette.WarmYellow;
        static readonly Color PersonB = Palette.Orange;
        static readonly Color Ink = Palette.Outline;
        static readonly Color Paper = Palette.Cream;
        static readonly Color Seat = Palette.Cushion;
        static readonly Color Star = Palette.WarmYellow;

        sealed class MoveChip
        {
            public ProducerMove Move;
            public Image Face;
            public TMP_Text Label;
        }

        sealed class PersonChip
        {
            public AgentSim Agent;
            public Image Face;
            public TMP_Text Label;
        }

        Simulation _sim;
        ProducerMove _move = ProducerMove.SeatRivals;
        AgentSim _a, _b;
        RectTransform _window, _result;
        TMP_Text _moves, _forecast, _history, _resultLines;
        sealed class Turn
        {
            public ProducerNote Note;
            public ResultStrip Strip;
            public float InHistory;
            public int HistoryEnd;
        }

        readonly List<Turn> _turns = new List<Turn>();
        int _nextNote;
        readonly List<MoveChip> _movesChips = new List<MoveChip>();
        readonly List<PersonChip> _people = new List<PersonChip>();
        RectTransform _peopleRoot;
        RectTransform _askRect, _cancelRect;

        public bool Open => _window != null && _window.gameObject.activeSelf;
        public string ForecastText => _forecast != null ? _forecast.text : "";
        public string HistoryText => _history != null ? _history.text : "";
        public string MovesText => _moves != null ? _moves.text : "";
        public RectTransform ButtonRect { get; private set; }
        public RectTransform WindowRect => _window;

        /// <summary>How much of the right edge the button, or the open panel, keeps clear for other UI.</summary>
        public float RightReserve => (Open ? PanelW : ButtonW) + Margin * 2f;
        public float NoticeReserve => _turns.Count > 0 ? ResultW + Margin * 2f : RightReserve;

        public static ProducerPanel Create(Transform parent, Simulation sim)
        {
            var go = new GameObject("Producer", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var panel = go.AddComponent<ProducerPanel>();
            panel.Build(sim);
            return panel;
        }

        public void Rebind(Simulation sim)
        {
            _sim = sim;
            _a = null;
            _b = null;
            ResetQuestion();
            DismissResult();
            RebuildPeople();
            Refresh();
            ApplyLayout();
        }

        public void SetOpen(bool open)
        {
            _window.gameObject.SetActive(open);
            if (open)
                Refresh();
            ApplyLayout();
        }

        public void Choose(ProducerMove move)
        {
            _move = move;
            ResetQuestion();
            if (move == ProducerMove.PickStar || move == ProducerMove.Booth)
                _b = null;
            Refresh();
        }

        public void Pick(AgentSim agent)
        {
            if (agent == null || _sim == null || !InCast(agent))
                return;
            if (_move == ProducerMove.PickStar || _move == ProducerMove.Booth)
            {
                _selected = null;
                _logSize = -1;
                _a = _a == agent ? null : agent;
                _b = null;
            }
            else if (_a == null || _a == agent)
                _a = _a == agent ? null : agent;
            else if (_b == agent)
                _b = null;
            else
                _b = agent;
            Refresh();
        }

        public void Ask()
        {
            if (_sim == null || _sim.Producer == null || _sim.Producer.MovesLeft <= 0)
                return;
            if (_a == null)
                return;
            if (_move == ProducerMove.Booth)
            {
                Call();
                return;
            }
            if (_move != ProducerMove.PickStar && _b == null)
                return;
            int before = _sim.Producer.Notes.Count;
            _sim.Producer.Issue(_move, _a, _b);
            if (_sim.Producer.Notes.Count > before)
                SetOpen(false);
            Refresh();
            ApplyLayout();
        }

        public void CancelMove()
        {
            if (_sim == null || _sim.Producer == null || _sim.Producer.WaitingCount <= 0)
                return;
            if (_sim.Producer.Cancel())
            {
                var notes = _sim.Producer.Notes;
                Refresh(Open ? notes[notes.Count - 1] : null);
            }
        }

        void LateUpdate()
        {
            if (_turns.Count > 0 && ProducerReadable())
            {
                if (Open && _history.gameObject.activeSelf)
                    ReadHistory(Time.unscaledDeltaTime);
                else if (_result.gameObject.activeSelf)
                    _turns[0].Strip.Advance(Time.unscaledDeltaTime, true);
            }
            Refresh();
            ApplyLayout();
        }

        /// <summary>The wrap takes the whole screen. A line from before it must not come back with the HUD.</summary>
        public void DismissResult()
        {
            _nextNote = _sim?.Producer?.Notes.Count ?? 0;
            _turns.Clear();
            _resultLines.text = "";
            _result.gameObject.SetActive(false);
        }

        // --- Building. Every colour, size and anchor for this screen is below. ---

        void Build(Simulation sim)
        {
            _sim = sim;
            var root = (RectTransform)transform;
            UiKit.Stretch(root);

            ButtonRect = Face("ProducerButton", root, ButtonFace, true);
            ButtonRect.sizeDelta = new Vector2(ButtonW, ButtonH);
            var buttonLabel = UiKit.MakeText("Label", ButtonRect, "Producer", 10f, Palette.UiText, TextAlignmentOptions.Center);
            UiKit.Stretch(buttonLabel.rectTransform, 4f, 0f, 4f, 0f);
            Wire(ButtonRect, () => SetOpen(!Open));

            _result = Face("Result", root, Ink, false);
            _result.sizeDelta = new Vector2(ResultW, 18f);
            _resultLines = UiKit.MakeText("Lines", _result, "", 9f, Palette.UiText, TextAlignmentOptions.TopLeft);
            _resultLines.textWrappingMode = TextWrappingModes.Normal;
            _resultLines.overflowMode = TextOverflowModes.Truncate;
            UiKit.Stretch(_resultLines.rectTransform, 4f, 3f, 4f, 3f);
            _result.gameObject.SetActive(false);

            _window = Face("ProducerWindow", root, Ink, true);
            _window.sizeDelta = new Vector2(PanelW, PanelH);
            _window.gameObject.AddComponent<RectMask2D>();
            _window.gameObject.SetActive(false);

            var title = UiKit.MakeText("Title", _window, "Producer", 11f, Palette.UiText, TextAlignmentOptions.MidlineLeft);
            Place(title.rectTransform, 8f, -6f, 110f, 16f);
            _moves = UiKit.MakeText("MovesLeft", _window, "", 9f, Palette.WarmYellow, TextAlignmentOptions.MidlineRight);
            Place(_moves.rectTransform, 110f, -6f, 110f, 16f);

            AddMove(ProducerMove.SeatRivals, "Rivals", 0, PlaceCard);
            AddMove(ProducerMove.PlantRumour, "Rumour", 1, Note);
            AddMove(ProducerMove.PickStar, "Star", 2, StarMark);
            AddMove(ProducerMove.Booth, "Booth", 3, BoothMark);

            _peopleRoot = UiKit.MakeRect("People", _window);
            UiKit.Anchor(_peopleRoot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            _peopleRoot.anchoredPosition = new Vector2(0f, -66f);
            _peopleRoot.sizeDelta = new Vector2(PanelW, 40f);

            _forecast = UiKit.MakeText("Forecast", _window, "", 8f, Palette.UiText, TextAlignmentOptions.TopLeft);
            _forecast.textWrappingMode = TextWrappingModes.Normal;
            Place(_forecast.rectTransform, 8f, -108f, PanelW - 16f, 56f);

            _askRect = Face("Ask", _window, Palette.WarmYellow, true);
            Place(_askRect, 8f, -168f, 64f, 18f);
            var askLabel = UiKit.MakeText("Label", _askRect, "Ask", 9f, Ink, TextAlignmentOptions.Center);
            UiKit.Stretch(askLabel.rectTransform, 2f, 0f, 2f, 0f);
            Wire(_askRect, Ask);
            _cancelRect = Face("Cancel", _window, Palette.UiPanel, true);
            Place(_cancelRect, 78f, -168f, 64f, 18f);
            var cancelLabel = UiKit.MakeText("Label", _cancelRect, "Cancel", 9f, Palette.UiText, TextAlignmentOptions.Center);
            UiKit.Stretch(cancelLabel.rectTransform, 2f, 0f, 2f, 0f);
            Wire(_cancelRect, CancelMove);

            _last = UiKit.MakeText("LastHeading", _window, "Last", 8f, Palette.UiTextDim, TextAlignmentOptions.MidlineLeft);
            Place(_last.rectTransform, 8f, -190f, 80f, 12f);
            _history = UiKit.MakeText("History", _window, "", 7f, Palette.UiText, TextAlignmentOptions.TopLeft);
            _history.textWrappingMode = TextWrappingModes.Normal;
            _history.overflowMode = TextOverflowModes.Truncate;
            Place(_history.rectTransform, 8f, -204f, PanelW - 16f, 74f);

            BuildQuestions();
            RebuildPeople();
            DismissResult();
            Refresh();
            ApplyLayout();
        }

        void AddMove(ProducerMove move, string word, int index, System.Action<RectTransform> icon)
        {
            var face = Face("Move" + move, _window, MoveOff, true);
            Place(face, 8f + index * 54f, -26f, 50f, 36f);
            icon(face);
            var label = UiKit.MakeText("Label", face, word, 8f, Palette.UiText, TextAlignmentOptions.Bottom);
            UiKit.Stretch(label.rectTransform, 2f, 2f, 2f, 2f);
            var chip = new MoveChip { Move = move, Face = face.GetComponent<Image>(), Label = label };
            _movesChips.Add(chip);
            Wire(face, () => Choose(move));
        }

        // A place card: a slip of paper with two seats on it.
        static void PlaceCard(RectTransform parent)
        {
            var card = UiKit.MakePanel("PlaceCard", parent, Paper);
            UiKit.Anchor(card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            card.anchoredPosition = new Vector2(0f, -3f);
            card.sizeDelta = new Vector2(28f, 14f);
            var left = UiKit.MakePanel("Seat", card, Seat);
            UiKit.Anchor(left, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            left.anchoredPosition = new Vector2(4f, 0f);
            left.sizeDelta = new Vector2(8f, 8f);
            var right = UiKit.MakePanel("Seat", card, Seat);
            UiKit.Anchor(right, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            right.anchoredPosition = new Vector2(-4f, 0f);
            right.sizeDelta = new Vector2(8f, 8f);
        }

        // A note: a folded slip. The dark square is the turned corner.
        static void Note(RectTransform parent)
        {
            var slip = UiKit.MakePanel("Note", parent, Seat);
            UiKit.Anchor(slip, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            slip.anchoredPosition = new Vector2(0f, -3f);
            slip.sizeDelta = new Vector2(16f, 14f);
            var corner = UiKit.MakePanel("Corner", slip, Star);
            UiKit.Anchor(corner, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f));
            corner.anchoredPosition = Vector2.zero;
            corner.sizeDelta = new Vector2(5f, 5f);
        }

        // A star, from a square turned on its corner.
        static void StarMark(RectTransform parent)
        {
            var gem = UiKit.MakePanel("Star", parent, Star);
            UiKit.Anchor(gem, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f));
            gem.anchoredPosition = new Vector2(0f, -11f);
            gem.sizeDelta = new Vector2(10f, 10f);
            gem.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        void RebuildPeople()
        {
            for (int i = _people.Count - 1; i >= 0; i--)
                Destroy(_people[i].Face.gameObject);
            _people.Clear();
            if (_sim == null || _peopleRoot == null)
                return;
            for (int i = 0; i < _sim.Agents.Count; i++)
            {
                var agent = _sim.Agents[i];
                int col = i % 4, row = i / 4;
                var face = Face("Person " + agent.Id, _peopleRoot, PersonOff, true);
                Place(face, 8f + col * 54f, -row * 18f, 50f, 16f);
                var label = UiKit.MakeText("Label", face, CastNames.Of(agent), 7f, Palette.UiText, TextAlignmentOptions.Center);
                UiKit.Stretch(label.rectTransform, 1f, 0f, 1f, 0f);
                var chip = new PersonChip { Agent = agent, Face = face.GetComponent<Image>(), Label = label };
                _people.Add(chip);
                var picked = agent;
                Wire(face, () => Pick(picked));
            }
        }

        void Refresh(ProducerNote acknowledged = null)
        {
            if (_moves == null || _sim == null || _sim.Producer == null)
                return;
            _moves.text = _sim.Producer.MovesLeft + " left today";
            if (_move != ProducerMove.Booth)
                _forecast.text = _sim.Producer.Forecast(_move, _a, _b);
            var notes = _sim.Producer.Notes;
            UpdateTurns(notes, acknowledged);
            foreach (var turn in _turns)
                turn.HistoryEnd = -1;
            var text = new StringBuilder();
            int shown = 0;
            for (int i = notes.Count - 1; i >= 0 && shown < 3; i--, shown++)
            {
                if (shown > 0)
                    text.Append('\n');
                text.Append(notes[i].Text);
                foreach (var turn in _turns)
                    if (turn.Note == notes[i])
                        turn.HistoryEnd = text.Length;
            }
            _history.text = text.ToString();

            foreach (var chip in _movesChips)
            {
                bool on = chip.Move == _move;
                chip.Face.color = on ? MoveOn : MoveOff;
                chip.Label.color = on ? Ink : Palette.UiText;
            }
            foreach (var chip in _people)
            {
                bool first = chip.Agent == _a, second = chip.Agent == _b;
                chip.Face.color = first ? PersonA : second ? PersonB : PersonOff;
                chip.Label.color = first || second ? Ink : Palette.UiText;
            }
            RefreshQuestions();
            PaintLive(_askRect, _sim.Producer.MovesLeft > 0, Palette.WarmYellow, Ink);
            PaintLive(_cancelRect, _sim.Producer.WaitingCount > 0, Palette.UiPanel, Palette.UiText);
        }

        // The strip keeps each note's own time. Cancel acknowledges the refund in
        // Last and withdraws only the waiting prompts for that particular request.
        void UpdateTurns(IReadOnlyList<ProducerNote> notes, ProducerNote acknowledged)
        {
            while (_nextNote < notes.Count)
            {
                var note = notes[_nextNote++];
                if (note == acknowledged)
                    continue;
                var turn = new Turn { Note = note };
                turn.Strip.Show(ResultSeconds);
                _turns.Add(turn);
            }
            _turns.RemoveAll(turn => turn.Note.CancelledWait || !turn.Strip.Showing);
            _resultLines.text = _turns.Count > 0 ? _turns[0].Note.Text : "";
        }

        // A glance at Last must not consume an unread turn. A full reading
        // there counts, but only for lines that fit and remain visible.
        void ReadHistory(float seconds)
        {
            foreach (var turn in _turns)
            {
                if (turn.HistoryEnd < 0 || (_history.isTextTruncated && turn.HistoryEnd > _history.textInfo.characterCount))
                    continue;
                turn.InHistory += seconds;
                if (turn.InHistory >= ResultSeconds)
                    turn.Strip = default;
            }
        }

        static void PaintLive(RectTransform face, bool live, Color on, Color ink)
        {
            if (face == null)
                return;
            var button = face.GetComponent<Button>();
            if (button != null)
                button.interactable = live;
            var image = face.GetComponent<Image>();
            if (image != null)
                image.color = live ? on : MoveOff;
            var label = face.GetComponentInChildren<TMP_Text>();
            if (label != null)
                label.color = live ? ink : Palette.UiTextDim;
        }

        bool InCast(AgentSim agent)
        {
            foreach (var other in _sim.Agents)
                if (other == agent)
                    return true;
            return false;
        }

        /// <summary>
        /// Button at the bottom right, panel opening upward from it.
        /// On a screen too narrow for this panel and the info panel together, the info panel waits until this one closes.
        /// </summary>
        public void ApplyLayout()
        {
            var root = (RectTransform)transform;
            float width = root.rect.width;
            float height = root.rect.height;
            if (width < 1f || height < 1f || ButtonRect == null || _window == null)
                return;

            var bottomRight = new Vector2(1f, 0f);
            UiKit.Anchor(ButtonRect, bottomRight, bottomRight, bottomRight);
            ButtonRect.anchoredPosition = new Vector2(-Margin, Margin);
            ButtonRect.sizeDelta = new Vector2(ButtonW, ButtonH);

            float panelBottom = Margin + ButtonH + Gap;
            float room = height - TopReserve - panelBottom;
            float panelH = Mathf.Min(PanelH, Mathf.Max(120f, room));
            UiKit.Anchor(_window, bottomRight, bottomRight, bottomRight);
            _window.anchoredPosition = new Vector2(-Margin, panelBottom);
            _window.sizeDelta = new Vector2(PanelW, panelH);

            var overlay = transform.parent != null ? transform.parent.GetComponentInChildren<ConfessionOverlay>(true) : null;
            var inspector = transform.parent != null ? transform.parent.GetComponentInChildren<AgentInspector>(true) : null;
            if (inspector != null)
            {
                bool caption = overlay != null && overlay.CaptionNeedsLeftClear(width, RightReserve);
                inspector.HoldAside(Open && (width < BothFitWidth || caption));
            }
            PlaceResult(overlay, height);
        }

        // The line is hidden in a close-up, under the pause menu, and behind an episode card. Those seconds do not count.
        bool ProducerReadable()
        {
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
                return false;
            var group = GetComponent<CanvasGroup>();
            if (group != null && group.alpha <= 0.01f)
                return false;
            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null && !canvas.enabled)
                return false;
            var root = GetComponentInParent<GameRoot>();
            if (root == null)
                return true;
            if (root.Shell != null && root.Shell.MenuUp)
                return false;
            return root.Episode == null || !root.Episode.CardUp;
        }

        // One or two lines just above the button. A caption or the booth button pushes it up, and only while it is there.
        void PlaceResult(ConfessionOverlay overlay, float screenHeight)
        {
            if (_result == null)
                return;
            bool show = _turns.Count > 0 && !Open && ProducerReadable();
            if (_result.gameObject.activeSelf != show)
                _result.gameObject.SetActive(show);
            if (!show)
                return;

            float preferred = 12f;
            if (_resultLines != null && !string.IsNullOrEmpty(_resultLines.text))
                preferred = _resultLines.GetPreferredValues(_resultLines.text, ResultW - 8f, 0f).y;
            float box = Mathf.Max(preferred + 6f, 16f);
            var corner = new Vector2(1f, 0f);
            UiKit.Anchor(_result, corner, corner, corner);
            _result.sizeDelta = new Vector2(ResultW, box);
            _result.anchoredPosition = new Vector2(-Margin, Margin + ButtonH + Gap);
            if (overlay != null)
                LiftAbove(_result, screenHeight, overlay.Caption, overlay.Prompt);
        }

        void LiftAbove(RectTransform strip, float screenHeight, params RectTransform[] blockers)
        {
            float limit = screenHeight - TopReserve - strip.sizeDelta.y;
            for (int pass = 0; pass < 4; pass++)
            {
                if (strip.anchoredPosition.y >= limit - 0.5f)
                    return;
                var mine = WorldOf(strip);
                float lift = 0f;
                foreach (var blocker in blockers)
                {
                    if (blocker == null || !blocker.gameObject.activeInHierarchy)
                        continue;
                    var block = WorldOf(blocker);
                    if (!mine.Overlaps(block))
                        continue;
                    float need = block.yMax - mine.yMin + 3f;
                    if (need > lift)
                        lift = need;
                }
                if (lift <= 0.5f)
                    return;
                float scale = Mathf.Abs(strip.lossyScale.y);
                if (scale < 0.001f)
                    return;
                float next = Mathf.Min(limit, strip.anchoredPosition.y + lift / scale);
                if (next <= strip.anchoredPosition.y + 0.5f)
                    return;
                strip.anchoredPosition = new Vector2(strip.anchoredPosition.x, next);
            }
        }

        static Rect WorldOf(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        // A click must not leave the button selected, or the next Enter presses it again.
        // No navigation, or W and D would move the selection while they pan the camera.
        static void Wire(RectTransform face, UnityEngine.Events.UnityAction action)
        {
            var button = face.gameObject.GetComponent<Button>();
            if (button == null)
                button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face.GetComponent<Image>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(null);
                action();
            });
        }

        static RectTransform Face(string name, Transform parent, Color color, bool raycast)
        {
            var rect = UiKit.MakePanel(name, parent, color);
            rect.GetComponent<Image>().raycastTarget = raycast;
            return rect;
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            UiKit.Anchor(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
