using System.Text;
using Aphae.Core;
using TMPro;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// The "Why" part of the agent panel: the last few reasons the agent
    /// had for what they did, newest first.
    /// </summary>
    public sealed class ReasonList : MonoBehaviour
    {
        public const float Height = 70f;
        const int Shown = 3;

        TMP_Text _text;
        AgentSim _agent;
        Reason _latest;
        int _day;

        public string Text => _text.text;
        /// <summary>The label itself, for layout checks.</summary>
        public TMP_Text Label => _text;

        /// <summary>Fill the bottom <see cref="Height"/> of a panel.</summary>
        public static ReasonList Create(RectTransform panel)
        {
            var rect = UiKit.MakeRect("Why", panel);
            UiKit.Anchor(rect, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, Height);
            var list = rect.gameObject.AddComponent<ReasonList>();

            var heading = UiKit.MakeText("Heading", rect, "Why", 7.5f, Palette.UiTextDim, TextAlignmentOptions.TopLeft);
            UiKit.Stretch(heading.rectTransform, 8f, 0f, 8f, Height - 10f);
            list._text = UiKit.MakeText("Reasons", rect, "", 7f, Palette.UiText, TextAlignmentOptions.TopLeft);
            UiKit.Stretch(list._text.rectTransform, 8f, 11f, 8f, 4f);
            list._text.textWrappingMode = TextWrappingModes.Normal;
            list._text.overflowMode = TextOverflowModes.Ellipsis;
            // Three of the longest reasons, each with its day, need slightly smaller type to fit.
            list._text.enableAutoSizing = true;
            list._text.fontSizeMin = 6f;
            list._text.fontSizeMax = 7f;
            return list;
        }

        /// <summary>Show an agent's reasons. Cheap to call every frame: the text is rebuilt only when there is a new one or a new day.</summary>
        public void Show(AgentSim agent)
        {
            var latest = agent.Reasons.Latest;
            if (agent == _agent && latest == _latest && agent.Day == _day)
                return;
            _agent = agent;
            _day = agent.Day;
            _latest = latest;
            var recent = agent.Reasons.Recent;
            var text = new StringBuilder();
            for (int i = recent.Count - 1; i >= 0 && i >= recent.Count - Shown; i--)
            {
                if (text.Length > 0)
                    text.Append('\n');
                int minutes = (int)recent[i].Minutes;
                int day = minutes / 1440 + 1;
                if (day < _day)
                    text.Append($"Day {day} ");
                text.Append($"{minutes / 60 % 24:00}:{minutes % 60:00}  {recent[i].Text}");
            }
            _text.text = text.Length > 0 ? text.ToString() : "Nothing decided yet";
        }
    }
}
