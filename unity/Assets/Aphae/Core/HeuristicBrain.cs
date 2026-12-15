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
            var objects = _sim.Privacy.Open(agent, _sim.Office.Objects);
            var nearby = _sim.AgentsNear(agent.Position, Config.AgentSenseRadius, agent);
            nearby.RemoveAll(_sim.Privacy.IsConfessing);
            if (_sim.Pace != null)
                nearby.RemoveAll(_sim.Pace.CannotWait);
            NeedType urgent = agent.Needs.MostUrgent();
            float value = agent.Needs.Get(urgent);
            var personality = agent.Personality;

            // Nothing pressing: personality decides how the time is spent.
            if (value > 70f)
                return _sim.Secrets.BoothVisit(agent) ?? IdleDecision(agent, objects, nearby);

            string feeling = FeelingOf(urgent, value);
            if (urgent == NeedType.Social && nearby.Count > 0)
                return SocialDecision(agent, nearby, feeling);

            string desired = PreferredObject(urgent, personality);
            if (desired != "")
            {
                var best = FindAvailable(agent, objects, desired);
                if (best != null)
                    return GoTo(best, feeling);
                string fallback = DefaultObjectFor(urgent);
                if (fallback != "" && fallback != desired)
                {
                    var other = FindAvailable(agent, objects, fallback);
                    if (other != null)
                        return GoTo(other, feeling);
                }
            }

            // Anything nearby that helps the urgent need will do.
            var helper = FindNeedSatisfying(agent, objects, urgent);
            if (helper != null)
                return GoTo(helper, feeling);
            return Decision.Wander.Because(feeling + (urgent == NeedType.Social ? ", but nobody is around" : ", but nothing is free"));
        }

        static Decision GoTo(OfficeObject obj, string feeling) =>
            Decision.GoTo(obj).Because($"{feeling}: going to the {obj.DisplayName.ToLowerInvariant()}");

        static string FeelingOf(NeedType need, float value)
        {
            bool badly = value < 30f;
            switch (need)
            {
                case NeedType.Energy: return badly ? "Worn out" : "Getting tired";
                case NeedType.Hunger: return badly ? "Starving" : "Getting hungry";
                case NeedType.Social: return badly ? "Lonely" : "Wanting company";
                case NeedType.Productivity: return badly ? "Far behind on work" : "Work to catch up on";
                default: return "Not feeling well";
            }
        }

        Decision IdleDecision(AgentSim agent, IReadOnlyList<OfficeObject> objects, List<AgentSim> nearby)
        {
            var p = agent.Personality;
            float roll = _sim.Value();

            // Anyone idle near company may drift into a chat; extraverts lead.
            if (nearby.Count > 0 && roll < 0.15f + p.Extraversion * 0.35f)
            {
                var chat = ChooseCompany(agent, nearby, "In the mood for a chat");
                if (chat.Action == ActionType.TalkToAgent)
                    return chat;
                // Keeping away from the only person here: spend the time some other way, for that reason.
                return AloneDecision(agent, objects, roll).Because(chat.Reason, chat.Memory);
            }
            return AloneDecision(agent, objects, roll);
        }

        Decision AloneDecision(AgentSim agent, IReadOnlyList<OfficeObject> objects, float roll)
        {
            var p = agent.Personality;

            // Open minds gravitate to creative objects, when the office has them.
            if (p.Openness > 0.6f && roll < 0.4f)
            {
                var creative = FindAvailable(agent, objects, "whiteboard") ?? FindAvailable(agent, objects, "bookshelf");
                if (creative != null)
                    return Decision.GoTo(creative).Because("Feeling creative");
            }

            // The conscientious work even when productivity is fine.
            if (p.Conscientiousness > 0.6f && roll < 0.35f)
            {
                var desk = FindAvailable(agent, objects, "desk");
                if (desk != null)
                    return Decision.GoTo(desk).Because("Staying on top of work");
            }

            // Introverts prefer something solitary.
            if (p.Extraversion < 0.4f && roll < 0.3f)
            {
                var solitary = FindAvailable(agent, objects, "bookshelf") ?? FindAvailable(agent, objects, "plant");
                if (solitary != null)
                    return Decision.GoTo(solitary).Because("Wanting some quiet");
            }

            return _sim.Chance(0.3f) ? Decision.Wander.Because("Nothing pressing: stretching my legs") : Decision.Idle.Because("Nothing pressing");
        }

        Decision SocialDecision(AgentSim agent, List<AgentSim> nearby, string feeling)
        {
            // Introverts hesitate sometimes, even when lonely.
            if (agent.Personality.Extraversion < 0.3f && _sim.Chance(0.3f))
                return Decision.Wander.Because(feeling + ", but too shy to go over");
            return ChooseCompany(agent, nearby, feeling);
        }

        /// <summary>
        /// Who to walk over to, and why. The pick is made as it always was;
        /// memories may then change it, and only then are they the reason.
        /// Wandering off instead means the one person here is being avoided.
        /// </summary>
        Decision ChooseCompany(AgentSim agent, List<AgentSim> nearby, string feeling)
        {
            float now = _sim.Clock.GameMinutes;
            if (nearby.Count == 1)
            {
                var grudge = SocialMemory.KeepsAway(agent, nearby[0], now);
                if (grudge != null)
                    return Decision.Wander.Because(grudge.Text, grudge.Memory);
            }
            var first = PickSocialTarget(agent, nearby, out float spare);
            var target = SocialMemory.Reconsider(agent, nearby, first, spare, now, out var why);
            return why == null
                ? Decision.TalkTo(target).Because($"{feeling}: going over to {target.Personality.Name}")
                : Decision.TalkTo(target).Because(why.Text, why.Memory);
        }

        /// <summary>
        /// Pick someone to talk to, favouring people the agent likes.
        /// <paramref name="spare"/> is how far into the winner's share the
        /// roll fell, 0 to 1: as random as the roll, without another draw.
        /// </summary>
        AgentSim PickSocialTarget(AgentSim agent, List<AgentSim> candidates, out float spare)
        {
            spare = 0f;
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
                if (pick <= running + weights[i])
                {
                    spare = (pick - running) / weights[i];
                    return candidates[i];
                }
                running += weights[i];
            }
            spare = 1f;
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
