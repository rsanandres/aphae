using System;
using System.Collections;
using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>
    /// The objects a place has once it is built, each with a name that says
    /// where it is: "place/_agents/alice/Needs". Saving and loading go through
    /// them the same way, and that is how they find each other again.
    /// </summary>
    static class SavedParts
    {
        /// <param name="isWanted">Asked about a part that is not there but can be made. Null: none is made.</param>
        public static List<(string name, object part, SavedType type)> Of(object root, string rootName, Func<string, bool> isWanted = null)
        {
            var found = new List<(string, object, SavedType)>();
            Add(found, rootName, root, isWanted);
            return found;
        }

        static void Add(List<(string, object, SavedType)> found, string name, object part, Func<string, bool> isWanted)
        {
            var type = SaveMap.Of(part.GetType()) ?? throw new InvalidOperationException($"{part.GetType().Name} is not in the save map");
            found.Add((name, part, type));
            foreach (var field in type.Parts)
            {
                string at = name + "/" + SavedType.NameOf(field);
                object value = field.GetValue(part);
                if (value is IList list)
                {
                    var seen = new Dictionary<string, int>();
                    foreach (object item in list)
                    {
                        string key = SaveMap.Of(item.GetType()).KeyOf(item);
                        seen.TryGetValue(key, out int before);
                        seen[key] = before + 1;
                        Add(found, at + "/" + key + (before > 0 || key == "" ? "#" + before : ""), item, isWanted); // the test office has things without an id
                    }
                    continue;
                }
                if (value == null && isWanted != null && SaveMap.Of(field.FieldType)?.Make is Func<object, object> make && isWanted(at))
                    field.SetValue(part, value = make(part));
                if (value != null)
                    Add(found, at, value, isWanted);
            }
        }
    }
}
