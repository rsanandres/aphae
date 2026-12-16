using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Where there is room to stand. People may brush past each other while
    /// walking, but nobody settles on someone else or on a spot people use
    /// furniture from. Draws no random numbers: the same floor always gives
    /// the same answer.
    /// </summary>
    public sealed class PersonalSpace
    {
        /// <summary>Pixels of room someone looks for before stopping. A head is 12 across at its largest.</summary>
        public const float SettleDistance = 14f;
        /// <summary>Pixels: standing closer than this to someone or to a use point, they step aside.</summary>
        public const float CrowdedDistance = 12f;

        /// <summary>How much more room people take here than in the office, where the distances above hold. From the set data.</summary>
        public float Scale { get; internal set; } = 1f;
        public float Settle => SettleDistance * Scale;
        public float Crowded => CrowdedDistance * Scale;
        public float Talk => Config.TalkDistance * Scale;

        /// <summary>Walks go round whoever is standing, where there is room for it. From the set data.</summary>
        internal bool WalkRoundPeople;

        readonly Simulation _sim;
        readonly List<Rect> _walkways = new List<Rect>();
        readonly List<Vector2> _standing = new List<Vector2>();
        NavGrid _withPeople;
        GridPathfinder _roundPeople;
        readonly Queue<Vector2Int> _queue = new Queue<Vector2Int>();
        readonly HashSet<Vector2Int> _seen = new HashSet<Vector2Int>();

        // Down the screen first: away from the front of the furniture, back into the room.
        static readonly Vector2Int[] Steps = { new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, -1) };

        public PersonalSpace(Simulation sim) => _sim = sim;

        /// <summary>Someone standing here would be on top of a person or a use point, or in on a confession.</summary>
        public bool IsCrowded(AgentSim who, Vector2 point, AgentSim except = null) =>
            !HasRoom(who, point, CrowdedDistance, except, countWalkers: false);

        /// <summary>The point itself if there is room to settle there, else the nearest place that has it.</summary>
        public Vector2 ClearSpot(AgentSim who, Vector2 point)
        {
            bool Suits(Vector2 p) => HasRoom(who, p, SettleDistance, null, countWalkers: true);
            if (_sim.Nav.IsWalkable(point) && Suits(point) && !IsOnAWalkway(point))
                return point;
            if (_walkways.Count == 0)
                return Nearest(point, Suits) ?? point;
            // A floor this narrow can be full. Then better in front of a seat than in somebody.
            bool OffPeople(Vector2 p) => HasRoom(who, p, SettleDistance, null, countWalkers: true, clearOfSeats: false);
            return Nearest(point, p => Suits(p) && !IsOnAWalkway(p)) ?? Nearest(point, Suits) ??
                (_sim.Nav.IsWalkable(point) && OffPeople(point) ? point : Nearest(point, OffPeople) ?? point);
        }

        /// <summary>Nobody stops between these two corners while there is room anywhere else.</summary>
        internal void KeepClear(Vector2 from, Vector2 to)
        {
            float half = NavGrid.CellSize * 0.5f;
            _walkways.Add(new Rect(from.x - half, from.y - half, to.x - from.x + half * 2f, to.y - from.y + half * 2f));
        }

        /// <summary>Standing where others walk, with room to stand somewhere better.</summary>
        internal bool IsInTheWay(AgentSim who) => IsOnAWalkway(who.Position) && !IsOnAWalkway(ClearSpot(who, who.Position));

        bool IsOnAWalkway(Vector2 point)
        {
            for (int i = 0; i < _walkways.Count; i++)
                if (_walkways[i].Contains(point))
                    return true;
            return false;
        }

        /// <summary>
        /// The way somewhere. Where the set asks for it, it goes round whoever is standing: with
        /// room for both if there is any, else as far from them as the floor allows.
        /// </summary>
        public List<Vector2> WayTo(AgentSim who, Vector2 from, Vector2 to)
        {
            if (WalkRoundPeople)
            {
                _standing.Clear();
                var agents = _sim.Agents;
                for (int i = 0; i < agents.Count; i++)
                    if (agents[i] != who && agents[i].State != AgentState.Walking && !agents[i].OffTheFloor)
                        _standing.Add(agents[i].Position);
                for (float room = Crowded; _standing.Count > 0 && room > NavGrid.CellSize * 2f; room -= NavGrid.CellSize)
                {
                    var round = WayRound(from, to, room);
                    if (round != null)
                        return round;
                }
            }
            return _sim.Pathfinder.FindPath(from, to);
        }

        // Whoever stands right beside the start or the end is not walked round: there is no other way to go.
        List<Vector2> WayRound(Vector2 from, Vector2 to, float room)
        {
            if (_withPeople == null)
            {
                _withPeople = new NavGrid(_sim.Office.Bounds);
                _roundPeople = new GridPathfinder(_withPeople);
            }
            _withPeople.CopyFrom(_sim.Nav, cell =>
            {
                for (int i = 0; i < _standing.Count; i++)
                {
                    float away = (_standing[i] - cell).sqrMagnitude;
                    if (away < Square(room) && away < (_standing[i] - from).sqrMagnitude && away < (_standing[i] - to).sqrMagnitude)
                        return true;
                }
                return false;
            });
            return _withPeople.IsWalkable(from) && _withPeople.IsWalkable(to) ? _roundPeople.FindPath(from, to) : null;
        }

        /// <summary>The nearest place to stand and talk to someone where they are now, or null if there is none.</summary>
        public Vector2? TalkSpot(AgentSim who, AgentSim partner)
        {
            Vector2 at = partner.Position;
            return Nearest(who.Position, p =>
            {
                float distance = Vector2.Distance(p, at);
                // A pixel inside the talking distance, because a walk may end that much short.
                return distance >= Settle && distance <= Talk - 1f &&
                    HasRoom(who, p, SettleDistance, partner, countWalkers: true) && _sim.Nav.LineClear(p, at);
            });
        }

        /// <summary>
        /// Close enough to talk, with room for both to stand where they are.
        /// Someone who is busy is not waited for: the talk is turned down.
        /// </summary>
        public bool CanTalkHere(AgentSim who, AgentSim partner)
        {
            float distance = Vector2.Distance(who.Position, partner.Position);
            if (distance > Talk)
                return false;
            if (partner.OffTheFloor && partner.State == AgentState.Walking)
                return false; // let them get out first
            if (partner.State == AgentState.Interacting || partner.State == AgentState.Talking)
                return true;
            return distance >= Crowded && !IsCrowded(who, who.Position, partner) && !IsCrowded(partner, partner.Position, who);
        }

        // Walkers count where they are going to stop, and only when choosing a new spot:
        // whoever already stands there stays, and the walker finds another on arrival.
        // The room asked for is in office pixels, like the distances above.
        bool HasRoom(AgentSim who, Vector2 point, float room, AgentSim except, bool countWalkers, bool clearOfSeats = true)
        {
            if (_sim.Privacy.IsOffLimits(who, point))
                return false;
            // Asked of everyone idle on every step, so no enumerators.
            var objects = _sim.Office.Objects;
            for (int i = 0; clearOfSeats && i < objects.Count; i++)
                if ((objects[i].UsePoint - point).sqrMagnitude < Square(room * Scale))
                    return false;
            var agents = _sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                var other = agents[i];
                if (other == who || other == except)
                    continue;
                bool walking = other.State == AgentState.Walking;
                if (walking && !countWalkers)
                    continue;
                if (((walking ? other.Destination : other.Position) - point).sqrMagnitude < Square(room * Scale))
                    return false;
            }
            return true;
        }

        static float Square(float x) => x * x;

        // Spreads out over the free cells, so whatever it finds can be walked to.
        Vector2? Nearest(Vector2 from, Func<Vector2, bool> suits)
        {
            var nav = _sim.Nav;
            Vector2Int start = nav.NearestFree(from);
            if (!nav.IsFree(start))
                return null;
            _queue.Clear();
            _seen.Clear();
            _queue.Enqueue(start);
            _seen.Add(start);
            while (_queue.Count > 0)
            {
                Vector2Int cell = _queue.Dequeue();
                Vector2 centre = nav.CentreOf(cell);
                if (suits(centre))
                    return centre;
                foreach (var step in Steps)
                {
                    Vector2Int next = cell + step;
                    if (nav.IsFree(next) && _seen.Add(next))
                        _queue.Enqueue(next);
                }
            }
            return null;
        }
    }
}
