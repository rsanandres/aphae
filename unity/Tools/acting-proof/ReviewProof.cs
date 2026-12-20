using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Aphae.Core;
using Aphae.Game;
using UnityEngine;

// Review proof from the normal game camera, with the real navigation and station poses.
public static class VelvetReviewProof
{
    static async Task Frames(int count)
    {
        int until=Time.frameCount+count;
        while(Time.frameCount<until) await Task.Delay(1);
    }
    sealed class Capture : IDisposable
    {
        readonly Camera _camera;
        readonly Canvas _canvas;
        readonly RenderTexture _target, _previous;
        readonly RenderMode _mode;
        readonly Camera _uiCamera;
        readonly float _plane;
        public readonly string Folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../VelvetProof"));
        public Capture(GameRoot root)
        {
            _camera=root.CameraRig.Camera; _canvas=root.Hud.Canvas;
            _previous=_camera.targetTexture; _mode=_canvas.renderMode; _uiCamera=_canvas.worldCamera; _plane=_canvas.planeDistance;
            _target=new RenderTexture(1280,720,24); _target.Create();
            _camera.targetTexture=_target; _canvas.renderMode=RenderMode.ScreenSpaceCamera; _canvas.worldCamera=_camera; _canvas.planeDistance=2;
            Directory.CreateDirectory(Folder);
        }
        public void Save(string name)
        {
            Canvas.ForceUpdateCanvases(); _camera.Render();
            var previous=RenderTexture.active; RenderTexture.active=_target;
            var texture=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try { texture.ReadPixels(new Rect(0,0,1280,720),0,0); texture.Apply(); File.WriteAllBytes(Path.Combine(Folder,name+".png"),texture.EncodeToPNG()); }
            finally { RenderTexture.active=previous; UnityEngine.Object.DestroyImmediate(texture); }
        }
        public void Dispose()
        {
            _camera.targetTexture=_previous; _canvas.renderMode=_mode; _canvas.worldCamera=_uiCamera; _canvas.planeDistance=_plane;
            _target.Release(); UnityEngine.Object.DestroyImmediate(_target);
        }
    }
    public static async Task<string> Run()
    {
        var root=UnityEngine.Object.FindFirstObjectByType<GameRoot>();
        float captureDelta=Time.captureDeltaTime;
        bool hadOffice=PlayerPrefs.HasKey("aphae.look"); int officeLook=PlayerPrefs.GetInt("aphae.look");
        bool hadVelvet=PlayerPrefs.HasKey("aphae.look.velvet"); string velvetLook=PlayerPrefs.GetString("aphae.look.velvet");
        Time.captureDeltaTime=1f/60;
        var notes=new StringBuilder("Normal 1280x720 camera; fixed 60 Hz game frames for repeatable pose sampling.\n");
        root.Loop.StartRun();
        using(var capture=new Capture(root))
        try
        {
            root.Sets.Activate("office");
            root.ActiveSim.Brain=_=>Decision.Idle; root.ActiveSim.EarlySocialHook=false; root.ActiveSim.Clock.SetSpeed(1);
            foreach(var agent in root.ActiveSim.Agents) agent.Execute(Decision.Idle);
            if(root.AgentViews.Count!=3) throw new Exception("Office must have exactly three agents");
            for(int look=0;look<root.Styles.Presets.Count;look++)
            {
                root.Styles.Apply(look); await Frames(30);
                capture.Save("office-"+root.Styles.Current.Name.ToLowerInvariant().Replace(' ','-'));
            }
            capture.Save("office");
            root.Sets.Activate("studio");
            var sim=root.ActiveSim; sim.Brain=_=>Decision.Idle; sim.EarlySocialHook=false;
            foreach(var a in sim.Agents) a.Execute(Decision.Idle);
            foreach(string id in new[]{"bob","emma"})
            {
                var view=root.AgentViews.First(v=>v.Agent.Id==id);
                var start=view.Agent.Position;
                var couch=sim.Office.Objects.First(o=>o.Type=="couch");
                foreach(int speed in new[]{1,2,3})
                {
                    view.Agent.Execute(Decision.Idle); view.Agent.Position=start; view.Snap();
                    sim.Clock.SetSpeed(speed); view.Agent.Execute(Decision.GoTo(couch));
                    await Frames(4);
                    for(int frame=0;frame<3;frame++)
                    {
                        await Frames(frame==0?1:frame==1?5:8);
                        var actor=(VelvetCharacter)view.Visual;
                        if(actor.Pose!=CharacterPose.Walk) throw new Exception(id+" not walking at "+speed+"x");
                        string name=id+"-walk-"+speed+"x-"+frame;
                        capture.Save(name);
                        var leg=actor.GetComponentsInChildren<Transform>().First(t=>t.name=="LegLeft");
                        notes.AppendLine(name+" frame="+Time.frameCount+" leg="+leg.localEulerAngles+" position="+view.Agent.Position);
                    }
                }
                view.Agent.Execute(Decision.Idle);
            }
            root.Sets.Activate("velvet");
            root.Sets.SelectLook("Night");
            sim=root.ActiveSim; sim.Brain=_=>Decision.Idle; sim.EarlySocialHook=false; sim.Clock.SetSpeed(1);
            foreach(var a in sim.Agents) a.Execute(Decision.Idle);
            foreach(var job in new[]{("bob","piano"),("clara","microphone")})
            {
                var view=root.AgentViews.First(v=>v.Agent.Id==job.Item1);
                var station=sim.Office.Objects.First(o=>o.Id==job.Item2);
                view.Agent.Execute(Decision.GoTo(station));
                int deadline=Time.frameCount+2400;
                while(view.Agent.UsingObject!=station && Time.frameCount<deadline) await Frames(1);
                if(view.Agent.UsingObject!=station) throw new Exception(job.Item1+" did not reach "+job.Item2);
                foreach(string direction in new[]{"enter","leave"})
                {
                    if(direction=="leave") view.Agent.Execute(Decision.Idle);
                    for(int frame=0;frame<4;frame++)
                    {
                        await Frames(frame==0?1:frame==1?3:frame==2?7:20);
                        string name=job.Item2+"-"+direction+"-"+frame;
                        capture.Save(name);
                        var actor=(VelvetCharacter)view.Visual;
                        notes.AppendLine(name+" frame="+Time.frameCount+" pose="+actor.Pose+" right="+actor.RightHandPoint);
                    }
                    await Frames(45);
                }
            }
            await CloseUps(root, capture, notes);
            root.Sets.SelectLook("Paper"); await Frames(45); capture.Save("velvet-paper");
            File.WriteAllText(Path.Combine(capture.Folder,"review-sequence.txt"),notes.ToString());
            return notes.ToString();
        }
        finally
        {
            Time.captureDeltaTime=captureDelta;
            if(hadOffice) PlayerPrefs.SetInt("aphae.look",officeLook); else PlayerPrefs.DeleteKey("aphae.look");
            if(hadVelvet) PlayerPrefs.SetString("aphae.look.velvet",velvetLook); else PlayerPrefs.DeleteKey("aphae.look.velvet");
        }
    }
    static async Task CloseUps(GameRoot root, Capture capture, StringBuilder notes)
    {
        var camera=root.CameraRig.Camera;
        var position=camera.transform.position; var rotation=camera.transform.rotation;
        bool orthographic=camera.orthographic; float size=camera.orthographicSize;
        camera.orthographic=true;
        var views=root.AgentViews.ToArray();
        foreach(var view in views) view.enabled=false;
        try
        {
            async Task Frame(AgentView view, string name)
            {
                Vector3 target=view.transform.position+Vector3.up*.62f*view.transform.lossyScale.y;
                camera.orthographicSize=.55f*view.transform.lossyScale.y;
                camera.transform.rotation=Quaternion.Euler(8,0,0);
                camera.transform.position=target-camera.transform.forward*8;
                await Frames(2);
                capture.Save(name);
                notes.AppendLine(name);
            }
            var mona=root.AgentViews.First(v=>v.Agent.Id=="dave");
            var cat=(VelvetCharacter)mona.Visual;
            mona.transform.rotation=Quaternion.Euler(0,180,0);
            cat.SetPose(CharacterPose.Idle); cat.SetLocomotion(0); cat.SetMood(VelvetMood.Smug); cat.SetSpeaking(false);
            cat.LookAt(mona.transform.position+mona.transform.right*2f+Vector3.up);
            for(int i=0;i<40;i++) cat.Tick(1f/60,1f/60);
            await Frame(mona,"mona-head-turned");
            var boo=root.AgentViews.First(v=>v.Agent.Id=="alice");
            var ghost=(VelvetCharacter)boo.Visual;
            boo.transform.rotation=Quaternion.Euler(0,180,0);
            ghost.LookAt(null); ghost.SetPose(CharacterPose.Idle); ghost.SetLocomotion(0); ghost.SetSpeaking(false);
            foreach(var mood in new[]{VelvetMood.Happy,VelvetMood.Nervous,VelvetMood.Smug})
            {
                ghost.SetMood(mood);
                for(int i=0;i<50;i++) ghost.Tick(0,1f/60);
                await Frame(boo,"boo-"+mood.ToString().ToLowerInvariant());
            }
        }
        finally
        {
            foreach(var view in views) view.enabled=true;
            camera.orthographic=orthographic; camera.orthographicSize=size;
            camera.transform.SetPositionAndRotation(position,rotation);
        }
    }
}
