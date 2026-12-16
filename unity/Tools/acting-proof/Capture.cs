using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Aphae.Core;
using Aphae.Game;
using UnityEngine;

// Editor-invoked proof only; never imported into the player.
public static class CaptureVelvet
{
    public static async Task<string> Sheets()
    {
        var root = UnityEngine.Object.FindFirstObjectByType<GameRoot>();
        var camera = new GameObject("Velvet proof camera").AddComponent<Camera>();
        camera.CopyFrom(root.CameraRig.Camera);
        camera.cullingMask = 1 << 31;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.09f,.07f,.13f);
        camera.enabled = false;
        root.Loop.StartRun();
        root.Sets.Activate("studio");
        root.ActiveSim.Brain = _ => Decision.Idle;
        root.ActiveSim.EarlySocialHook = false;
        root.ActiveSim.Clock.SetSpeed(0);
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../VelvetProof"));
        Directory.CreateDirectory(folder);
        var cameraPosition = camera.transform.position;
        var cameraRotation = camera.transform.rotation;
        float size = camera.orthographicSize;
        bool orthographic = camera.orthographic;
        camera.orthographic = true;
        bool rigEnabled = root.CameraRig.enabled;
        root.CameraRig.enabled = false;
        var views = root.AgentViews.ToArray();
        foreach (var view in views) view.enabled = false;
        try
        {
            foreach (var view in views)
            {
                var actor = (VelvetCharacter)view.Visual;
                var objects = actor.GetComponentsInChildren<Transform>();
                var layers = objects.Select(t => t.gameObject.layer).ToArray();
                foreach(var t in objects) t.gameObject.layer = 31;
                Vector2 originalPosition = view.Agent.Position;
                view.Agent.Position = root.ActiveSim.Space.ClearSpot(view.Agent, new Vector2(160,180));
                view.Snap();
                Quaternion facing = view.transform.rotation;
                view.transform.rotation = Quaternion.Euler(0,180,0);
                camera.orthographicSize = 1.05f * view.transform.lossyScale.y;
                Vector3 target = view.transform.position + Vector3.up * .57f * view.transform.lossyScale.y;
                camera.transform.rotation = Quaternion.Euler(14,0,0);
                camera.transform.position = target - camera.transform.forward * 15;
                var tiles = new RenderTexture(480 * 5, 640, 24);
                tiles.Create();
                var previous = camera.targetTexture;
                Rect rect = camera.rect;
                try
                {
                    camera.targetTexture = tiles;
                    int column = 0;
                    foreach (VelvetMood mood in Enum.GetValues(typeof(VelvetMood)))
                    {
                        actor.SetMood(mood); actor.SetPose(CharacterPose.Idle); actor.SetLocomotion(0); actor.SetSpeaking(false);
                        for (int i=0;i<60;i++) actor.Tick(0,1f/60);
                        camera.rect = new Rect(column / 5f,0,.2f,1);
                        camera.Render();
                        column++;
                    }
                    Save(tiles,Path.Combine(folder,VelvetCharacter.ModelFor(view.Agent.Id)+"-moods.png"));
                }
                finally { camera.targetTexture = previous; camera.rect = rect; tiles.Release(); UnityEngine.Object.DestroyImmediate(tiles); }
                for(int i=0;i<objects.Length;i++) objects[i].gameObject.layer = layers[i];
                view.Agent.Position = originalPosition;
                view.Snap();
                view.transform.rotation = facing;
                await Task.Yield();
            }
            return folder;
        }
        finally
        {
            foreach(var view in views) view.enabled = true;
            root.CameraRig.enabled = rigEnabled;
            camera.transform.SetPositionAndRotation(cameraPosition,cameraRotation);
            camera.orthographicSize = size;
            camera.orthographic = orthographic;
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
            root.ActiveSim.Clock.SetSpeed(1);
        }
    }
    static void Save(RenderTexture target, string path)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var texture = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
        try { texture.ReadPixels(new Rect(0,0,target.width,target.height),0,0); texture.Apply(); File.WriteAllBytes(path, texture.EncodeToPNG()); }
        finally { RenderTexture.active = previous; UnityEngine.Object.DestroyImmediate(texture); }
    }
}
