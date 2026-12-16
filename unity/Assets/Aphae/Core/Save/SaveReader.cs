using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Fills in a place that has just been built, and the episode in it, from
    /// what <see cref="SaveWriter"/> wrote. It makes nothing but the classes
    /// the map says may be made, and puts nothing in a field that does not
    /// belong there. If it throws, the place it was filling in is of no use.
    /// </summary>
    sealed class SaveReader
    {
        sealed class Layout
        {
            public SavedType Type;
            /// <summary>In the order of the save. One without a field behind it is gone, and is read past.</summary>
            public SavedType.Field[] Fields;
        }

        readonly SaveInput _in;
        string[] _texts;
        object[] _objects;

        SaveReader(SaveInput input) => _in = input;

        /// <summary>Fill them in. The episode may be null.</summary>
        public static void Read(SaveInput input, Simulation sim, Episode episode, bool sameLayout)
        {
            // Where the set has put something is the set's to say, and may have changed.
            var fixedAt = new List<(OfficeObject, Vector2)>();
            foreach (var obj in sim.Office.Objects)
                if (!obj.IsMovable)
                    fixedAt.Add((obj, obj.Position));

            new SaveReader(input).Fill(sim, episode);

            foreach (var (obj, position) in fixedAt)
                obj.Position = position;
            sim.Loaded(sameLayout);
            episode?.Loaded();
        }

        static SaveException Damaged(string what) => SaveInput.Damaged(what);
        static SaveException Older(string what) => new SaveException(SaveProblem.Older, what);

        void Fill(Simulation sim, Episode episode)
        {
            _texts = new string[_in.Count()];
            for (int i = 0; i < _texts.Length; i++)
                _texts[i] = _in.Text();

            var layouts = new Layout[_in.Count()];
            for (int i = 0; i < layouts.Length; i++)
                layouts[i] = ReadLayout();

            // The parts: each one in the save has to be here, and the other way round.
            int count = _in.Count();
            var saved = new List<(string name, Layout layout)>(count);
            var names = new HashSet<string>();
            for (int i = 0; i < count; i++)
            {
                string name = _texts[_in.Index(_texts.Length)];
                if (!names.Add(name))
                    throw Damaged($"{name} is in it twice");
                saved.Add((name, layouts[_in.Index(layouts.Length)]));
            }
            var parts = new Dictionary<string, (object part, SavedType type)>();
            foreach (var (name, part, type) in SavedParts.Of(sim, "place", names.Contains))
                parts.Add(name, (part, type));
            if (episode != null)
                foreach (var (name, part, type) in SavedParts.Of(episode, "episode", names.Contains))
                    parts.Add(name, (part, type));
            foreach (var part in parts)
                if (!names.Contains(part.Key) && !part.Value.type.MayBeNew && !IsInsideSomethingNew(part.Key, parts, names))
                    throw Older($"it has no {part.Key}");

            int made = _in.Count();
            _objects = new object[count + made];
            var types = new Layout[_objects.Length];
            for (int i = 0; i < count; i++)
            {
                if (!parts.TryGetValue(saved[i].name, out var here))
                    throw Older($"{saved[i].name} is gone");
                if (here.type != saved[i].layout.Type)
                    throw Damaged($"{saved[i].name} is something else");
                _objects[i] = here.part;
                types[i] = saved[i].layout;
            }
            for (int i = count; i < _objects.Length; i++)
            {
                types[i] = layouts[_in.Index(layouts.Length)];
                if (!types[i].Type.IsMade || types[i].Type.Type.IsValueType)
                    throw Damaged($"a {types[i].Type.Name} cannot be made");
                _objects[i] = types[i].Type.New();
            }

            for (int i = 0; i < _objects.Length; i++)
                foreach (var field in types[i].Fields)
                    if (field.Info == null)
                        ReadPast(0);
                    else
                        ReadField(_objects[i], types[i].Type, field);
            if (_in.Left > 0)
                throw Damaged("there is more than there should be");
            for (int i = 0; i < _objects.Length; i++)
                if (types[i].Type.IsSound != null && !types[i].Type.IsSound(_objects[i]))
                    throw Damaged($"a {types[i].Type.Name} cannot be right");
        }

        static bool IsInsideSomethingNew(string name, Dictionary<string, (object, SavedType type)> parts, HashSet<string> names)
        {
            for (int at = name.LastIndexOf('/'); at > 0; at = name.LastIndexOf('/', at - 1))
            {
                string outer = name.Substring(0, at);
                if (parts.TryGetValue(outer, out var part) && part.type.MayBeNew && !names.Contains(outer))
                    return true;
            }
            return false;
        }

        // A save says which fields it has, so that it can be told from the fields there are now.
        Layout ReadLayout()
        {
            string name = _texts[_in.Index(_texts.Length)];
            var type = SaveMap.Of(name) ?? throw Older($"there is no {name} any more");
            var fields = new SavedType.Field[_in.Count()];
            var seen = new HashSet<string>();
            for (int i = 0; i < fields.Length; i++)
            {
                string field = _texts[_in.Index(_texts.Length)];
                int at = type.Saved.FindIndex(f => f.Name == field);
                if (at < 0 && !type.Gone.Contains(field))
                    throw Older($"{name} has no {field} any more");
                if (!seen.Add(field))
                    throw Damaged($"{name}.{field} is in it twice");
                fields[i] = at < 0 ? default : type.Saved[at];
            }
            foreach (var field in type.Saved)
                if (!seen.Contains(field.Name) && !type.Newer.Contains(field.Name))
                    throw Older($"{name} has a {field.Name} now");
            return new Layout { Type = type, Fields = fields };
        }

        void ReadField(object owner, SavedType type, SavedType.Field field)
        {
            object now = field.Info.GetValue(owner);
            object value = Read(field.Info.FieldType, now is IEnumerable && !(now is string) ? now : null);
            if (value == null && !field.MayBeNull)
                throw Damaged($"{type.Name}.{field.Name} is missing");
            if (!ReferenceEquals(value, now))
                field.Info.SetValue(owner, value);
        }

        /// <param name="into">A list that is there already and is filled in, or null.</param>
        object Read(Type type, object into = null)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            var tag = (SaveTag)_in.Byte();
            switch (tag)
            {
                case SaveTag.Null: return null;
                case SaveTag.False: return Fits(type, false);
                case SaveTag.True: return Fits(type, true);
                case SaveTag.Int: return Fits(type, _in.Signed());
                case SaveTag.Float: return Fits(type, Number(BitConverter.Int32BitsToSingle(_in.Int())));
                case SaveTag.Double: return Fits(type, Number(BitConverter.Int64BitsToDouble(_in.Long())));
                case SaveTag.Text: return Fits(type, _texts[_in.Index(_texts.Length)]);
                case SaveTag.Link: return Fits(type, _objects[_in.Index(_objects.Length)]);
                case SaveTag.Enum: return ReadEnum(type);
                case SaveTag.Struct: return ReadStruct(type);
                case SaveTag.List: return ReadList(type, into);
                case SaveTag.Table: return ReadTable(type, into);
                default: throw Damaged("it has a value of no known kind");
            }
        }

        void ReadPast(int depth)
        {
            if (depth > 8)
                throw Damaged("lists in lists without end");
            var tag = (SaveTag)_in.Byte();
            switch (tag)
            {
                case SaveTag.Null: case SaveTag.False: case SaveTag.True: return;
                case SaveTag.Int: _in.Signed(); return;
                case SaveTag.Float: _in.Int(); return;
                case SaveTag.Double: _in.Long(); return;
                case SaveTag.Text: case SaveTag.Enum: _in.Index(_texts.Length); return;
                case SaveTag.Link: _in.Index(_objects.Length); return;
                case SaveTag.Struct: case SaveTag.List: case SaveTag.Table:
                    for (int left = _in.Count() * (tag == SaveTag.Table ? 2 : 1); left > 0; left--)
                        ReadPast(depth + 1);
                    return;
                default: throw Damaged("it has a value of no known kind");
            }
        }

        static object Fits(Type type, object value) => type.IsInstanceOfType(value) ? value : throw Damaged($"a {value.GetType().Name} where there should be a {type.Name}");
        static float Number(float value) => float.IsNaN(value) ? throw Damaged("a number is not one") : value;
        static double Number(double value) => double.IsNaN(value) ? throw Damaged("a number is not one") : value;

        object ReadEnum(Type type)
        {
            string name = _texts[_in.Index(_texts.Length)];
            if (!type.IsEnum)
                throw Damaged($"{name} where there should be a {type.Name}");
            if (Array.IndexOf(Enum.GetNames(type), name) < 0)
                throw Older($"{type.Name} has no {name} any more");
            return Enum.Parse(type, name);
        }

        object ReadStruct(Type type)
        {
            var fields = type.IsValueType && !type.IsPrimitive && !type.IsEnum ? SaveInput.FieldsOfStruct(type) : null;
            if (fields == null)
                throw Damaged($"several values where there should be a {type.Name}");
            if (_in.Count() != fields.Length)
                throw Older($"a {type.Name} has other values now");
            object made = Activator.CreateInstance(type);
            var mapped = SaveMap.Of(type);
            for (int i = 0; i < fields.Length; i++)
            {
                object value = Read(fields[i].FieldType);
                if (value == null && (mapped != null || fields[i].FieldType.IsValueType))
                    throw Damaged($"a {type.Name} is not complete");
                fields[i].SetValue(made, value);
            }
            return made;
        }

        // Every item is wanted: no list in the sim has gaps.
        object ReadItem(Type type) => Read(type) ?? throw Damaged("a list has a gap");

        object ReadList(Type type, object into)
        {
            int count = _in.Count();
            if (type.IsArray || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)))
            {
                var item = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
                if (type.IsArray && into is Array there && there.Length != count)
                    throw Damaged("a list that always has as many has not");
                var array = Array.CreateInstance(item, count);
                for (int i = 0; i < count; i++)
                    array.SetValue(ReadItem(item), i);
                return array;
            }
            var kind = type.IsGenericType ? type.GetGenericTypeDefinition() : null;
            if (kind != typeof(List<>) && kind != typeof(HashSet<>) && kind != typeof(Queue<>))
                throw Damaged($"a list where there should be a {type.Name}");
            var inner = type.GetGenericArguments()[0];
            object list = into ?? Activator.CreateInstance(type);
            type.GetMethod("Clear").Invoke(list, null);
            var add = type.GetMethod(kind == typeof(Queue<>) ? "Enqueue" : "Add");
            var argument = new object[1];
            for (int i = 0; i < count; i++)
            {
                argument[0] = ReadItem(inner);
                add.Invoke(list, argument);
            }
            return list;
        }

        object ReadTable(Type type, object into)
        {
            int count = _in.Count();
            if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(Dictionary<,>))
                throw Damaged($"a table where there should be a {type.Name}");
            var table = (IDictionary)(into ?? Activator.CreateInstance(type));
            table.Clear();
            var types = type.GetGenericArguments();
            for (int i = 0; i < count; i++)
            {
                object key = ReadItem(types[0]);
                if (table.Contains(key))
                    throw Damaged("a table has something twice");
                object value = Read(types[1]);
                if (value == null && types[1] != typeof(object)) // a name that is nobody's, in the words of an episode
                    throw Damaged("a table has a gap");
                table.Add(key, value);
            }
            return table;
        }
    }
}
