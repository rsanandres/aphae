using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Decides what an agent does next from their most urgent need and
    /// their personality. Port of scenes/agents/heuristic_brain.gd. Left
    /// out because their systems are outside this slice: health
    /// conditions, behaviour modifiers and goals.
    /// </summary>
    public sealed class HeuristicBrain
    {
        readonly Simulation _sim;

        public HeuristicBrain(Simulation sim) => _sim = sim;

        static string DefaultObjectFor(NeedType need)
        {
            switch (need)
            {
                case NeedType.Energy: return "couch";
                case NeedType.Hunger: return "coffee_machine";
                case NeedType.Productivity: return "desk";
                default: return ""; // social is met through people
            }
        }

        public Decision Decide(AgentSim agent)
        {
            var objects = _sim.Office.Objects;
            var nearby = _sim.AgentsNear(agent.Position, Config.AgentSenseRadius, agent);
            NeedType urgent = agent.Needs.MostUrgent();
            float value = agent.Needs.Get(urgent);
            var personality = agent.Personality;

            // Nothing pressing: personality decides how the time is spent.
            if (value > 70f)
                return IdleDecision(agent, objects, nearby);

            if (urgent == NeedType.Social && nearby.Count > 0)
                return SocialDecision(agent, nearby);

            string desired = PreferredObject(urgent, personality);
            if (desired != "")
            {
                var best = FindAvailable(agent, objects, desired);
                if (best != null)
                    return Decision.GoTo(best);
                string fallback = DefaultObjectFor(urgent);
                if (fallback != "" && fallback != desired)
                {
                    var other = FindAvailable(agent, objects, fallback);
                    if (other != null)
                        return Decision.GoTo(other);
                }
            }

            // Anything nearby that helps the urgent need will do.
            var helper = FindNeedSatisfying(agent, objects, urgent);
            return helper != null ? Decision.GoTo(helper) : Decision.Wander;
        }

        Decision IdleDecision(AgentSim agent, IReadOnlyList<OfficeObject> objects, List<AgentSim> nearby)
        {
            var p = agent.Personality;
            float roll = _sim.Value();

            // Anyone idle near company may drift into a chat; extraverts lead.
            if (nearby.Count > 0 && roll < 0.15f + p.Extraversion * 0.35f)
                return Decision.TalkTo(PickSocialTarget(agent, nearby));

            // Open minds gravitate to creative objects, when the office has them.
            if (p.Openness > 0.6f && roll < 0.4f)
            {
                var creative = FindAvailable(agent, objects, "whiteboard") ?? FindAvailable(agent, objects, "bookshelf");
                if (creative != null)
                    return Decision.GoTo(creative);
            }

            // The conscientious work even when productivity is fine.
            if (p.Conscientiousness > 0.6f && roll < 0.35f)
            {
                var desk = FindAvailable(agent, objects, "desk");
                if (desk != null)
                    return Decision.GoTo(desk);
            }

            // Introverts prefer something solitary.
            if (p.Extraversion < 0.4f && roll < 0.3f)
            {
                var solitary = FindAvailable(agent, objects, "bookshelf") ?? FindAvailable(agent, objects, "plant");
                if (solitary != null)
                    return Decision.GoTo(solitary);
            }

            return _sim.Chance(0.3f) ? Decision.Wander : Decision.Idle;
        }

        Decision SocialDecision(AgentSim agent, List<AgentSim> nearby)
        {
            // Introverts hesitate sometimes, even when lonely.
            if (agent.Personality.Extraversion < 0.3f && _sim.Chance(0.3f))
                return Decision.Wander;
            return Decision.TalkTo(PickSocialTarget(agent, nearby));
        }

        /// <summary>Pick someone to talk to, favouring people the agent likes.</summary>
        AgentSim PickSocialTarget(AgentSim agent, List<AgentSim> candidates)
        {
            if (candidates.Count == 1)
                return candidates[0];
            float total = 0f;
            var weights = new float[candidates.Count];
            for (int i = 0; i < candidates.Count; i++)
            {
                weights[i] = Mathf.Max(1f, 10f + agent.Relationships.With(candidates[i].Name).Affinity * 0.2f);
                total += weights[i];
            }
            float pick = _sim.Value() * total, running = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                running += weights[i];
                if (pick <= running)
                    return candidates[i];
            }
            return candidates[candidates.Count - 1];
        }

        /// <summary>Personality biases which object type answers a need.</summary>
        string PreferredObject(NeedType need, PersonalityProfile p)
        {
            switch (need)
            {
                case NeedType.Energy:
                    if (p.Neuroticism > 0.6f && _sim.Chance(0.4f)) return "meditation_pod";
                    if (p.Conscientiousness < 0.4f && _sim.Chance(0.3f)) return "arcade_cabinet";
                    return p.Extraversion < 0.4f ? "bed" : "couch";
                case NeedType.Hunger:
                    return "coffee_machine";
                case NeedType.Productivity:
                    return p.Openness > 0.7f && _sim.Chance(0.4f) ? "whiteboard" : "desk";
                case NeedType.Social:
                    if (p.Extraversion > 0.7f && _sim.Chance(0.35f)) return "karaoke_machine";
                    return p.Extraversion > 0.6f ? "water_cooler" : "";
                default:
                    return DefaultObjectFor(need);
            }
        }

        /// <summary>The closest free object of a type, or null.</summary>
        public static OfficeObject FindAvailable(AgentSim agent, IReadOnlyList<OfficeObject> objects, string type)
        {
            OfficeObject closest = null;
            float closestDistance = float.MaxValue;
            foreach (var obj in objects)
            {
                if (obj.Type != type || !obj.IsAvailable)
                    continue;
                float distance = (obj.Position - agent.Position).sqrMagnitude;
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closest = obj;
                }
            }
            return closest;
        }

        /// <summary>The closest free object whose use restores a need by five or more.</summary>
        public static OfficeObject FindNeedSatisfying(AgentSim agent, IReadOnlyList<OfficeObject> objects, NeedType need)
        {
            OfficeObject best = null;
            float bestDistance = float.MaxValue;
            foreach (var obj in objects)
            {
                if (!obj.IsAvailable || obj.EffectOn(need) < 5f)
                    continue;
                float distance = (obj.Position - agent.Position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = obj;
                }
            }
            return best;
        }
    }
}
