using System.Linq;
using UnityEngine;
namespace Aphae.Game
{
    /// <summary>Rigid cartoon reaches to the actual instrument surfaces. The detached ghost hands
    /// translate freely; other performers aim their own limb pivots, preserving hand size.</summary>
    public sealed class VelvetContacts
    {
        sealed class Reach
        {
            public Transform Arm, Hand;
            public Vector3 ArmScale, HandScale, Tip;
            readonly Vector3 _handRest;
            Quaternion _baseRotation;
            Vector3 _baseScale, _target;
            float _weight;
            Transform _sleeve;
            bool _poolContact, _checkedSleeve, _arcade;
            Vector3 _poolPoint, _releasePoint;
            readonly Vector3 _restTip, _wingTip;

            public void Hold(Vector3 world, float ease, bool floating, bool wing, bool carried = false, bool arcade = false)
            {
                _arcade = arcade;
                // The source tubes run diagonally in arm space. Align an extra
                // pivot with the reach to preserve thickness across long strokes.
                if (!floating && !wing && !_checkedSleeve)
                {
                    _checkedSleeve = true;
                    var tube = Arm.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.transform != Hand);
                    if (tube != null)
                    {
                        _sleeve = new GameObject(Arm.name + " sleeve").transform;
                        _sleeve.SetParent(Arm, false);
                        _sleeve.localRotation = Quaternion.LookRotation(Tip);
                        tube.transform.SetParent(_sleeve, true);
                    }
                }
                if (wing) Tip = _wingTip;
                // A cup, picker or whispering hand travels with the shoulder.
                // Pool rails and water contacts stay in world space.
                if (_poolContact && carried)
                    _poolPoint = Arm.parent.TransformPoint(_releasePoint);
                _poolPoint = _poolContact ? Vector3.Lerp(_poolPoint, world, ease) : world;
                if (carried && !floating && !wing)
                {
                    Vector3 from = Arm.position;
                    float reach = Arm.parent.TransformVector(Vector3.Scale(Tip, ArmScale)).magnitude;
                    _poolPoint = from + Vector3.ClampMagnitude(_poolPoint - from, reach * 1.8f);
                }
                _poolContact = true;
                Blend(_poolPoint, ease, floating, wing, pool: true);
            }

            void Release()
            {
                Tip = _restTip;
                _poolContact = false;
                _arcade = false;
                if (_sleeve != null) _sleeve.localScale = Vector3.one;
            }

