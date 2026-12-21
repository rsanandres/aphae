using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Builds a live office and simulation from set data, and checks that
    /// every spawn, seat, use point and walk target shares one walkable region.
    /// </summary>
    public static class PlayableSetBuilder
    {
        public static Office CreateOffice(PlayableSetDefinition set)
        {
            Rect bounds = set.FloorBounds;
            var office = new Office(bounds.xMin, bounds.width, bounds.height)
            {
                IsFixedLayout = !set.allowFurnitureDrag,
                StaticBlockedCells = set.BuildBlockedMask(),
            };

            foreach (var station in set.stations)
            {
                Vector2 approachSim = set.CellToSim(station.approachCol, station.approachRow);
                Vector2 objectSim = set.WorldXZToSim(station.useWorldX, station.useWorldZ);
                // Standing on the machine itself: shift the logical object along its facing
                // so the agent looks at the counter rather than at their own feet.
                if ((objectSim - approachSim).sqrMagnitude < 1f)
                    objectSim = approachSim + new Vector2(station.facingX, -station.facingZ) * 8f;

                float? duration = station.durationMinutes > 0f ? station.durationMinutes : (float?)null;
                int? capacity = station.maxOccupants > 0 ? station.maxOccupants : (int?)null;
                var obj = OfficeObject.CreateStation(
                    station.id,
                    station.kind,
                    string.IsNullOrEmpty(station.displayName) ? station.id : station.displayName,
                    objectSim,
                    approachSim,
                    duration,
                    capacity);
                if (obj == null)
                    continue;
                if (obj.Type == OfficeObject.ConfessionBooth)
                    obj.PrivateArea = new PrivateArea(set.WorldXZToSim(station.useWorldX, station.useWorldZ),
                        new Vector2(station.facingX, -station.facingZ), approachSim, set.primitiveCharacterScale * set.grid.pixelsPerUnit);
                if (station.way != null && station.way.Length > 0)
                    obj.Way = WayTo(set, station, approachSim);
                if (station.notFor != null)
                    obj.NotFor = station.notFor;
                office.PlaceExisting(obj);
            }
            if (set.seatPairs != null)
            {
                foreach (var pair in set.seatPairs)
                    office.AddSeatNeighbour(pair.a, pair.b);
            }
            return office;
        }

        // From the approach cell through the points in the data to the place itself.
        static WayIn WayTo(PlayableSetDefinition set, SetStationData station, Vector2 approach)
        {
            var points = new List<Vector2> { approach };
            var heights = new List<float> { 0f };
            foreach (var point in station.way)
            {
                points.Add(set.WorldXZToSim(point.x, point.z));
                heights.Add(point.y);
            }
            return new WayIn(points, heights, station.wayThrough);
        }

        public static Simulation CreateSimulation(PlayableSetDefinition set, int seed)
        {
            var office = CreateOffice(set);
            var place = PlaceLines.Load(set.place);
            var sim = new Simulation(seed, office, spawnCast: false, secrets: SecretPool.Load().At(place)) { SetId = set.id };
            sim.Conversations.Lines = sim.Conversations.Lines.At(place);
            if (sim.Producer != null)
                sim.Producer.Place = place;
            sim.Space.Scale = set.personalSpace > 0f ? set.personalSpace : 1f;
            sim.Space.WalkRoundPeople = set.walkRoundPeople;
            if (set.walkways != null)
                foreach (var way in set.walkways)
                    sim.Space.KeepClear(set.CellToSim(way.minCol, way.minRow), set.CellToSim(way.maxCol, way.maxRow));
            if (set.seatsPassedOver > 0)
                SeatTurns.Add(sim, set.seatsPassedOver);
            if (set.boothRestMinutes > 0f)
                sim.Secrets.BoothRestMinutes = set.boothRestMinutes;
            if (RoomActivities.AppliesTo(set))
                sim.Activities = RoomActivities.Attach(sim, set, place);
            if (place != null && !place.IsForWork) // a set that names no place is an office
                OffDutyReasons.Add(sim);

            foreach (var spawn in set.spawns)
            {
                var profile = PersonalityProfile.Load(spawn.id);
                if (profile == null)
                {
                    profile = new PersonalityProfile
                    {
                        Id = spawn.id,
                        Name = string.IsNullOrEmpty(spawn.displayName) ? spawn.id : spawn.displayName,
                    };
                }
                sim.AddAgent(profile, set.CellToSim(spawn.col, spawn.row));
            }
            sim.Activities?.OpenTheRoom();
            if (set.id == "velvet")
                VelvetDuet.Attach(sim);
            return sim;
        }

        /// <summary>
        /// Every spawn, station approach and walk target is free and in one
        /// connected region. A blocked cell or a second island fails the set.
        /// </summary>
        public static bool ValidateReachability(PlayableSetDefinition set, out string error)
        {
            error = null;
            if (set == null)
            {
                error = "Playable set definition is null.";
                return false;
            }
            var office = CreateOffice(set);
            var grid = new NavGrid(office.Bounds);
            grid.Rebuild(office.Obstacles(), office.StaticBlockedCells);

            if (grid.Columns != set.grid.columns || grid.Rows != set.grid.rows)
            {
                error = $"Grid dimensions {grid.Columns}x{grid.Rows} do not match expected {set.grid.columns}x{set.grid.rows}.";
                return false;
            }

            HashSet<Vector2Int> region = null;
            foreach (var spawn in set.spawns)
            {
                if (!Include(grid, set.CellToSim(spawn.col, spawn.row), "Spawn '" + spawn.id + "'", ref region, out error))
                    return false;
            }

            foreach (var obj in office.Objects)
            {
                if (!Include(grid, obj.UsePoint, "Station '" + (obj.Id ?? obj.DisplayName) + "'", ref region, out error))
                    return false;
            }

            foreach (var walk in set.walkTargets)
            {
                if (!Include(grid, set.CellToSim(walk.col, walk.row), "Walk target '" + walk.id + "'", ref region, out error))
                    return false;
            }
            return true;
        }

        static bool Include(NavGrid grid, Vector2 point, string label, ref HashSet<Vector2Int> region, out string error)
        {
            error = null;
            if (!grid.IsWalkable(point))
            {
                error = $"{label} at {point} is blocked.";
                return false;
            }
            Vector2Int cell = grid.CellOf(point);
            region ??= grid.Region(cell);
            if (!region.Contains(cell))
            {
                error = $"{label} at cell {cell} is unreachable.";
                return false;
            }
            return true;
        }
    }
}
