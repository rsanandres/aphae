using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;

namespace Aphae.Core
{
    /// <summary>
    /// What a save keeps of one class or struct, field by field. Every field
    /// is named once: it is saved, or it is an object of its own that is saved
    /// in place, or it is left out for a reason. <see cref="SaveMap.Problems"/>
    /// finds one that is not named.
    /// </summary>
    sealed class SavedType
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        public readonly struct Field
        {
            /// <summary>As the save has it.</summary>
            public readonly string Name;
            public readonly FieldInfo Info;
            public readonly bool MayBeNull;

            public Field(string name, FieldInfo info, bool mayBeNull)
            {
                Name = name;
                Info = info;
                MayBeNull = mayBeNull;
            }
        }

        public readonly Type Type;
        /// <summary>As the save has it. Never changed, also when the class gets another name.</summary>
        public readonly string Name;
        /// <summary>Loading makes it. Otherwise the place has it already once it is built, and loading fills it in.</summary>
        public readonly bool IsMade;
        public readonly List<Field> Saved = new List<Field>();
        public readonly List<FieldInfo> Parts = new List<FieldInfo>();
        /// <summary>Every field of the class that has been named, whatever becomes of it.</summary>
        public readonly HashSet<string> Named = new HashSet<string>();
        /// <summary>The fields that are not the same after a load, and need not be.</summary>
        public readonly HashSet<string> Scratch = new HashSet<string>();
        /// <summary>Saved fields that an older save may not have.</summary>
        public readonly HashSet<string> Newer = new HashSet<string>();
        /// <summary>Names an older save may have that mean nothing any more.</summary>
        public readonly HashSet<string> Gone = new HashSet<string>();
        /// <summary>For one of several in a list: what it is called there.</summary>
        public Func<object, string> KeyOf;
        /// <summary>For a part that is not always there: makes one, for the object it belongs to.</summary>
        public Func<object, object> Make;
        /// <summary>A place may have one that an older save has never heard of.</summary>
        public bool MayBeNew;
        /// <summary>Whether what was read can be right at all.</summary>
        public Predicate<object> IsSound;

        readonly bool _hasConstructor;

        public SavedType(Type type, string name, bool isMade)
        {
            Type = type;
            Name = name;
            IsMade = isMade;
            _hasConstructor = !type.IsValueType && type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null) != null;
        }

        /// <summary>An empty one, for loading to fill in.</summary>
        public object New() => _hasConstructor ? Activator.CreateInstance(Type, nonPublic: true) : FormatterServices.GetUninitializedObject(Type);

        public static IEnumerable<FieldInfo> FieldsOf(Type type) => type.GetFields(Any);

        /// <summary>The name a field goes by in the map: a property's own name, not the one the compiler gives what is behind it.</summary>
        public static string NameOf(FieldInfo field) =>
            field.Name[0] == '<' && field.Name.IndexOf('>') is int end && end > 1 ? field.Name.Substring(1, end - 1) : field.Name;

        FieldInfo Find(string name)
        {
            foreach (var field in FieldsOf(Type))
                if (NameOf(field) == name)
                {
                    if (!Named.Add(name))
                        throw new InvalidOperationException($"{Type.Name}.{name} is in the save map twice");
                    return field;
                }
            throw new InvalidOperationException($"{Type.Name} has no field {name}, but the save map names it");
        }

        static string[] Split(string names) => names.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        /// <summary>Fields that are saved. A ? after the name: it may be null. name=field: the field has been renamed, and the save still has the old name.</summary>
        public SavedType Saves(string names)
        {
            foreach (string written in Split(names))
            {
                bool mayBeNull = written.EndsWith("?", StringComparison.Ordinal);
                string[] pair = written.TrimEnd('?').Split('=');
                string field = pair[pair.Length - 1];
                Saved.Add(new Field(pair.Length > 1 ? pair[0] : field.TrimStart('_'), Find(field), mayBeNull));
            }
            return this;
        }

        /// <summary>Saved fields that came after the first release. With an older save they stay as they are when the thing is new: empty, 0 or what the class starts with.</summary>
        public SavedType Added(string names)
        {
            Saves(names);
            foreach (string name in Split(names))
                Newer.Add(name.TrimEnd('?').Split('=')[0].TrimStart('_'));
            return this;
        }

        /// <summary>Fields that were saved once, by the names the save has for them. They are read past.</summary>
        public SavedType Had(string names)
        {
            foreach (string name in Split(names))
                Gone.Add(name);
            return this;
        }

        /// <summary>Objects, or lists of them, that are there once the place is built and are saved in place.</summary>
        public SavedType Has(string names)
        {
            foreach (string name in Split(names))
                Parts.Add(Find(name));
            return this;
        }

        /// <summary>The same again whenever the place is built.</summary>
        public SavedType Built(string names)
        {
            foreach (string name in Split(names))
                Find(name);
            return this;
        }

        /// <summary>Not saved, and it makes no difference, for this reason.</summary>
        public SavedType Without(string reason, string names)
        {
            if (string.IsNullOrEmpty(reason))
                throw new ArgumentException("say why", nameof(reason));
            foreach (string name in Split(names))
            {
                Find(name);
                Scratch.Add(name);
            }
            return this;
        }

        /// <summary>Events and other calls into code. Whoever listens is connected again when the place is built, and the screen before the next step.</summary>
        public SavedType Calls(string names) => Without("connected again", names);
    }
}
