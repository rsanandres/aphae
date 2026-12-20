using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// The floor that belongs to whoever is in a confession booth: the booth
    /// itself and the space in front of it. A box turned the way the booth
    /// faces, so it fits a booth anywhere, facing any way.
    /// </summary>
    public readonly struct PrivateArea
    {
        // In units of the cast's size, so a bigger cast gets a bigger area. The close-up films
        // from 2.33 in front of the seat and is 1.11 wide to each side there in a 16:9 window
        // (Game/Booth/CloseUpShot.cs); 0.35 is the widest head. The picture widens
        // as it gets further away, so clearing one at the side takes 0.39.
        const float Front = 2.33f + 0.35f;
        const float Side = 1.11f + 0.39f;
        const float Back = 1f;

        readonly Vector2 _seat, _forward;
        readonly float _front, _back, _side;

        /// <param name="seat">Where the person sits, on the floor.</param>
        /// <param name="facing">The way they face.</param>
        /// <param name="approach">Where they stand to get in. Always inside the area.</param>
        /// <param name="castSize">World pixels to one unit of the characters as they are built.</param>
        public PrivateArea(Vector2 seat, Vector2 facing, Vector2 approach, float castSize)
        {
            _seat = seat;
            if (facing.sqrMagnitude < 1e-6f)
                facing = approach - seat;
            _forward = facing.sqrMagnitude > 1e-6f ? facing.normalized : new Vector2(0f, 1f);
            Vector2 way = approach - seat;
            float ahead = Along(way, _forward), aside = Mathf.Abs(Across(way, _forward));
            _front = Mathf.Max(Front * castSize, ahead + PersonalSpace.SettleDistance);
            _back = Mathf.Max(Back * castSize, PersonalSpace.SettleDistance - ahead);
            _side = Mathf.Max(Side * castSize, aside + PersonalSpace.SettleDistance);
        }

        public bool Contains(Vector2 point)
        {
            Vector2 to = point - _seat;
            float ahead = Along(to, _forward);
            return ahead <= _front && ahead >= -_back && Mathf.Abs(Across(to, _forward)) <= _side;
        }

        static float Along(Vector2 v, Vector2 forward) => v.x * forward.x + v.y * forward.y;
        static float Across(Vector2 v, Vector2 forward) => v.x * forward.y - v.y * forward.x;
    }

    /// <summary>
    /// A confession is private. From the moment someone sets off for a booth
    /// until they are done there or think better of it, nobody else settles
    /// in its <see cref="PrivateArea"/>, and nobody walks up to them for a
    /// chat. People may still walk past.
    ///
    /// It keeps nothing: who is on their way is read from what people are
    /// doing. It draws no random numbers, and with no booth in the set it
    /// changes nothing.
    /// </summary>
    public sealed class BoothPrivacy
    {
        readonly Simulation _sim;

        public BoothPrivacy(Simulation sim) => _sim = sim;

        /// <summary>A booth from set data knows its area. One put down by hand faces the side it is used from.</summary>
        public static PrivateArea AreaOf(OfficeObject booth) =>
            booth.PrivateArea ?? new PrivateArea(booth.Position, booth.UsePoint - booth.Position, booth.UsePoint, Config.TileSize);

        /// <summary>The booth someone is in or on their way to, or null.</summary>
        public static OfficeObject BoothOf(AgentSim agent) =>
            (agent.State == AgentState.Walking || agent.State == AgentState.Interacting) &&
            agent.TargetObject?.Type == OfficeObject.ConfessionBooth ? agent.TargetObject : null;

        /// <summary>In a booth or on their way to one, and not to be disturbed.</summary>
        public bool IsConfessing(AgentSim agent) => BoothOf(agent) != null;

        /// <summary>Somebody else's confession keeps this person from stopping here.</summary>
        public bool IsOffLimits(AgentSim who, Vector2 point)
        {
            // Asked for every cell of a search, so no enumerators.
            var agents = _sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                if (agents[i] == who)
                    continue;
                var booth = BoothOf(agents[i]);
                if (booth != null && AreaOf(booth).Contains(point))
                    return true;
            }
            return false;
        }

        /// <summary>Somebody is in the middle of a talk, or of using something, in a booth's area. They finish first.</summary>
        bool IsInUse(AgentSim who, OfficeObject booth)
        {
            var area = AreaOf(booth);
            foreach (var other in _sim.Agents)
                if (other != who && (other.State == AgentState.Talking || other.State == AgentState.Interacting) && area.Contains(other.Position))
                    return true;
            return false;
        }

        /// <summary>The objects someone could go and use now, leaving out any in a private area and any that are not for them.</summary>
        public IReadOnlyList<OfficeObject> Open(AgentSim who, IReadOnlyList<OfficeObject> objects)
        {
            List<OfficeObject> open = null;
            for (int i = 0; i < objects.Count; i++)
            {
                bool barred = !MayUse(who, objects[i]);
                if (barred && open == null)
                {
                    open = new List<OfficeObject>(objects.Count);
                    for (int j = 0; j < i; j++)
                        open.Add(objects[j]);
                }
                if (!barred)
                    open?.Add(objects[i]);
            }
            return open ?? objects;
        }

        /// <summary>
        /// The decision as it can be carried out. Whoever asked for something
        /// private (a brain of another kind, or the player) gets a wait, with
        /// a reason that holds it against nobody.
        /// </summary>
        public Decision Allow(AgentSim who, Decision decision)
        {
            if (decision.Action == ActionType.TalkToAgent && decision.Agent != null && IsConfessing(decision.Agent))
                return Decision.Idle.Because("Saving the chat for later");
            if (decision.Action == ActionType.GoToObject && decision.Object != null && !decision.Object.Suits(who))
                return Decision.Idle.Because($"The {decision.Object.DisplayName.ToLowerInvariant()} is not for me");
            if (decision.Action == ActionType.GoToObject && decision.Object != null && !MayUse(who, decision.Object))
                return Decision.Idle.Because($"Waiting until the {BoothName()} is free");
            return decision;
        }

        // What the set calls it: the Arcade's is a photo booth.
        string BoothName()
        {
            foreach (var obj in _sim.Office.Objects)
                if (obj.Type == OfficeObject.ConfessionBooth)
                    return obj.DisplayName.ToLowerInvariant();
            return "confession booth";
        }

        // A booth somebody is in or on their way to is itself in an area that is off limits, so only one person heads in at a time.
        bool MayUse(AgentSim who, OfficeObject obj) =>
            obj.Suits(who) && !IsOffLimits(who, obj.UsePoint) && (obj.Type != OfficeObject.ConfessionBooth || !IsInUse(who, obj));
    }
}
