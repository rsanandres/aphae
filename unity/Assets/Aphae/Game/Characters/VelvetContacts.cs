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
            public Reach(Transform arm, Transform hand, bool wing)
            {
                Arm=arm; Hand=hand; ArmScale=arm.localScale; HandScale=hand.localScale;
                Vector3 point = hand.position;
                if(wing) point = hand.GetComponent<Renderer>().bounds.min;
                Tip=arm.InverseTransformPoint(point);
            }
            public void Aim(Vector3 world, float ease, bool floating, bool wing)
            {
                Vector3 target = Arm.parent.InverseTransformPoint(world)-Arm.localPosition;
                if(floating)
                {
                    Hand.position=world;
                    return;
                }
                float length=Vector3.Scale(Tip,ArmScale).magnitude;
                float stretch=Mathf.Clamp(target.magnitude/Mathf.Max(.01f,length),.5f,3f);
                Quaternion rotation=Quaternion.FromToRotation(Vector3.Scale(Tip,ArmScale),target);
                Arm.localRotation=rotation;
                Arm.localScale=ArmScale*stretch;
                if(!wing) Hand.localScale=HandScale/stretch;
            }
        }
        public Vector3 LeftPoint => _floating ? _left.Hand.position : _left.Arm.TransformPoint(_left.Tip);
        public Vector3 RightPoint => _floating ? _right.Hand.position : _right.Arm.TransformPoint(_right.Tip);
        readonly Transform _root;
        readonly Reach _left, _right;
        readonly bool _floating, _wing;
        readonly Vector3 _leftRest, _rightRest;
        Renderer _target;
        CharacterPose _pose;
        public VelvetContacts(Transform root,string id)
        {
            _root=root; _floating=id=="alice"; _wing=id=="bob";
            var parts=root.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name,t=>t);
            string[] hands=id switch { "clara"=>new[]{"Dot","Dot.001"}, "dave"=>new[]{"Paw","Paw.001"}, "bob"=>new[]{"Wing","Wing.001"}, "emma"=>new[]{"Dot.009","Dot.010"}, _=>new[]{"Hand","Hand.001"} };
            _left=new Reach(parts["ArmLeft"],parts[hands[0]],_wing);
            _right=new Reach(parts["ArmRight"],parts[hands[1]],_wing);
            _leftRest=_left.Hand.localPosition; _rightRest=_right.Hand.localPosition;
        }
        public void Tick(CharacterPose pose,float clock,float ease)
        {
            _left.Hand.localScale=_left.HandScale; _right.Hand.localScale=_right.HandScale;
            _left.Hand.localPosition=_leftRest; _right.Hand.localPosition=_rightRest;
            if(pose!=CharacterPose.Play && pose!=CharacterPose.Sing) { _target=null; _pose=pose; return; }
            if(_pose!=pose || _target==null)
            {
                _pose=pose;
                var stage=Object.FindFirstObjectByType<PlayableSetStage>();
                string name=pose==CharacterPose.Play ? "Keyboard" : "Microphone stand";
                _target=stage==null?null:stage.GetComponentsInChildren<Renderer>().FirstOrDefault(r=>r.name==name);
            }
            if(_target==null) return;
            var bounds=_target.bounds;
            if(pose==CharacterPose.Sing)
                _right.Aim(new Vector3(bounds.center.x,Mathf.Lerp(bounds.center.y,bounds.max.y,.55f),bounds.center.z),ease,_floating,_wing);
            else
            {
                float spread=.14f*Mathf.Abs(_root.lossyScale.x);
                Vector3 left=bounds.ClosestPoint(bounds.center-_root.right*spread), right=bounds.ClosestPoint(bounds.center+_root.right*spread);
                left.y=bounds.max.y+.03f+.015f*Mathf.Sin(clock*5);
                right.y=bounds.max.y+.03f+.015f*Mathf.Sin(clock*7.5f+1.3f);
                _left.Aim(left,ease,_floating,_wing); _right.Aim(right,ease,_floating,_wing);
            }
        }
    }
}
