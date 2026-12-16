using System.Linq;
using Aphae.Game;
using UnityEngine;
using UnityEditor;
public static class ConfigureVelvet
{
    public static string Run()
    {
        var library = AssetDatabase.LoadAssetAtPath<VisualLibrary>("Assets/Settings/VisualLibrary.asset");
        library.entries = Aphae.Core.PersonalityProfile.CastIds.Select(id => new VisualLibrary.Entry {
            key = "agent/" + id,
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Characters/" + VelvetCharacter.ModelFor(id) + ".glb")
        }).ToArray();
        if (library.entries.Any(e => e.prefab == null)) throw new System.Exception("Missing actor import");
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        return string.Join(", ", library.entries.Select(e => e.key + "=" + e.prefab.name));
    }
}
