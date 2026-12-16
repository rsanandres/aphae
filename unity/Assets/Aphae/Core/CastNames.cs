using System.Text.RegularExpressions;

namespace Aphae.Core
{
    /// <summary>
    /// The names a player reads. Ids and personality names stay as they are,
    /// because seeds, secrets and relationships already use them.
    /// </summary>
    public static class CastNames
    {
        static readonly (string id, string old, string shown)[] People =
        {
            ("alice", "Alice", "Boo"),
            ("bob", "Bob", "Dot"),
            ("clara", "Clara", "Pip"),
            ("dave", "Dave", "Mona"),
            ("emma", "Emma", "Peel"),
        };

        public static string Of(string id)
        {
            foreach (var person in People)
                if (person.id == id)
                    return person.shown;
            return null;
        }

        public static string Of(AgentSim agent) =>
            agent == null ? null : Of(agent.Id) ?? agent.Personality.Name;

        /// <summary>Whole words only, so a line that already says Boo stays as it is.</summary>
        public static string Read(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            foreach (var person in People)
                text = Regex.Replace(text, @"\b" + person.old + @"\b", person.shown);
            return text;
        }

        public static bool HasOldName(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;
            foreach (var person in People)
                if (Regex.IsMatch(text, @"\b" + person.old + @"\b"))
                    return true;
            return false;
        }
    }
}
