using System;
using System.IO;

namespace UnityEngine
{
    public class Object { }

    public class TextAsset : Object
    {
        public string text { get; }
        public TextAsset(string text) => this.text = text;
    }

    /// <summary>Reads the JSON files of the project's Resources folder, copied beside the tests.</summary>
    public static class Resources
    {
        public static T Load<T>(string path) where T : Object
        {
            if (typeof(T) != typeof(TextAsset))
                throw new NotSupportedException($"the stand-in only loads TextAsset, not {typeof(T).Name}");
            string file = Path.Combine(AppContext.BaseDirectory, "Resources", path + ".json");
            return File.Exists(file) ? (T)(Object)new TextAsset(File.ReadAllText(file)) : null;
        }
    }
}
