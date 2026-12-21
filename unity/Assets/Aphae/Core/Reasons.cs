using System;
using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>Why an agent did something, in their own words.</summary>
    public sealed class Reason
    {
        public string Text { get; }
        /// <summary>When it was decided, in game minutes.</summary>
        public float Minutes { get; }
        /// <summary>The memory without which the choice would have been different, or null when there is no such single one.</summary>
        public Memory Memory { get; }

        public Reason(string text, float minutes, Memory memory = null)
        {
            Text = text;
            Minutes = minutes;
            Memory = memory;
        }
    }

    /// <summary>The last few reasons an agent had, oldest first.</summary>
    public sealed class ReasonLog
    {
        public const int Cap = 8;

        readonly List<Reason> _recent = new List<Reason>();

        public IReadOnlyList<Reason> Recent => _recent;
        public Reason Latest => _recent.Count > 0 ? _recent[_recent.Count - 1] : null;

        /// <summary>Add a reason. The same one again moves up in time instead of filling the list.</summary>
        public void Add(Reason reason)
        {
            var last = Latest;
            if (last != null && last.Text == reason.Text && last.Memory == reason.Memory)
                _recent.RemoveAt(_recent.Count - 1);
            _recent.Add(reason);
            if (_recent.Count > Cap)
                _recent.RemoveAt(0);
        }
    }

    /// <summary>
    /// The brain explains a low productivity need as work, which fits a desk.
    /// In a bar or an arcade the same need sends people to the piano or a
    /// game, so there the reason is put another way. Only the words change:
    /// not what is decided, not the memory behind it, and no random numbers.
    /// </summary>
    static class OffDutyReasons
    {
        public static void Add(Simulation sim)
        {
            Func<AgentSim, Decision> brain = sim.Brain;
            sim.Brain = agent => Fit(agent, brain(agent));
        }

        static Decision Fit(AgentSim agent, Decision decision)
        {
            string reason = decision.Reason;
            if (string.IsNullOrEmpty(reason) ||
                (reason.IndexOf("work", StringComparison.OrdinalIgnoreCase) < 0 && reason.IndexOf("desk", StringComparison.OrdinalIgnoreCase) < 0))
                return decision;
            return decision.Because(Words(decision, agent.Needs.Get(NeedType.Productivity) < 30f), decision.Memory);
        }

        static string Words(Decision decision, bool badly)
        {
            if (decision.Action != ActionType.GoToObject || decision.Object == null)
                return "Restless for something to do, but everything is busy";
            switch (decision.Object.Type)
            {
                case OfficeObject.Cabinet:
                    return badly ? "Restless for a game: going to the arcade cabinet" : "In the mood for a game: going to the arcade cabinet";
                case OfficeObject.AirHockey:
                    return badly ? "Itching for a match: heading to the air hockey table" : "Up for a match at the air hockey table";
                case OfficeObject.DanceFloor:
                    return badly ? "Need to move around: heading to the dance floor" : "In the mood to dance: heading to the dance floor";
                case OfficeObject.SwimRing:
                    return badly ? "Bored stiff: going to get a ring" : "Looking for something to do: going to get a ring";
                case OfficeObject.PoolEdge:
                    return badly ? "Bored stiff: sitting by the water" : "Looking for something to do: sitting by the water";
                case OfficeObject.DrinkTable:
                    return badly ? "Bored stiff: a drink at the table" : "Looking for something to do: a drink at the table";
            }
            switch (decision.Object.Id)
            {
                case OfficeObject.PianoId:
                    return badly ? "Itching to play: going to the piano" : "In the mood to play: going to the piano";
                case "microphone":
                    return badly ? "Itching to sing: going to the microphone" : "In the mood for a song: going to the microphone";
                default:
                    return $"Looking for something to do: going to the {decision.Object.DisplayName.ToLowerInvariant()}";
            }
        }
    }
}
