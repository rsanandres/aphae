using System.Collections.Generic;
using Aphae.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aphae.Game
{
    public sealed partial class ProducerPanel
    {
        TMP_Text _last, _source, _quote, _hint, _callLabel;
        RectTransform _questions, _older, _newer, _call;
        readonly Dictionary<BoothQuestion, RectTransform> _choices = new Dictionary<BoothQuestion, RectTransform>();
        readonly List<WitnessBeat> _clips = new List<WitnessBeat>();
        int _logSize = -1;
        string _cannotCall;
        float _explainUntil;
        WitnessBeat _selected;
        BoothQuestion _question = BoothQuestion.Ask;

        static void BoothMark(RectTransform parent)
        {
            var frame = Face("Booth", parent, Palette.Teal, false);
            UiKit.Anchor(frame, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1));
            frame.anchoredPosition = new Vector2(0, -3);
            frame.sizeDelta = new Vector2(24, 16);
            Place(Face("Curtain", frame, Palette.Red, false), 2, -2, 4, 12);
            Place(Face("Curtain", frame, Palette.Red, false), 18, -2, 4, 12);
            Place(Face("Lamp", frame, Star, false), 9, -2, 6, 3);
            Place(Face("Seat", frame, Paper, false), 8, -9, 8, 5);
        }

        void BuildQuestions()
        {
            _questions = UiKit.MakeRect("Questions", _window);
            Place(_questions, 8, -106, 212, 170);
            foreach (var choice in new[] { BoothQuestion.Ask, BoothQuestion.Press, BoothQuestion.Bluff })
            {
                var chip = Face(choice.ToString(), _questions, MoveOff, true);
                Place(chip, _choices.Count * 72, 0, 68, 20);
                var label = UiKit.MakeText("Label", chip, choice.ToString(), 9, Paper, TextAlignmentOptions.Center);
                UiKit.Stretch(label.rectTransform);
                _choices.Add(choice, chip);
                Wire(chip, () =>
                {
                    _question = choice;
                    _selected = null;
                    _logSize = -1;
                    Refresh();
                });
            }
            var card = Face("Cue", _questions, Paper, false);
            Place(card, 0, -25, 212, 78);
            Place(Face("Rule", card, Palette.Teal, false), 0, 0, 212, 3);
            _source = UiKit.MakeText("Source", card, "", 8, Ink, TextAlignmentOptions.MidlineLeft);
            _source.fontStyle = FontStyles.Bold;
            Place(_source.rectTransform, 7, -5, 198, 13);
            _quote = UiKit.MakeText("Quote", card, "", 9, Ink, TextAlignmentOptions.TopLeft);
            _quote.textWrappingMode = TextWrappingModes.Normal;
            _quote.overflowMode = TextOverflowModes.Ellipsis;
            _quote.richText = false;
            Place(_quote.rectTransform, 7, -20, 198, 52);
            _older = Page("Older", 0, 1);
            _newer = Page("Newer", 165, -1);
            _hint = UiKit.MakeText("Hint", _questions, "", 8, Palette.UiText, TextAlignmentOptions.Center);
            _hint.textWrappingMode = TextWrappingModes.Normal;
            Place(_hint.rectTransform, 0, -107, 212, 33);
            _call = Face("Call", _questions, Star, true);
            Place(_call, 0, -144, 212, 23);
            _callLabel = UiKit.MakeText("Label", _call, "", 10, Ink, TextAlignmentOptions.Center);
            UiKit.Stretch(_callLabel.rectTransform);
            Wire(_call, Ask);
        }

        RectTransform Page(string word, float x, int step)
        {
            var button = Face(word, _questions, MoveOff, true);
            Place(button, x, -112, 47, 21);
            var label = UiKit.MakeText("Label", button, word, 8, Paper, TextAlignmentOptions.Center);
            UiKit.Stretch(label.rectTransform);
            Wire(button, () =>
            {
                int index = _clips.IndexOf(_selected) + step;
                if (index >= 0 && index < _clips.Count)
                    _selected = _clips[index];
                Refresh();
            });
            return button;
        }

        void ResetQuestion()
        {
            _explainUntil = 0;
            _question = BoothQuestion.Ask;
            _selected = null;
            _clips.Clear();
            _logSize = -1;
        }

        void RefreshQuestions()
        {
            bool booth = _move == ProducerMove.Booth;
            if (_questions.gameObject.activeSelf != booth)
            {
                _questions.gameObject.SetActive(booth);
                _forecast.gameObject.SetActive(!booth);
                _askRect.gameObject.SetActive(!booth);
                _cancelRect.gameObject.SetActive(!booth);
                _last.gameObject.SetActive(!booth);
                _history.gameObject.SetActive(!booth);
            }
            if (!booth || !Open) return;

            var producer = _sim.Producer;
            int count = _sim.Witnesses.Beats.Count;
            if (_logSize != count)
            {
                _explainUntil = 0;
                _logSize = count;
                _clips.Clear();
                _clips.AddRange(producer.EvidenceFor(_a, _question));
                // A new exchange must never silently replace the selected one.
                if (_selected == null && _clips.Count > 0)
                    _selected = _clips[0];
            }

            foreach (var pair in _choices)
            {
                bool on = pair.Key == _question;
                pair.Value.GetComponent<Image>().color = on ? Palette.Teal : MoveOff;
                pair.Value.GetComponentInChildren<TMP_Text>().color = on ? Palette.White : Palette.UiText;
            }

            bool bluff = _question == BoothQuestion.Bluff;
            int index = _clips.IndexOf(_selected);
            bool page = _clips.Count > 1;
            _older.gameObject.SetActive(page);
            _newer.gameObject.SetActive(page);
            PaintLive(_older, index + 1 < _clips.Count, MoveOff, Paper);
            PaintLive(_newer, index > 0, MoveOff, Paper);
            Place(_hint.rectTransform, page ? 49 : 0, -107, page ? 114 : 212, 33);
            if (bluff)
            {
                _source.text = "NO RECORDING";
                _quote.text = "Claim you have proof. They may call your bluff. You lose " + Producer.BluffCost + " trust either way.";
            }
            else if (index < 0)
            {
                _source.text = _question == BoothQuestion.Ask ? "HEARD RUMOUR" : "WITNESSED MOMENT";
                _quote.text = _a == null ? "Pick someone above to check what you heard."
                    : _question == BoothQuestion.Ask ? "No rumour heard with them yet. Try planting one."
                    : "No recording with them yet. Listen for an exchange in an episode.";
            }
            else
            {
                var beat = _selected;
                string context = beat.Kind == "rumour" ? " about " + CastNames.Of(beat.About)
                    : string.IsNullOrEmpty(beat.Other) ? "" : " to " + CastNames.Of(beat.Other);
                _source.text = "Day " + (1 + (int)(beat.Minutes / 1440)) + "   " + EpisodeData.Time(beat.Minutes)
                    + "   " + CastNames.Of(beat.Who) + context;
                _quote.text = "“" + beat.ObservedLine + "”";
            }
            string block = producer.BoothBlock(_a);
            _hint.text = Time.unscaledTime < _explainUntil ? _cannotCall : block ?? (page ? $"{index + 1} of {_clips.Count}" : bluff ? "A bluff is hard to sell."
                : _question == BoothQuestion.Ask ? "They can answer, dodge or refuse." : "A recording helps them open up.");
            _callLabel.text = "Call " + (_a == null ? "to booth" : CastNames.Of(_a)) + "   ·   1 move";
            PaintLive(_call, block == null && (bluff || index >= 0), Star, Ink);
        }

        void Call()
        {
            if (_question != BoothQuestion.Bluff && _selected == null) return;
            var note = _sim.Producer.CallToBooth(_a, _question, _selected);
            if (note.Outcome == ProducerOutcome.Waiting)
            {
                SetOpen(false);
                ResetQuestion();
            }
            else
            {
                _cannotCall = note.Text;
                _explainUntil = Time.unscaledTime + 3;
            }
            Refresh();
        }
    }
}
