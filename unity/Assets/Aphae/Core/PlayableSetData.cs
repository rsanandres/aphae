using System;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// One playable room, loaded from Resources/Data/sets/&lt;id&gt;.json.
    /// A later set is another file of this shape: mask, seats, use points,
    /// camera limits and looks. No new code.
    /// </summary>
    [Serializable]
    public sealed class PlayableSetDefinition
    {
        public const string Studio = "studio", Velvet = "velvet", Arcade = "arcade", Pool = "pool", StoryRoom = "story_room";

        // The five filmed locations in call-sheet key order. Free play can also cycle through other sets.
        public static readonly System.Collections.Generic.IReadOnlyList<string> EpisodeSets =
            Array.AsReadOnly(new[] { Studio, Velvet, Arcade, Pool, StoryRoom });

        public string id = "";
        public string displayName = "";
        /// <summary>Order in the set cycle (1, 2, 3...). 0 sorts after ordered sets by id.</summary>
        public int order;
        public string visualAsset = "";
        public string paperVisualAsset = "";
        public float roomRotationY = 180f;
        public bool allowFurnitureDrag;
        public string defaultLook = "Night";
        public string[] supportedLooks = new[] { "Night", "Paper" };
        public float primitiveCharacterScale = 1f;
        /// <summary>How much more room people need here than in the office: their size in pixels against the office's 16 a unit. 1 keeps the office distances.</summary>
        public float personalSpace = 1f;
        /// <summary>How many of the seats of a kind used last are passed over for another free one. 0: everybody takes the nearest.</summary>
        public int seatsPassedOver;
        /// <summary>Parts of the room model left out when the set is played, by name.</summary>
        public string[] hiddenPreviewGroups = Array.Empty<string>();
        /// <summary>Parts of the room model put a little to the side when the set is played, so there is room to stand.</summary>
        public SetMovedGroup[] movedGroups = Array.Empty<SetMovedGroup>();
        /// <summary>Simple shapes added to the room model, such as a booth it was made without.</summary>
        public SetPropData[] props = Array.Empty<SetPropData>();
        /// <summary>What kind of place this is, as Resources/Data/places.json names it. Empty: every line may be said here.</summary>
        public string place = "";

        public SetGridConfig grid = new SetGridConfig();
        public SetCameraConfig camera = new SetCameraConfig();
        public SetLookConfig nightLook = new SetLookConfig();
        public SetLookConfig paperLook = new SetLookConfig();
        public SetFloorZone[] floorZones = Array.Empty<SetFloorZone>();
        public SetBlockedRect[] blockedRects = Array.Empty<SetBlockedRect>();
        /// <summary>Floor that is the way through: nobody stops on it while there is room anywhere else.</summary>
        public SetBlockedRect[] walkways = Array.Empty<SetBlockedRect>();
        /// <summary>People walk round whoever is standing, where there is room for it. Off: they brush past.</summary>
        public bool walkRoundPeople;
        public string[] blockedRows = Array.Empty<string>();
        public SetSpawnPoint[] spawns = Array.Empty<SetSpawnPoint>();
        public SetStationData[] stations = Array.Empty<SetStationData>();
        /// <summary>Floor cells an agent can be sent to, with no interaction. The red chair and the booth entrance are these. A booth someone can use is a station.</summary>
        public SetWalkTarget[] walkTargets = Array.Empty<SetWalkTarget>();
        /// <summary>Stations that sit next to each other, by id. Seat rivals needs one of these pairs and is unavailable when the list is empty.</summary>
        public SetSeatPair[] seatPairs = Array.Empty<SetSeatPair>();
        /// <summary>Game minutes before the same person confesses again. 0 keeps the usual six hours.</summary>
        public float boothRestMinutes;
        /// <summary>Two facing stations for a two-player match (such as opposite ends of an air hockey table).</summary>
        public SetSeatPair[] matchPairs = Array.Empty<SetSeatPair>();

        public static PlayableSetDefinition Load(string setId)
        {
            if (string.IsNullOrEmpty(setId))
                return null;
            var asset = Resources.Load<TextAsset>("Data/sets/" + setId);
            return asset != null ? FromJson(asset.text) : null;
        }

        /// <summary>Compare two sets for the O / set-button cycle: ordered sets first (1, 2, 3...), then by id.</summary>
        public static int CompareOrder(string idA, int orderA, string idB, int orderB)
        {
            int keyA = orderA > 0 ? orderA : int.MaxValue;
            int keyB = orderB > 0 ? orderB : int.MaxValue;
            int cmp = keyA.CompareTo(keyB);
            return cmp != 0 ? cmp : StringComparer.Ordinal.Compare(idA, idB);
        }

        public static PlayableSetDefinition FromJson(string json)
        {
            if (string.IsNullOrEmpty(json))
                return null;
            PlayableSetDefinition def;
            try
            {
                def = JsonUtility.FromJson<PlayableSetDefinition>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
            if (def == null)
                return null;
            def.Normalize();
            return def;
        }

        void Normalize()
        {
            grid ??= new SetGridConfig();
            camera ??= new SetCameraConfig();
            nightLook ??= new SetLookConfig();
            paperLook ??= new SetLookConfig();
            supportedLooks ??= new[] { "Night", "Paper" };
            hiddenPreviewGroups ??= Array.Empty<string>();
            movedGroups ??= Array.Empty<SetMovedGroup>();
            props ??= Array.Empty<SetPropData>();
            floorZones ??= Array.Empty<SetFloorZone>();
            blockedRects ??= Array.Empty<SetBlockedRect>();
            blockedRows ??= Array.Empty<string>();
            spawns ??= Array.Empty<SetSpawnPoint>();
            stations ??= Array.Empty<SetStationData>();
            walkTargets ??= Array.Empty<SetWalkTarget>();
            seatPairs ??= Array.Empty<SetSeatPair>();
            matchPairs ??= Array.Empty<SetSeatPair>();
        }

        public Rect FloorBounds => new Rect(
            grid.marginPixels,
            grid.marginPixels,
            grid.columns * grid.cellSizePixels,
            grid.rows * grid.cellSizePixels);

        public Vector2 CellToSim(int col, int row)
        {
            return new Vector2(
                grid.marginPixels + (col + 0.5f) * grid.cellSizePixels,
                grid.marginPixels + (row + 0.5f) * grid.cellSizePixels);
        }

        public Vector2Int SimToCell(Vector2 sim)
        {
            return new Vector2Int(
                Mathf.Clamp(Mathf.FloorToInt((sim.x - grid.marginPixels) / grid.cellSizePixels), 0, grid.columns - 1),
                Mathf.Clamp(Mathf.FloorToInt((sim.y - grid.marginPixels) / grid.cellSizePixels), 0, grid.rows - 1));
        }

        /// <summary>Same mapping as the office view when this floor uses its margin and pixels per unit.</summary>
        public Vector2 SimToWorldXZ(Vector2 sim)
        {
            float ppu = grid.pixelsPerUnit > 0f ? grid.pixelsPerUnit : Config.TileSize;
            float worldX = grid.floorOriginX + (sim.x - grid.marginPixels) / ppu;
            float worldZ = grid.floorOriginZ - (sim.y - grid.marginPixels) / ppu;
            return new Vector2(worldX, worldZ);
        }

        public Vector2 WorldXZToSim(float worldX, float worldZ)
        {
            float ppu = grid.pixelsPerUnit > 0f ? grid.pixelsPerUnit : Config.TileSize;
            float simX = grid.marginPixels + (worldX - grid.floorOriginX) * ppu;
            float simY = grid.marginPixels + (grid.floorOriginZ - worldZ) * ppu;
            return new Vector2(simX, simY);
        }

        public float FloorElevationAt(Vector2 sim)
        {
            Vector2Int cell = SimToCell(sim);
            float elevation = grid.floorElevation;
            foreach (var zone in floorZones)
            {
                if (cell.x >= zone.minCol && cell.x <= zone.maxCol &&
                    cell.y >= zone.minRow && cell.y <= zone.maxRow &&
                    zone.elevation > elevation)
                {
                    elevation = zone.elevation;
                }
            }
            return elevation;
        }

        public bool[] BuildBlockedMask()
        {
            int cols = Mathf.Max(1, grid.columns);
            int rows = Mathf.Max(1, grid.rows);
            var mask = new bool[cols * rows];

            foreach (var rect in blockedRects)
            {
                int c0 = Mathf.Clamp(rect.minCol, 0, cols - 1);
                int c1 = Mathf.Clamp(rect.maxCol, 0, cols - 1);
                int r0 = Mathf.Clamp(rect.minRow, 0, rows - 1);
                int r1 = Mathf.Clamp(rect.maxRow, 0, rows - 1);
                for (int r = r0; r <= r1; r++)
                    for (int c = c0; c <= c1; c++)
                        mask[r * cols + c] = true;
            }

            if (blockedRows != null)
            {
                int maxRows = Mathf.Min(rows, blockedRows.Length);
                for (int r = 0; r < maxRows; r++)
                {
                    string line = blockedRows[r];
                    if (string.IsNullOrEmpty(line))
                        continue;
                    int maxCols = Mathf.Min(cols, line.Length);
                    for (int c = 0; c < maxCols; c++)
                    {
                        if (line[c] == '#')
                            mask[r * cols + c] = true;
                    }
                }
            }

            return mask;
        }

        public SetStationData FindStation(string stationId)
        {
            if (string.IsNullOrEmpty(stationId))
                return null;
            foreach (var station in stations)
                if (station.id == stationId)
                    return station;
            return null;
        }
    }

    /// <summary>A named part of the room model and how far it is moved, in the same axes as the stations.</summary>
    [Serializable]
    public sealed class SetMovedGroup
    {
        public string name;
        public float x, y, z;
        public float scale = 1f;
    }

    [Serializable]
    public sealed class SetGridConfig
    {
        public int columns = 75;
        public int rows = 40;
        public float cellSizePixels = NavGrid.CellSize;
        public float pixelsPerUnit = Config.TileSize;
        public float marginPixels = Config.OfficeMargin;
        public float floorOriginX = -9.375f;
        public float floorOriginZ = 5.0f;
        public float floorElevation;
    }

    [Serializable]
    public sealed class SetCameraConfig
    {
        public float defaultYaw;
        public float defaultPitch = 42f;
        public float defaultDistance = 26f;
        public float minDistance = 6f;
        public float maxDistance = 34f;
        public float followDistance = 13f;
        public float focusX;
        public float focusY = 0.5f;
        public float focusZ;
        public float panHalfExtentX = 10f;
        public float panHalfExtentZ = 6f;
        public float fieldOfView = 30f;
    }

    [Serializable]
    public sealed class SetLookConfig
    {
        public float[] backgroundColor = new[] { 0.14f, 0.10f, 0.22f };
        public float[] ambientSky = new[] { 0.64f, 0.68f, 0.95f };
        public float[] ambientEquator = new[] { 0.44f, 0.37f, 0.55f };
        public float[] ambientGround = new[] { 0.32f, 0.21f, 0.26f };
        public float[] keyRotation = new[] { 48f, 32f, 0f };
        public float[] keyColor = new[] { 1f, 0.84f, 0.73f };
        public float keyIntensity = 0.86f;
        public float keyShadowStrength = 0.65f;
        public float[] warmPosition = new[] { -5f, 4f, 2f };
        public float[] warmColor = new[] { 1f, 0.86f, 0.70f };
        public float warmIntensity = 18f;
        public float warmRange = 10f;
        public float[] coolPosition = new[] { 4f, 5f, 1f };
        public float[] coolColor = new[] { 0.52f, 0.73f, 1f };
        public float coolIntensity = 24f;
        public float coolRange = 10f;

        public static Color ToColor(float[] rgb, Color fallback)
        {
            if (rgb == null || rgb.Length < 3)
                return fallback;
            return new Color(rgb[0], rgb[1], rgb[2], rgb.Length >= 4 ? rgb[3] : 1f);
        }
    }

    /// <summary>One shape or model added to the room. It is only scenery: the blocked cells keep people off it.</summary>
    [Serializable]
    public sealed class SetPropData
    {
        public string name = "";
        /// <summary>Optional Resources model in the same orientation as the room, with its own materials.</summary>
        public string model = "";
        /// <summary>Box, Cylinder (upright) or Sphere.</summary>
        public string shape = "Box";
        /// <summary>The part of the room model whose material it wears, so it matches in every look.</summary>
        public string material = "";
        /// <summary>Shape centre or model origin in station coordinates.</summary>
        public float x, y, z;
        /// <summary>Width, height and depth.</summary>
        public float[] size = new[] { 1f, 1f, 1f };
    }

    [Serializable]
    public sealed class SetFloorZone
    {
        public string name = "";
        public int minCol;
        public int minRow;
        public int maxCol;
        public int maxRow;
        public float elevation;
    }

    [Serializable]
    public sealed class SetBlockedRect
    {
        public string name = "";
        public int minCol;
        public int minRow;
        public int maxCol;
        public int maxRow;
    }

    [Serializable]
    public sealed class SetSpawnPoint
    {
        public string id = "";
        public string displayName = "";
        public int col;
        public int row;
    }

    [Serializable]
    public sealed class SetStationData
    {
        public string id = "";
        public string displayName = "";
        public string kind = "couch";
        public string pose = "Sit";
        public int approachCol;
        public int approachRow;
        public float useWorldX;
        public float useWorldY;
        public float useWorldZ;
        /// <summary>Visual seat adjustment inside an existing station, leaving the floor and private area intact.</summary>
        public float seatOffsetX, seatOffsetZ;
        public float facingX;
        public float facingZ = -1f;
        public float durationMinutes;
        public int maxOccupants = 1;
        /// <summary>For a place that is not on the floor: the points between the approach cell and the place itself, in the same space as it.</summary>
        public SetWayPoint[] way = Array.Empty<SetWayPoint>();
        /// <summary>What that way goes through, such as a ladder. One person at a time is on the move on ways through the same thing.</summary>
        public string wayThrough = "";
        /// <summary>Ids of people who never use it.</summary>
        public string[] notFor = Array.Empty<string>();
    }

    [Serializable]
    public sealed class SetWayPoint
    {
        public float x, y, z;
    }

    /// <summary>Two stations a producer may ask people to share. The ids are station ids.</summary>
    [Serializable]
    public sealed class SetSeatPair
    {
        public string a = "";
        public string b = "";
    }

    /// <summary>A place to walk to that is not a seat or a machine.</summary>
    [Serializable]
    public sealed class SetWalkTarget
    {
        public string id = "";
        public int col;
        public int row;
    }
}
