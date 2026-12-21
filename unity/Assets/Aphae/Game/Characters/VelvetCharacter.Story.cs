using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    public sealed partial class VelvetCharacter
    {
        string _station;
        bool _stuck, _pin, _pitch;
        PitchAnswer _answer;
        float _beat, _atStation, _carry, _accent, _lift;
        Vector3 _source, _destination;
        Transform _cup, _picker, _shaft, _pad, _collar;

        public bool CarryingCard => _carry > 0;
        public Vector3 CardPoint { get; private set; }

        public void ReadStory(OfficeObject item, bool stuck)
        {
            string station = item?.Type;
            PickerSide = item?.Id == "wall_left" ? 1 : -1;
            if (_station != station || stuck != _stuck) _atStation = 0;
            _station = station;
            _stuck = stuck;
            if (station != OfficeObject.PitchTable) _beat = 0;
            if (station != OfficeObject.CardWall) _carry = 0;
        }

        public void Pitch()
        {
            _pitch = true;
            _beat = 2.6f;
        }

        public void Answer(PitchAnswer answer)
        {
            _pitch = false;
            _answer = answer;
            _beat = 2.6f;
        }

        public void HandleCard(bool pin, Vector3 from, Vector3 to)
        {
            _carry = 2.45f;
            _pin = pin;
            _source = pin ? transform.position + transform.rotation * new Vector3(PickerSide * .78f, .95f, .72f) : from;
            _destination = to;
            CardPoint = _source;
        }

        // The inward hand has the whole board within the telescoping picker's sweep.
        int PickerSide { get; set; }

        static float Ramp(float t, float start, float end) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));

        void StoryPose(float delta, ref Vector3 body, ref Vector3 offset, ref Vector3 head, ref float lids)
        {
            _atStation += delta;
            _beat = Mathf.Max(0, _beat - delta);
            _carry = Mathf.Max(0, _carry - delta);
            float pace = AgentId switch { "emma" => 1.23f, "bob" => .82f, "alice" => .9f, _ => 1 };
            float wave = Mathf.Sin(_atStation * pace * 2);
            bool boo = AgentId == "alice";
            Vector3 look = default;
            switch (_station)
            {
                case OfficeObject.PitchTable:
                    float t = 2.6f - _beat;
                    // Wind up, open, then underline the last word with a second shorter stroke.
                    _accent = Ramp(t, .12f, .46f) - .54f * Ramp(t, .75f, 1.15f)
                        + .39f * Ramp(t, 1.15f, 1.48f) - .85f * Ramp(t, 1.78f, 2.48f);
                    bool no = !_pitch && _answer == PitchAnswer.ShootsDown;
                    body = new Vector3(boo ? 0 : (no ? -5 : 5) * _accent, (no ? -17 : 14) * _accent, 0);
                    look = new Vector3(no ? -8 : 10 * Mathf.Sin(t * 8), no ? 23 * Mathf.Sin(t * 9) : -14, _pitch ? -6 : 9) * _accent;
                    break;
                case OfficeObject.CardWall:
                    float sweep = Mathf.Sin(_atStation * 1.3f * pace);
                    body = new Vector3(boo ? 0 : -5, PickerSide * 15 + sweep * 10, 0);
                    look = new Vector3(-17 + wave * 10, sweep * 20, 8);
                    if (CarryingCard)
                    {
                        float elapsed = 2.45f - _carry;
                        float u = Ramp(elapsed, .62f, 1.76f);
                        float arc = Mathf.Sin(u * Mathf.PI);
                        CardPoint = Vector3.Lerp(_source, _destination, u) + new Vector3(0, .19f, -.13f) * arc;
                        _lift = Ramp(elapsed, 0, .49f) * Ramp(_carry, 0, .49f);
                        Vector3 aim = CardPoint - transform.position;
                        body.y = Mathf.Clamp(aim.x * 17, -33, 33);
                        look = new Vector3(-Mathf.Clamp((aim.y - 1) * 19, 0, 26), body.y * .45f, 0);
                    }
                    break;
                case "desk":
                    _accent = _stuck ? Ramp(_atStation, .06f, .6f) : 0;
                    body = new Vector3(boo ? 0 : 3 + 7 * _accent, -10 * _accent, 0);
                    look = new Vector3(18 + wave * 7, wave * 9, -16) * _accent;
                    lids = 1 - .52f * _accent;
                    break;
                case OfficeObject.DrinkTable:
                    float sip = Mathf.Repeat(_atStation * pace, 4.5f);
                    _lift = Ramp(sip, .6f, 1.38f) - Ramp(sip, 2.1f, 3);
                    body = new Vector3(boo ? 0 : -4 * _lift, -7, 0);
                    look = new Vector3(-9, -12, 6) * _lift;
                    lids = 1 - .56f * _lift;
                    break;
                case "coffee_machine" when boo:
                    // The face and hem are one surface. Keep the hem level even in a sad mood.
                    body = head = Vector3.zero;
                    offset = Vector3.zero;
                    return;
                case OfficeObject.ConfessionBooth:
                    body = new Vector3(0, body.y, 0);
                    break;
                default:
                    return;
            }
            if (boo) body.y += look.y * .65f;
            else head = look * (AgentId == "emma" ? .3f : 1);
            Vector3 hip = Vector3.up * HipHeight;
            offset = hip - Quaternion.Euler(body) * hip;
            if (_pose.IsSeated())
            {
                // Exported hips sit .02 above the base. Flat-bottomed costumes
                // also pivot on their leading edge as they lean.
                float radius = AgentId switch { "dave" => .33f, "clara" => .19f, _ => 0 };
                offset.y += .02f + radius * Mathf.Sin(Mathf.Abs(body.x) * Mathf.Deg2Rad) / transform.lossyScale.y;
                if (boo && _station == "desk") offset.z += .11f / transform.lossyScale.y;
            }
        }

        float GripOffset => AgentId switch { "alice" => .247f, "bob" => .11f, _ => .164f };

        bool StoryHands(Vector3? whisper = null)
        {
            bool boo = AgentId == "alice";
            float side = boo ? .79f : AgentId == "clara" ? .54f : .46f;
            float high = boo ? .69f : AgentId == "emma" ? .48f : .57f;
            Vector3 left = new Vector3(side, high - .23f, .32f);
            Vector3 right = new Vector3(-side, high - .23f, .32f);
            Vector3 at = transform.TransformPoint(Vector3.up * HipHeight);
            switch (_station)
            {
                case OfficeObject.PitchTable:
                    if (_pitch)
                    {
                        right += new Vector3(-.11f, .74f, .12f) * _accent;
                        left += new Vector3(.07f, .42f, .17f) * _accent;
                    }
                    else
                    {
                        float response = _answer == PitchAnswer.Builds ? .75f : _answer == PitchAnswer.ShootsDown ? .43f : .24f;
                        left += new Vector3(.21f, response, .11f) * _accent;
                        right += new Vector3(0, .33f, .16f) * _accent;
                    }
                    break;
                case OfficeObject.CardWall:
                    Vector3 think = new Vector3(side * .75f, high + .21f, boo ? .72f : .41f);
                    Vector3 target = think;
                    if (CarryingCard)
                    {
                        float rise = Mathf.Clamp01((CardPoint.y - .7f) / 1.8f);
                        float across = Mathf.Clamp01(Mathf.Abs(CardPoint.x - transform.position.x) / 2.8f);
                        float steer = Mathf.Lerp(-.13f, .19f, across);
                        target = Vector3.Lerp(think, new Vector3(side + steer, high + .06f + .39f * rise, boo ? .58f : .4f), _lift);
                    }
                    if (PickerSide > 0) left = target;
                    else right = new Vector3(-target.x, target.y, target.z);
                    break;
                case "desk" when _stuck:
                    right = new Vector3(-side, high + .47f + .035f * Mathf.Sin(_atStation * 6), .28f);
                    left = new Vector3(side, .58f, .56f);
                    break;
                case OfficeObject.DrinkTable:
                    // Aim the near edge of the tilted lid at the moving mouth.
                    var mouth = _parts[MouthPart(AgentId)].Transform;
                    Vector3 lips = Quaternion.Inverse(transform.rotation) * (mouth.position - at);
                    float reach = AgentId switch { "bob" => .23f, "clara" => .13f, "alice" => .11f, _ => .1f };
                    Vector3 grip = lips + new Vector3(-GripOffset, -.105f, reach + .11f);
                    right = Vector3.Lerp(new Vector3(-side, high - .15f, boo ? .68f : .47f), grip, _lift);
                    break;
                case "coffee_machine" when boo:
                    right = new Vector3(-.63f, 1.26f, .5f);
                    left = new Vector3(.71f, .79f, .32f);
                    break;
                default:
                    return false;
            }
            Vector3 Point(Vector3 local) => at + transform.rotation * local;
            // The inward hand stays on the picker. Only the free hand comes to the mouth.
            var positive = whisper.HasValue && PickerSide < 0 ? whisper.Value : Point(left);
            var negative = whisper.HasValue && PickerSide > 0 ? whisper.Value : Point(right);
            _contacts.HoldBoth(positive, negative, _ease, carried: true);
            return true;
        }

        // The cup and picker can first appear long after the room changed looks.
        internal System.Action<GameObject> DressStoryProp;

        Transform Prop(string path)
        {
            var prop = Instantiate(Resources.Load<GameObject>("Props/" + path), transform, false).transform;
            prop.localScale = Vector3.zero;
            DressStoryProp?.Invoke(prop.gameObject);
            return prop;
        }

        void UpdateStoryProps(float delta)
        {
            bool drink = _station == OfficeObject.DrinkTable;
            if (drink && _cup == null) _cup = Prop("StoryLatte");
            if (_cup != null)
            {
                float size = Mathf.MoveTowards(_cup.localScale.x, drink ? 1 / transform.lossyScale.x : 0, delta * 4);
                _cup.gameObject.SetActive(size > 0);
                _cup.localScale = Vector3.one * size;
                _cup.SetPositionAndRotation(RightHandPoint + transform.right * GripOffset,
                    transform.rotation * Quaternion.Euler(-27 * _lift, 0, 0));
            }
            if (CarryingCard && _picker == null)
            {
                _picker = Prop("CardPicker");
                _shaft = _picker.Find("Picker shaft");
                _pad = _picker.Find("Picker pad");
                _collar = _picker.Find("Picker collar");
            }
            if (_picker == null) return;
            float open = CarryingCard ? Ramp(2.45f - _carry, 0, .16f) * Ramp(_carry, 0, .26f) : 0;
            _picker.gameObject.SetActive(open > 0);
            if (open <= 0) return;
            Vector3 grip = PickerSide > 0 ? LeftHandPoint : RightHandPoint;
            Vector3 tip = CardPoint - Vector3.forward * .03f;
            Vector3 ray = tip - grip;
            float length = Mathf.Lerp(.23f, ray.magnitude, _pin && _carry > 1 ? 1 : _lift);
            _picker.SetPositionAndRotation(grip, Quaternion.FromToRotation(Vector3.up, ray));
            _picker.localScale = Vector3.one * (open / transform.lossyScale.x);
            _shaft.localPosition = Vector3.up * (length * .5f);
            _shaft.localScale = new Vector3(1, length, 1);
            _pad.localPosition = Vector3.up * (length - .015f);
            _collar.localPosition = Vector3.up * (length - .055f);
        }
    }
}
