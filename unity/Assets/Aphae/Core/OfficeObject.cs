using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Something in the office an agent can use: a desk, a couch, the coffee
    /// machine. Port of scenes/objects/interactable_object.gd and its three
    /// subclasses that furnish the default office.
    /// </summary>
    public sealed class OfficeObject
    {
        public string Id { get; private set; }
        public string Type { get; }
        public string DisplayName { get; }
        /// <summary>Centre of the object in world pixels.</summary>
        public Vector2 Position { get; set; }
        /// <summary>Sprite size in pixels, before the 1px outline.</summary>
        public Vector2Int Size { get; }
        /// <summary>Game minutes one use takes.</summary>
        public float InteractionDuration { get; }
        public int MaxOccupants { get; }
        public IReadOnlyDictionary<NeedType, float> NeedEffects { get; }
        /// <summary>False when the set mask already blocks this station, so it is not an obstacle twice.</summary>
        public bool BlocksNav { get; set; } = true;
        /// <summary>False for set geometry the player cannot drag.</summary>
        public bool IsMovable { get; set; } = true;
        /// <summary>For a booth in a set: the floor nobody else stands on during a confession.</summary>
        public PrivateArea? PrivateArea { get; set; }
        /// <summary>For a place that is not on the floor: how to get there and back. Null for anything used from its use point.</summary>
        public WayIn Way { get; set; }
        /// <summary>Who never uses it, by id.</summary>
        public IReadOnlyList<string> NotFor { get; set; } = System.Array.Empty<string>();

        readonly List<object> _occupants = new List<object>();
        Vector2? _customUsePoint;

        OfficeObject(string type, string displayName, Vector2Int size, float duration, int maxOccupants,
            Dictionary<NeedType, float> effects)
        {
            Type = type;
            DisplayName = displayName;
            Size = size;
            InteractionDuration = duration;
            MaxOccupants = maxOccupants;
            NeedEffects = effects;
        }

        /// <summary>The floor area the object covers, in world pixels.</summary>
        public Rect Footprint => FootprintAt(Position);
        public Rect FootprintAt(Vector2 centre) => new Rect(centre.x - Size.x * 0.5f, centre.y - Size.y * 0.5f, Size.x, Size.y);

        /// <summary>
        /// Where an agent stands to use the object: just in front of it
        /// (down the screen). The Godot build walks agents onto the object's
        /// centre; in 3D they stop here instead.
        /// </summary>
        public Vector2 UsePoint => _customUsePoint ?? UsePointAt(Position);
        public Vector2 UsePointAt(Vector2 centre) => centre + new Vector2(0f, Config.ObjectApproach);

        /// <summary>Whether this is something they would use at all, free or not.</summary>
        public bool Suits(AgentSim who)
        {
            for (int i = 0; i < NotFor.Count; i++)
                if (NotFor[i] == who.Id)
                    return false;
            return true;
        }

        public bool IsAvailable => _occupants.Count < MaxOccupants;
        public int OccupantCount => _occupants.Count;
        public bool IsOccupiedBy(object who) => _occupants.Contains(who);

        public bool Occupy(object who)
        {
            if (who == null || _occupants.Contains(who) || !IsAvailable)
                return false;
            _occupants.Add(who);
            return true;
        }

        public void Release(object who) => _occupants.Remove(who);

        public float EffectOn(NeedType need) => NeedEffects.TryGetValue(need, out float v) ? v : 0f;

        public const string PianoId = "piano"; // a station id, not its object type
        public const string ConfessionBooth = "confession_booth";
        public const string Cabinet = "cabinet";
        public const string AirHockey = "air_hockey";
        public const string DanceFloor = "dance_floor";

        public const string SwimRing = "swim_ring";
        public const string PoolEdge = "pool_edge";
        public const string DrinkTable = "drink_table";

        public const string PitchTable = "pitch_table";
        public const string CardWall = "card_wall";

        public static readonly string[] KnownTypes =
        {
            "desk", "harmony", "couch", "coffee_machine", ConfessionBooth, Cabinet, AirHockey, DanceFloor, SwimRing, PoolEdge, DrinkTable, PitchTable, CardWall,
        };

        /// <summary>Build an object of a known type, or null for an unknown one.</summary>
        public static OfficeObject Create(string type, Vector2 position)
        {
            OfficeObject obj;
            switch (type)
            {
                case "harmony": // Invitation only. The shared chorus awards the needs.
                    obj = new OfficeObject("harmony", "Harmony microphone", new Vector2Int(8, 8), 60f, 1,
                        new Dictionary<NeedType, float>());
                    break;
                case "desk": // an hour of work
                    obj = new OfficeObject("desk", "Desk", new Vector2Int(24, 16), 60f, 1,
                        new Dictionary<NeedType, float> { { NeedType.Productivity, 35f }, { NeedType.Energy, -5f } });
                    break;
                case "couch": // half an hour of rest
                    obj = new OfficeObject("couch", "Couch", new Vector2Int(32, 16), 30f, 1,
                        new Dictionary<NeedType, float> { { NeedType.Energy, 40f }, { NeedType.Productivity, -3f } });
                    break;
                case "coffee_machine": // a five minute coffee
                    obj = new OfficeObject("coffee_machine", "Coffee Machine", new Vector2Int(14, 14), 5f, 1,
                        new Dictionary<NeedType, float> { { NeedType.Hunger, 25f }, { NeedType.Energy, 10f } });
                    break;
                case ConfessionBooth: // time for a deep breath and one admission; it restores nothing
                    obj = new OfficeObject(ConfessionBooth, "Confession Booth", new Vector2Int(24, 16), 15f, 1,
                        new Dictionary<NeedType, float>());
                    break;
                case Cabinet: // a twenty-minute solo cabinet run
                    obj = new OfficeObject(Cabinet, "Arcade Cabinet", new Vector2Int(20, 16), 20f, 1,
                        new Dictionary<NeedType, float> { { NeedType.Productivity, 30f }, { NeedType.Energy, -3f } });
                    break;
                case AirHockey: // a brisk two-player table match once both players arrive
                    obj = new OfficeObject(AirHockey, "Air Hockey", new Vector2Int(32, 18), 12f, 1,
                        new Dictionary<NeedType, float> { { NeedType.Social, 25f }, { NeedType.Productivity, 20f }, { NeedType.Energy, -6f } });
                    break;
                case DanceFloor: // sixteen minutes on the lit tiles, alone or with company
                    obj = new OfficeObject(DanceFloor, "Dance Floor", new Vector2Int(16, 16), 16f, 1,
                        new Dictionary<NeedType, float> { { NeedType.Productivity, 15f }, { NeedType.Social, 15f }, { NeedType.Energy, -5f } });
                    break;
                case SwimRing: // twenty minutes afloat
                    obj = new OfficeObject(SwimRing, "Swim Ring", new Vector2Int(40, 40), 20f, 1,
                        new Dictionary<NeedType, float> { { NeedType.Productivity, 30f }, { NeedType.Social, 8f }, { NeedType.Energy, -4f } });
                    break;
                case PoolEdge: // sat on the side for twelve minutes with the water round their ankles
                    obj = new OfficeObject(PoolEdge, "Pool Edge", new Vector2Int(16, 16), 12f, 1,
                        new Dictionary<NeedType, float> { { NeedType.Productivity, 20f }, { NeedType.Social, 5f } });
                    break;
                case DrinkTable: // a drink sitting down
                    obj = new OfficeObject(DrinkTable, "Drinks Table", new Vector2Int(16, 16), 12f, 1,
                        new Dictionary<NeedType, float> { { NeedType.Hunger, 15f }, { NeedType.Energy, 10f }, { NeedType.Social, 8f } });
                    break;
                case PitchTable: // a seat at the round table, for a pitch or two
                    obj = new OfficeObject(PitchTable, "Round Table", new Vector2Int(16, 16), 20f, 1,
                        new Dictionary<NeedType, float> { { NeedType.Social, 12f }, { NeedType.Productivity, 22f }, { NeedType.Energy, -3f } });
                    break;
                case CardWall: // ten minutes with the cards
                    obj = new OfficeObject(CardWall, "Card Wall", new Vector2Int(16, 16), 10f, 1,
                        new Dictionary<NeedType, float> { { NeedType.Productivity, 18f }, { NeedType.Energy, -2f } });
                    break;
                default:
                    return null;
            }
            obj.Position = position;
            return obj;
        }

        /// <summary>
        /// A fixed station. It keeps the need effects of a known kind and
        /// sends agents to an explicit approach point. It does not block
        /// navigation; the set mask does that.
        /// </summary>
        public static OfficeObject CreateStation(string id, string type, string displayName, Vector2 position,
            Vector2 usePoint, float? durationMinutes = null, int? maxOccupants = null)
        {
            var template = Create(type, position);
            if (template == null)
                return null;
            var effects = new Dictionary<NeedType, float>();
            foreach (var kv in template.NeedEffects)
                effects[kv.Key] = kv.Value;
            return new OfficeObject(
                template.Type,
                string.IsNullOrEmpty(displayName) ? template.DisplayName : displayName,
                template.Size,
                durationMinutes ?? template.InteractionDuration,
                maxOccupants ?? template.MaxOccupants,
                effects)
            {
                Id = id,
                Position = position,
                _customUsePoint = usePoint,
                BlocksNav = false,
                IsMovable = false,
            };
        }
    }
}
