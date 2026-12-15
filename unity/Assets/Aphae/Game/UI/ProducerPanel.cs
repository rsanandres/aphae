using System.Collections.Generic;
using System.Text;
using Aphae.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aphae.Game
{
    /// <summary>
    /// The producer's three moves. The whole look lives in this file: the button,
    /// the panel, and the stand-in place card, note and star. Mr UI restyles it here.
    /// </summary>
    public sealed class ProducerPanel : MonoBehaviour
    {
        // --- Look. Sizes are in the 640x360 HUD space. ---

        const float ButtonX = 6f, ButtonY = 6f, ButtonW = 78f, ButtonH = 18f;
        const float PanelX = 6f, PanelY = 28f, PanelW = 228f, PanelH = 286f;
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
        RectTransform _window;
        TMP_Text _moves, _forecast, _history;
        readonly List<MoveChip> _movesChips = new List<MoveChip>();
        readonly List<PersonChip> _people = new List<PersonChip>();
        RectTransform _peopleRoot;

        public bool Open => _window != null && _window.gameObject.activeSelf;
        public string ForecastText => _forecast != null ? _forecast.text : "";
        public string HistoryText => _history != null ? _history.text : "";
        public string MovesText => _moves != null ? _moves.text : "";
        public RectTransform ButtonRect { get; private set; }
        public RectTransform WindowRect => _window;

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
            RebuildPeople();
            Refresh();
        }

        public void SetOpen(bool open)
        {
            _window.gameObject.SetActive(open);
            if (open)
                Refresh();
        }

        public void Choose(ProducerMove move)
        {
            _move = move;
            if (move == ProducerMove.PickStar)
                _b = null;
            Refresh();
        }

        public void Pick(AgentSim agent)
        {
            if (agent == null || _sim == null || !InCast(agent))
                return;
            if (_move == ProducerMove.PickStar)
            {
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
            if (_sim == null || _sim.Producer == null || _a == null)
                return;
            if (_move != ProducerMove.PickStar && _b == null)
                return;
            _sim.Producer.Issue(_move, _a, _b);
            Refresh();
        }

        void LateUpdate() => Refresh();

        // --- Building. Every colour, size and anchor for this screen is below. ---

        void Build(Simulation sim)
        {
            _sim = sim;
            var root = (RectTransform)transform;
            UiKit.Stretch(root);

            ButtonRect = Face("ProducerButton", root, ButtonFace, true);
            UiKit.Anchor(ButtonRect, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            ButtonRect.anchoredPosition = new Vector2(ButtonX, ButtonY);
            ButtonRect.sizeDelta = new Vector2(ButtonW, ButtonH);
            var buttonLabel = UiKit.MakeText("Label", ButtonRect, "Producer", 10f, Palette.UiText, TextAlignmentOptions.Center);
            UiKit.Stretch(buttonLabel.rectTransform, 4f, 0f, 4f, 0f);
            var button = ButtonRect.gameObject.AddComponent<Button>();
            button.targetGraphic = ButtonRect.GetComponent<Image>();
            button.onClick.AddListener(() => SetOpen(!Open));

            _window = Face("ProducerWindow", root, Palette.UiPanel, true);
            UiKit.Anchor(_window, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            _window.anchoredPosition = new Vector2(PanelX, PanelY);
            _window.sizeDelta = new Vector2(PanelW, PanelH);
            _window.gameObject.SetActive(false);

            var title = UiKit.MakeText("Title", _window, "Producer", 11f, Palette.UiText, TextAlignmentOptions.MidlineLeft);
            Place(title.rectTransform, 8f, -6f, 110f, 16f);
            _moves = UiKit.MakeText("MovesLeft", _window, "", 9f, Palette.WarmYellow, TextAlignmentOptions.MidlineRight);
            Place(_moves.rectTransform, 110f, -6f, 110f, 16f);

            AddMove(ProducerMove.SeatRivals, "Rivals", 0, PlaceCard);
            AddMove(ProducerMove.PlantRumour, "Rumour", 1, Note);
            AddMove(ProducerMove.PickStar, "Star", 2, StarMark);

            _peopleRoot = UiKit.MakeRect("People", _window);
            UiKit.Anchor(_peopleRoot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            _peopleRoot.anchoredPosition = new Vector2(0f, -66f);
            _peopleRoot.sizeDelta = new Vector2(PanelW, 40f);

            _forecast = UiKit.MakeText("Forecast", _window, "", 8f, Palette.UiText, TextAlignmentOptions.TopLeft);
            _forecast.textWrappingMode = TextWrappingModes.Normal;
            Place(_forecast.rectTransform, 8f, -108f, PanelW - 16f, 56f);

            var ask = Face("Ask", _window, Palette.WarmYellow, true);
            Place(ask, 8f, -168f, 64f, 18f);
            var askLabel = UiKit.MakeText("Label", ask, "Ask", 9f, Ink, TextAlignmentOptions.Center);
            UiKit.Stretch(askLabel.rectTransform, 2f, 0f, 2f, 0f);
            var askButton = ask.gameObject.AddComponent<Button>();
            askButton.targetGraphic = ask.GetComponent<Image>();
            askButton.onClick.AddListener(Ask);

            var last = UiKit.MakeText("LastHeading", _window, "Last", 8f, Palette.UiTextDim, TextAlignmentOptions.MidlineLeft);
            Place(last.rectTransform, 8f, -190f, 80f, 12f);
            _history = UiKit.MakeText("History", _window, "", 7f, Palette.UiText, TextAlignmentOptions.TopLeft);
            _history.textWrappingMode = TextWrappingModes.Normal;
            _history.overflowMode = TextOverflowModes.Truncate;
            Place(_history.rectTransform, 8f, -204f, PanelW - 16f, 74f);

            RebuildPeople();
            Refresh();
        }

        void AddMove(ProducerMove move, string word, int index, System.Action<RectTransform> icon)
        {
            var face = Face("Move" + move, _window, MoveOff, true);
            Place(face, 8f + index * 72f, -26f, 68f, 36f);
            icon(face);
            var label = UiKit.MakeText("Label", face, word, 8f, Palette.UiText, TextAlignmentOptions.Bottom);
            UiKit.Stretch(label.rectTransform, 2f, 2f, 2f, 2f);
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face.GetComponent<Image>();
            var chip = new MoveChip { Move = move, Face = face.GetComponent<Image>(), Label = label };
            _movesChips.Add(chip);
            button.onClick.AddListener(() => Choose(move));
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
            var slip = UiKit.MakePanel("Note", parent, Paper);
            UiKit.Anchor(slip, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            slip.anchoredPosition = new Vector2(0f, -3f);
            slip.sizeDelta = new Vector2(16f, 14f);
            var corner = UiKit.MakePanel("Corner", slip, Palette.MidGray);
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
                var label = UiKit.MakeText("Label", face, agent.Name, 7f, Palette.UiText, TextAlignmentOptions.Center);
                UiKit.Stretch(label.rectTransform, 1f, 0f, 1f, 0f);
                var button = face.gameObject.AddComponent<Button>();
                button.targetGraphic = face.GetComponent<Image>();
                var chip = new PersonChip { Agent = agent, Face = face.GetComponent<Image>(), Label = label };
                _people.Add(chip);
                var picked = agent;
                button.onClick.AddListener(() => Pick(picked));
            }
        }

        void Refresh()
        {
            if (_moves == null || _sim == null || _sim.Producer == null)
                return;
            _moves.text = _sim.Producer.MovesLeft + " left today";
            _forecast.text = _sim.Producer.Forecast(_move, _a, _b);
            var notes = _sim.Producer.Notes;
            var text = new StringBuilder();
            int shown = 0;
            for (int i = notes.Count - 1; i >= 0 && shown < 3; i--, shown++)
            {
                if (shown > 0)
                    text.Append('\n');
                text.Append(notes[i].Text);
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
        }

        bool InCast(AgentSim agent)
        {
            foreach (var other in _sim.Agents)
                if (other == agent)
                    return true;
            return false;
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