            public Reach(Transform arm, Transform hand, bool wing)
            {
                Arm=arm; Hand=hand; ArmScale=arm.localScale; HandScale=hand.localScale;
                Vector3 point = hand.position;
                if(wing) point = hand.GetComponent<Renderer>().bounds.min;
                Tip = _restTip = arm.InverseTransformPoint(point);
                if (wing)
                {
                    var bounds = hand.GetComponent<Renderer>().bounds;
                    _wingTip = arm.InverseTransformPoint(bounds.center - Vector3.up * bounds.extents.y);
                }
                _handRest=hand.localPosition;
                _baseRotation=arm.localRotation; _baseScale=arm.localScale;
            }
            public void BeginFrame()
            {
                // The normal acting pose eases independently of the contact overlay.
                Arm.localRotation=_baseRotation; Arm.localScale=_baseScale;
                Hand.localPosition=_handRest; Hand.localScale=HandScale;
            }
            public void Blend(Vector3? world, float ease, bool floating, bool wing, bool pool = false)
            {
                if (_poolContact && world.HasValue && !pool) Release();
                _baseRotation=Arm.localRotation; _baseScale=Arm.localScale;
                if (world.HasValue)
                {
                    _target = world.Value;
                    _releasePoint = Arm.parent.InverseTransformPoint(_target);
                }
                else if (_poolContact)
                {
                    // Leave the prop with the character. A world-space point left
                    // behind the departing shoulder would pull the arm out of shape.
                    _target = Arm.parent.TransformPoint(_releasePoint);
                }
                _weight=Mathf.Lerp(_weight,world.HasValue?1:0,ease);
                if (_weight < .0001f)
                {
                    _weight = 0;
                    if (_poolContact) Release();
                    return;
                }
                Vector3 target = Arm.parent.InverseTransformPoint(_target)-Arm.localPosition;
                if(floating)
                {
                    Hand.position=Vector3.Lerp(Hand.position,_target,_weight);
                    return;
                }
                float length=Vector3.Scale(Tip,ArmScale).magnitude;
                float limit = wing && _poolContact ? 1.7f : 3f;
                if (_arcade) limit = wing ? 3f : 4.5f;
                float stretch = Mathf.Clamp(target.magnitude / Mathf.Max(.01f, length), .5f, limit);
                Vector3 size = ArmScale * stretch;
                // Dot's wing has no separate hand. Reach with the lower tip and
                // extend only along its long axis so it never balloons.
                if (wing && _poolContact) size = Vector3.Scale(ArmScale, new Vector3(1, stretch, 1));
                Quaternion rotation=Quaternion.FromToRotation(Vector3.Scale(Tip,size),target);
                Arm.localRotation=Quaternion.Slerp(_baseRotation,rotation,_weight);
                Arm.localScale=Vector3.Lerp(_baseScale,size,_weight);
                // Keep the Pool tip and sleeve until the last frame of the release.
                if (_poolContact && _sleeve != null)
                {
                    float width = ArmScale.x / Arm.localScale.x;
                    _sleeve.localScale = new Vector3(width, width, 1);
                }
                // Compensate the rendered stretch on every entry and exit frame.
                if(!wing) Hand.localScale=new Vector3(HandScale.x*ArmScale.x/Arm.localScale.x,
                    HandScale.y*ArmScale.y/Arm.localScale.y,HandScale.z*ArmScale.z/Arm.localScale.z);
            }
        }
        public Vector3 LeftPoint => _floating ? _left.Hand.position : _left.Arm.TransformPoint(_left.Tip);
        public Vector3 RightPoint => _floating ? _right.Hand.position : _right.Arm.TransformPoint(_right.Tip);
        readonly Transform _root;
        readonly Reach _left, _right;
        readonly bool _floating, _wing;
        Renderer _target;
        CharacterPose _pose;
        public VelvetContacts(Transform root,string id)
        {
            _root=root; _floating=id=="alice"; _wing=id=="bob";
            var parts=root.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name,t=>t);
            string[] hands=id switch { "clara"=>new[]{"Dot","Dot.001"}, "dave"=>new[]{"Paw","Paw.001"}, "bob"=>new[]{"Wing","Wing.001"}, "emma"=>new[]{"Dot.009","Dot.010"}, _=>new[]{"Hand","Hand.001"} };
            _left=new Reach(parts["ArmLeft"],parts[hands[0]],_wing);
            _right=new Reach(parts["ArmRight"],parts[hands[1]],_wing);
        }
        public void BeginFrame() { _left.BeginFrame(); _right.BeginFrame(); }

        /// <summary>Put the right hand on a world point. A whisper uses this for the hand by the mouth.</summary>
        public void Whisper(Vector3 world, float ease)
        {
            _left.Blend(null, ease, _floating, _wing);
            _right.Hold(world, ease, _floating, _wing, carried: true);
        }
        public void HoldBoth(Vector3 left, Vector3 right, float ease, bool carried = false, bool arcade = false)
        {
            _left.Hold(left, ease, _floating, _wing, carried, arcade);
            _right.Hold(right, ease, _floating, _wing, carried, arcade);
        }

        public void Tick(CharacterPose pose,float clock,float ease, bool harmony = false)
        {
            bool performing=pose==CharacterPose.Play || pose==CharacterPose.Sing;
            if(!performing) _target=null;
            else if(_pose!=pose || _target==null || !_target.gameObject.activeInHierarchy ||
                (pose == CharacterPose.Sing && harmony != (_target.name == "Harmony stand")))
            {
                var stage=Object.FindFirstObjectByType<PlayableSetStage>();
                string name=pose==CharacterPose.Play ? "Keyboard" : harmony ? "Harmony stand" : "Microphone stand";
                _target=stage==null?null:stage.GetComponentsInChildren<Renderer>().FirstOrDefault(r=>r.name==name);
            }
            _pose=pose;
            Vector3? leftTarget=null, rightTarget=null;
            if(_target!=null)
            {
                var bounds=_target.bounds;
                if(pose==CharacterPose.Sing)
                    rightTarget=new Vector3(bounds.center.x,Mathf.Lerp(bounds.center.y,bounds.max.y,.55f),bounds.center.z);
                else
                {
                    float spread=.14f*Mathf.Abs(_root.lossyScale.x);
                    Vector3 left=bounds.ClosestPoint(bounds.center-_root.right*spread), right=bounds.ClosestPoint(bounds.center+_root.right*spread);
                    left.y=bounds.max.y+.03f+.015f*Mathf.Sin(clock*5);
                    right.y=bounds.max.y+.03f+.015f*Mathf.Sin(clock*7.5f+1.3f);
                    leftTarget=left; rightTarget=right;
                }
            }
            _left.Blend(leftTarget,ease,_floating,_wing); _right.Blend(rightTarget,ease,_floating,_wing);
        }
    }
}
