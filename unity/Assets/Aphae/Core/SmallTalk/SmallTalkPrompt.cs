using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Puts a moment in a talk into words for a language model, from
    /// Resources/Data/small_talk_prompt.txt. It is given only what both people
    /// and the player may know: no secret, no rumour, no move of the
    /// producer's and nothing from the tape, so there is none to give away.
    /// Reading the sim here changes nothing and draws no random numbers.
    /// </summary>
    public sealed class SmallTalkPrompt
    {
        const int Samples = 3;
        const int MemoriesTold = 2;

        readonly Dictionary<string, string> _parts;

        SmallTalkPrompt(Dictionary<string, string> parts) => _parts = parts;

        /// <summary>The prompt that comes with the game, or null if it is missing or has lost a part.</summary>
        public static SmallTalkPrompt Load()
        {
            var asset = Resources.Load<TextAsset>("Data/small_talk_prompt");
            return asset != null ? FromText(asset.text) : null;
        }

        public static SmallTalkPrompt FromText(string text)
        {
            var parts = new Dictionary<string, string>();
            string name = null;
            var part = new StringBuilder();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.StartsWith("#", StringComparison.Ordinal))
                    continue;
                if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
                {
                    if (name != null)
                        parts[name] = part.ToString().Trim();
                    name = line.Substring(1, line.Length - 2);
                    part.Clear();
                }
                else
                    part.Append(line).Append('\n');
            }
            if (name != null)
                parts[name] = part.ToString().Trim();
            foreach (string needed in new[] { "system", "user", "needs", "memories", "tone positive", "tone neutral", "tone negative", "place office" })
                if (!parts.ContainsKey(needed))
                    return null;
            return new SmallTalkPrompt(parts);
        }

        /// <summary>Whether the file says what a place looks like. An empty id is the office.</summary>
        public bool Knows(string place) => _parts.ContainsKey("place " + PlaceOr(place));

        static string PlaceOr(string place) => string.IsNullOrEmpty(place) ? "office" : place;

        /// <summary>
        /// The two messages for a line. <paramref name="talk"/> is what has been
        /// shown of the talk so far, <paramref name="voice"/> lines of the speaker's own.
        /// </summary>
        internal (string system, string user) Write(Simulation sim, AgentSim speaker, AgentSim listener, string tone,
            string place, IReadOnlyList<string> voice, IReadOnlyList<(AgentSim who, string line)> talk)
        {
            float now = sim.Clock.GameMinutes;
            string you = CastNames.Of(speaker), them = CastNames.Of(listener);

            var said = new StringBuilder();
            foreach (var (who, line) in talk)
                said.Append(said.Length > 0 ? "\n" : "").Append(CastNames.Of(who)).Append(": ").Append(line);

            string where = _parts.TryGetValue("place " + PlaceOr(place), out string known) ? known : _parts["place office"];
            var words = new Dictionary<string, string>
            {
                ["speaker"] = you,
                ["listener"] = them,
                ["description"] = speaker.Personality.Description,
                ["listenerDescription"] = listener.Personality.Description,
                ["style"] = speaker.Personality.SpeechStyle,
                ["samples"] = voice.Count > 0 ? "- " + string.Join("\n- ", voice) : "",
                ["place"] = where,
                ["time"] = sim.Clock.TimeString,
                ["tone"] = Fill(_parts["tone " + tone], you, them, ""),
                ["needs"] = List("needs", Needs(speaker), you, them),
                ["memories"] = List("memories", Remembered(speaker, listener, now), you, them),
                ["talk"] = said.ToString(),
            };
            return (Fill(_parts["system"], words), Fill(_parts["user"], words));
        }

        /// <summary>The lines shown as an example of somebody's voice: a few of their own for this place, others at other times.</summary>
        internal static List<string> VoiceOf(Simulation sim, AgentSim speaker, AgentSim listener, IReadOnlyList<string> own, Predicate<string> fits)
        {
            var all = new List<string>();
            foreach (string line in own.Count > 0 ? own : speaker.Personality.VoiceLines)
            {
                // The first sentence says enough, and shows that one is enough.
                string said = SmallTalkCheck.FirstSentence(SmallTalkCheck.Tidy(line.Replace("{listener}", CastNames.Of(listener)), CastNames.Of(speaker)));
                if (fits(said) && !all.Contains(said))
                    all.Add(said);
            }
            var some = new List<string>();
            // The minute picks where to start, so that it draws from nobody's random numbers.
            int start = all.Count > 0 ? (int)(sim.Clock.GameMinutes / 7f) % all.Count : 0;
            for (int i = 0; i < Math.Min(Samples, all.Count); i++)
                some.Add(all[(start + i) % all.Count]);
            return some;
        }

        static List<string> Needs(AgentSim agent)
        {
            var list = new List<string>();
            if (agent.Needs.Get(NeedType.Energy) < 30f) list.Add("tired");
            if (agent.Needs.Get(NeedType.Hunger) < 30f) list.Add("hungry");
            if (agent.Needs.Get(NeedType.Productivity) < 30f) list.Add("behind on things");
            return list;
        }

        // The strongest first, and only what happened between the two of them in the open.
        static List<string> Remembered(AgentSim speaker, AgentSim listener, float now)
        {
            var told = new List<string>();
            var used = new HashSet<MemoryKind>();
            while (told.Count < MemoriesTold)
            {
                var memory = speaker.Memories.Strongest(now, m => m.Who == listener.Id && MayBeTold(m) && !used.Contains(m.Kind));
                if (memory == null)
                    break;
                used.Add(memory.Kind);
                told.Add(SocialMemory.Describe(memory, listener, now));
            }
            return told;
        }

        /// <summary>
        /// Whether a memory may go into a prompt. The kinds are listed one by
        /// one, so a kind added later stays out until somebody decides.
        /// </summary>
        public static bool MayBeTold(Memory memory)
        {
            if (memory.Over != null)
                return false;
            switch (memory.Kind)
            {
                case MemoryKind.GoodTalk:
                case MemoryKind.ColdTalk:
                case MemoryKind.Ignored:
                case MemoryKind.TurnedDown:
                case MemoryKind.SeatTaken:
                case MemoryKind.WonMatch:
                case MemoryKind.LostMatch:
                case MemoryKind.Splashed:
                case MemoryKind.BuiltOnMine:
                case MemoryKind.BuiltOnTheirs:
                case MemoryKind.ShotMineDown:
                case MemoryKind.ShotTheirsDown:
                case MemoryKind.MovedMyCard:
                    return true;
                default:
                    return false;
            }
        }

        string List(string part, List<string> list, string speaker, string listener) =>
            list.Count == 0 ? "" : Fill(_parts[part], speaker, listener, string.Join(", and ", list));

        static string Fill(string text, string speaker, string listener, string list) =>
            Fill(text, new Dictionary<string, string> { ["speaker"] = speaker, ["listener"] = listener, ["list"] = list });

        // One pass over the template, so that braces in what is filled in are left as they are.
        static string Fill(string text, Dictionary<string, string> words)
        {
            var all = new StringBuilder();
            foreach (string line in text.Split('\n'))
            {
                var filled = new StringBuilder();
                bool left = false;
                int at = 0;
                while (at < line.Length)
                {
                    int open = line.IndexOf('{', at);
                    int close = open < 0 ? -1 : line.IndexOf('}', open);
                    if (close < 0)
                        break;
                    string name = line.Substring(open + 1, close - open - 1);
                    string value = words.TryGetValue(name, out string word) ? word : "";
                    left |= value.Length == 0;
                    filled.Append(line, at, open - at).Append(value);
                    at = close + 1;
                }
                filled.Append(line, at, line.Length - at);
                if (left)
                    continue;
                all.Append(all.Length > 0 ? "\n" : "").Append(filled);
            }
            return all.ToString();
        }
    }
}
