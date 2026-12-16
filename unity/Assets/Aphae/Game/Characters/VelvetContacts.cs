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
            public Reach(Transform arm, Transform hand, bool wing)
            {
                Arm=arm; Hand=hand; ArmScale=arm.localScale; HandScale=hand.localScale;
                Vector3 point = hand.position;
                if(wing) point = hand.GetComponent<Renderer>().bounds.min;
                Tip=arm.InverseTransformPoint(point);
                _handRest=hand.localPosition;
                _baseRotation=arm.localRotation; _baseScale=arm.localScale;
            }
            public void BeginFrame()
            {
                // The normal acting pose eases independently of the contact overlay.
                Arm.localRotation=_baseRotation; Arm.localScale=_baseScale;
                Hand.localPosition=_handRest; Hand.localScale=HandScale;
            }
            public void Blend(Vector3? world, float ease, bool floating, bool wing)
            {
                _baseRotation=Arm.localRotation; _baseScale=Arm.localScale;
                if(world.HasValue) _target=world.Value;
                _weight=Mathf.Lerp(_weight,world.HasValue?1:0,ease);
                if(_weight < .0001f) { _weight=0; return; }
                Vector3 target = Arm.parent.InverseTransformPoint(_target)-Arm.localPosition;
                if(floating)
                {
                    Hand.position=Vector3.Lerp(Hand.position,_target,_weight);
                    return;
                }
                float length=Vector3.Scale(Tip,ArmScale).magnitude;
                float stretch=Mathf.Clamp(target.magnitude/Mathf.Max(.01f,length),.5f,3f);
                Quaternion rotation=Quaternion.FromToRotation(Vector3.Scale(Tip,ArmScale),target);
                Arm.localRotation=Quaternion.Slerp(_baseRotation,rotation,_weight);
                Arm.localScale=Vector3.Lerp(_baseScale,ArmScale*stretch,_weight);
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
        public void HoldRight(Vector3 world, float ease) => _right.Blend(world, ease, _floating, _wing);
        public void Tick(CharacterPose pose,float clock,float ease)
        {
            bool performing=pose==CharacterPose.Play || pose==CharacterPose.Sing;
            if(!performing) _target=null;
            else if(_pose!=pose || _target==null)
            {
                var stage=Object.FindFirstObjectByType<PlayableSetStage>();
                string name=pose==CharacterPose.Play ? "Keyboard" : "Microphone stand";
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
