using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>How one agent feels about another.</summary>
    public sealed class Relationship
    {
        /// <summary>-100 (dislike) to 100 (like).</summary>
        public float Affinity;
        /// <summary>0 to 100.</summary>
        public float Trust;
        /// <summary>0 to 100: how well they know each other.</summary>
        public float Familiarity;
        public int Interactions;
        public float LastInteractionMinutes;
    }

    /// <summary>
    /// An agent's feelings about everyone they have met. Port of the parts
    /// of scenes/agents/agent_relationships.gd the slice uses.
    /// </summary>
    public sealed class Relationships
    {
        readonly Dictionary<string, Relationship> _byName = new Dictionary<string, Relationship>();

        public IReadOnlyDictionary<string, Relationship> All => _byName;

        public Relationship With(string otherName)
        {
            if (!_byName.TryGetValue(otherName, out var relationship))
                _byName[otherName] = relationship = new Relationship();
            return relationship;
        }

        /// <summary>
        /// After a conversation: affinity moves by 3 (or -5 if it went badly)
        /// plus how well the two personalities fit; trust and familiarity grow.
        /// Returns the change in affinity.
        /// </summary>
        public float UpdateAfterInteraction(AgentSim self, AgentSim other, float gameMinutes, bool positive = true)
        {
            var relationship = With(other.Name);
            relationship.Interactions++;
            relationship.LastInteractionMinutes = gameMinutes;

            float before = relationship.Affinity;
            float delta = (positive ? 3f : -5f) + Compatibility(self.Personality, other.Personality);
            if (positive && self.InCorner)
                delta = CornerPacing.TalkGain(self, other, gameMinutes, before, delta);
            relationship.Affinity = Mathf.Clamp(relationship.Affinity + delta, -100f, 100f);
            relationship.Trust = Mathf.Clamp(relationship.Trust + (positive ? 1.5f : -3f), 0f, 100f);
            relationship.Familiarity = Mathf.Clamp(relationship.Familiarity + 2f, 0f, 100f);
            return relationship.Affinity - before;
        }

        /// <summary>
        /// Similar agreeableness and openness draw people together, differing
        /// extraversion keeps things interesting, two anxious people grate.
        /// </summary>
        public static float Compatibility(PersonalityProfile a, PersonalityProfile b)
        {
            if (a == null || b == null)
                return 0f;
            float bonus = 0f;
            bonus += (1f - Mathf.Abs(a.Agreeableness - b.Agreeableness)) * 0.5f;
            bonus += Mathf.Abs(a.Extraversion - b.Extraversion) * 0.3f;
            bonus += (1f - Mathf.Abs(a.Openness - b.Openness)) * 0.3f;
            if (a.Neuroticism > 0.6f && b.Neuroticism > 0.6f)
                bonus -= 0.5f;
            return bonus;
        }

        /// <summary>0-1: how different two personalities are across all five traits.</summary>
        public static float Difference(PersonalityProfile a, PersonalityProfile b)
        {
            float sum = Mathf.Abs(a.Extraversion - b.Extraversion) + Mathf.Abs(a.Agreeableness - b.Agreeableness) +
                        Mathf.Abs(a.Neuroticism - b.Neuroticism) + Mathf.Abs(a.Openness - b.Openness) +
                        Mathf.Abs(a.Conscientiousness - b.Conscientiousness);
            return sum / 5f;
        }
    }
}
