using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>
    /// Everything in a running simulation or episode, put into words: every
    /// field of every object that can be reached, floats to the last bit, and
    /// which of them are the same object. It does not use the save code, so it
    /// also sees what that forgets. Fields the save map leaves out with a
    /// reason are the only ones it skips. The order of a dictionary or a set
    /// does not count: the sim only ever looks things up in them.
    /// </summary>
    static class StateOf
    {
        static readonly Assembly Core = typeof(Simulation).Assembly;
        static readonly Dictionary<Type, (FieldInfo info, string name)[]> Fields = new Dictionary<Type, (FieldInfo, string)[]>();

        public static void AreSame(object expected, object actual, string where)
        {
            List<string> a = Lines(expected), b = Lines(actual);
            for (int i = 0; i < Math.Min(a.Count, b.Count); i++)
                if (a[i] != b[i])
                    Assert.Fail($"{where}\nnever saved: {Short(a[i])}\nloaded:      {Short(b[i])}");
            Assert.AreEqual(a.Count, b.Count, where);
        }

        static string Short(string line) => line.Length > 500 ? line.Substring(0, 500) + "..." : line;

        public static List<string> Lines(object root)
        {
            var walk = new Walk();
            walk.Number(root);
            for (int i = 0; i < walk.Found.Count || walk.NextTable(); i++)
                if (i < walk.Found.Count)
                    walk.Describe(walk.Found[i]);
            return walk.Lines;
        }

        sealed class SameObject : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
            int IEqualityComparer<object>.GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }

        static (FieldInfo, string)[] FieldsOf(Type type)
        {
            if (!Fields.TryGetValue(type, out var fields))
                Fields[type] = fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Select(f => (f, f.Name[0] == '<' && f.Name.IndexOf('>') > 1 ? f.Name.Substring(1, f.Name.IndexOf('>') - 1) : f.Name)).ToArray();
            return fields;
        }

        static bool IsClosure(Type type) => type.IsDefined(typeof(CompilerGeneratedAttribute), false);

        sealed class Walk
        {
            public readonly List<string> Lines = new List<string>();
            public readonly List<object> Found = new List<object>();
            readonly Dictionary<object, int> _numbers = new Dictionary<object, int>(new SameObject());
            readonly Queue<(string name, IEnumerable table)> _tables = new Queue<(string, IEnumerable)>();

            public string Number(object o)
            {
                if (!_numbers.TryGetValue(o, out int number))
                {
                    _numbers[o] = number = Found.Count;
                    Found.Add(o);
                }
                return "@" + number;
            }

            public void Describe(object o)
            {
                var type = o.GetType();
                foreach (var (info, name) in FieldsOf(type))
                {
                    if (!IsClosure(type) && !typeof(Delegate).IsAssignableFrom(info.FieldType) && SaveMap.MayDiffer(type, name))
                        continue;
                    object value = info.GetValue(o);
                    string at = type.Name + "." + name;
                    if (typeof(Delegate).IsAssignableFrom(info.FieldType))
                    {
                        if (value != null)
                            Calls(at, (Delegate)value);
                    }
                    else if (IsClosure(type) && !IsHarmless(value))
                        Assert.Fail($"{type.FullName}.{name}: a function keeps a {value.GetType().Name} to itself, where no save can reach it");
                    else if (value is IEnumerable table && IsTable(value.GetType()))
                        _tables.Enqueue((at, table));
                    else
                        Lines.Add(at + " = " + Say(value));
                }
            }

            // What a function took along when it was made is state like any other, if it can change.
            static bool IsHarmless(object value) => value == null || value is Delegate || value is string || value.GetType().IsPrimitive ||
                (value.GetType().Assembly == Core && !value.GetType().IsValueType);

            // Only code of the game: who listens from outside is none of the sim's business.
            void Calls(string at, Delegate calls)
            {
                foreach (var call in calls.GetInvocationList())
                    if (call.Method.DeclaringType.Assembly == Core)
                        Lines.Add($"{at} calls {call.Method.DeclaringType.Name}.{call.Method.Name}" + (call.Target != null ? " of " + Number(call.Target) : ""));
            }

            static bool IsTable(Type type) => type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(Dictionary<,>) || type.GetGenericTypeDefinition() == typeof(HashSet<>));

            // Left until everything else has a number, so that a key that is an object can be told by it.
            public bool NextTable()
            {
                if (_tables.Count == 0)
                    return false;
                var (name, table) = _tables.Dequeue();
                var entries = new List<(string key, object value)>();
                if (table is IDictionary dictionary)
                    foreach (DictionaryEntry entry in dictionary)
                        entries.Add((Say(entry.Key), entry.Value));
                else
                    foreach (object item in table)
                        entries.Add((Say(item), null));
                foreach (var (key, value) in entries.OrderBy(entry => entry.key, StringComparer.Ordinal))
                    Lines.Add($"{name}[{key}] = {Say(value)}");
                Lines.Add($"{name} has {entries.Count}");
                return true;
            }

            string Say(object value)
            {
                switch (value)
                {
                    case null: return "nothing";
                    case string text: return "\"" + text + "\"";
                    case float number: return BitConverter.SingleToInt32Bits(number).ToString("x8") + " " + number.ToString("R", CultureInfo.InvariantCulture);
                    case double number: return BitConverter.DoubleToInt64Bits(number).ToString("x16");
                }
                var type = value.GetType();
                if (type.IsPrimitive || type.IsEnum)
                    return Convert.ToString(value, CultureInfo.InvariantCulture);
                if (value is IEnumerable list) // in a list, or a table in a table: those hold names and people, which sort by themselves
                {
                    var items = new List<string>();
                    foreach (object item in list)
                        items.Add(Say(item));
                    if (IsTable(type))
                        items.Sort(StringComparer.Ordinal);
                    return new StringBuilder("[").Append(string.Join(", ", items)).Append("]").ToString();
                }
                if (type.IsValueType)
                    return "{" + string.Join(", ", FieldsOf(type).Select(f => Say(f.Item1.GetValue(value)))) + "}";
                if (type.Assembly != Core || SaveMap.MayDiffer(type, "")) // the game's data
                    return "a " + type.Name;
                return Number(value);
            }
        }
    }
}
