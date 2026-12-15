using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Aphae.Core;
using Aphae.Game;
using UnityEngine;
public static class VelvetSequence
{
    public static async Task<string> Run()
    {
        var root = UnityEngine.Object.FindFirstObjectByType<GameRoot>();
        root.Loop.StartRun(); root.Sets.Activate("studio");
        var sim = root.ActiveSim;
        sim.EarlySocialHook = false; sim.Brain = _ => Decision.Idle; sim.Clock.SetSpeed(1);
        foreach(var a in sim.Agents) a.Execute(Decision.Idle);
        var view = root.AgentViews.First(v => v.Agent.Id == "bob");
        var couch = sim.Office.Objects.First(o => o.Type == "couch");
        var camera = root.CameraRig.Camera;
        var canvas = root.Hud.Canvas;
        var originalMode = canvas.renderMode; var originalCamera = canvas.worldCamera;
        float plane = canvas.planeDistance;
        var target = new RenderTexture(1280,720,24); target.Create();
        var oldTarget = camera.targetTexture;
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath,"../../VelvetProof"));
        Directory.CreateDirectory(folder);
        try
        {
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 2;
            view.Agent.Execute(Decision.GoTo(couch));
            await Task.Delay(110);
            for(int i=0;i<3;i++)
            {
                await Task.Delay(i==0 ? 120 : 230);
                root.Bubbles.Relayout(); Save(camera,target,Path.Combine(folder,"walk-"+i+".png"));
            }
            var until = DateTime.UtcNow.AddSeconds(40);
            while(view.Agent.UsingObject != couch && DateTime.UtcNow < until) await Task.Delay(30);
            if(view.Agent.UsingObject != couch) throw new Exception("Dot never reached the couch");
            await Task.Delay(350);
            Save(camera,target,Path.Combine(folder,"sit.png"));
            // A held line through the same bubble/voice path as a conversation, while seated.
            root.Bubbles.Show(view,"Yeah, no, totally. This seat has excellent timing.",15);
            view.SetSpeaking(true);
            for(int i=0;i<3;i++)
            {
                await Task.Delay(170+i*90);
                root.Bubbles.Relayout(); Save(camera,target,Path.Combine(folder,"talk-"+i+".png"));
            }
            File.WriteAllText(Path.Combine(folder,"sequence.txt"),"Real Studio simulation path to couch; Dot agent ID bob. Walk captures at nonuniform wall-clock intervals. Sit waits for UsingObject == couch. Talk uses the runtime bubble and SetSpeaking path with a held proof line. Final frame="+Time.frameCount);
            view.SetSpeaking(false);
            root.Sets.Activate("office");
            await Task.Delay(300);
            Save(camera,target,Path.Combine(folder,"office.png"));
            return folder;
        }
        finally { camera.targetTexture=oldTarget; canvas.renderMode=originalMode; canvas.worldCamera=originalCamera; canvas.planeDistance=plane; target.Release(); UnityEngine.Object.DestroyImmediate(target); }
    }
    static void Save(Camera camera,RenderTexture target,string path)
    {
        Canvas.ForceUpdateCanvases(); camera.Render();
        var previous=RenderTexture.active; RenderTexture.active=target;
        var texture=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
        try { texture.ReadPixels(new Rect(0,0,target.width,target.height),0,0); texture.Apply(); File.WriteAllBytes(path,texture.EncodeToPNG()); }
        finally { RenderTexture.active=previous; UnityEngine.Object.DestroyImmediate(texture); }
    }
}
