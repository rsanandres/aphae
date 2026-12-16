using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Aphae.Core
{
    /// <summary>How one value is written: a byte that says what it is, and then it.</summary>
    enum SaveTag : byte { Null, False, True, Int, Float, Double, Text, Enum, Link, List, Table, Struct }

    /// <summary>
    /// Writes a place, and the episode in it, as the map says. It only reads
    /// what it writes: no random numbers, and nothing is changed. What points
    /// at the same object still does after a load, because everything that is
    /// an object is written once and has a number.
    /// </summary>
    sealed class SaveWriter
    {
        readonly MemoryStream _stream = new MemoryStream();
        readonly BinaryWriter _out;
        readonly Dictionary<string, int> _texts = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly List<string> _textList = new List<string>();
        readonly Dictionary<SavedType, int> _types = new Dictionary<SavedType, int>();
        readonly List<SavedType> _typeList = new List<SavedType>();
        // Nothing in Core says two objects are equal when they are not the same one, so a plain dictionary will do.
        readonly Dictionary<object, int> _numbers = new Dictionary<object, int>();
        readonly List<(object value, SavedType type)> _made = new List<(object, SavedType)>();

        SaveWriter() => _out = new BinaryWriter(_stream);

        public static byte[] Write(Simulation sim, Episode episode)
        {
            var parts = SavedParts.Of(sim, "place");
            if (episode != null)
                parts.AddRange(SavedParts.Of(episode, "episode"));

            var body = new SaveWriter();
            for (int i = 0; i < parts.Count; i++)
                body._numbers.Add(parts[i].part, i);
            foreach (var (_, part, type) in parts)
                body.Fields(part, type);
            for (int i = 0; i < body._made.Count; i++) // grows while it goes
                body.Fields(body._made[i].value, body._made[i].type);

            // What the body uses goes in front of it.
            var front = new SaveWriter();
            foreach (var (name, _, type) in parts)
            {
                body.Number(body._texts, body._textList, name);
                body.Number(body._types, body._typeList, type);
            }
            foreach (var type in body._typeList)
            {
                body.Number(body._texts, body._textList, type.Name);
                foreach (var field in type.Saved)
                    body.Number(body._texts, body._textList, field.Name);
            }
            front.Count(body._textList.Count);
            foreach (string text in body._textList)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                front.Count(bytes.Length);
                front._out.Write(bytes);
            }
            front.Count(body._typeList.Count);
            foreach (var type in body._typeList)
            {
                front.Count(body._texts[type.Name]);
                front.Count(type.Saved.Count);
                foreach (var field in type.Saved)
                    front.Count(body._texts[field.Name]);
            }
            front.Count(parts.Count);
            foreach (var (name, _, type) in parts)
            {
                front.Count(body._texts[name]);
                front.Count(body._types[type]);
            }
            front.Count(body._made.Count);
            foreach (var (_, type) in body._made)
                front.Count(body._types[type]);
            front._out.Write(body._stream.ToArray());
            return front._stream.ToArray();
        }

        int Number<T>(Dictionary<T, int> numbers, List<T> list, T item)
        {
            if (!numbers.TryGetValue(item, out int number))
            {
                numbers[item] = number = list.Count;
                list.Add(item);
            }
            return number;
        }

        void Fields(object value, SavedType type)
        {
            foreach (var field in type.Saved)
                Value(field.Info.GetValue(value), type, field.Name);
        }

        void Count(int count) => SaveInput.WriteCount(_out, (uint)count);
        void Tag(SaveTag tag) => _out.Write((byte)tag);

        void Text(string text) => Count(Number(_texts, _textList, text));

        void Value(object value, SavedType owner, string field)
        {
            switch (value)
            {
                case null:
                    Tag(SaveTag.Null);
                    return;
                case bool yes:
                    Tag(yes ? SaveTag.True : SaveTag.False);
                    return;
                case int number:
                    Tag(SaveTag.Int);
                    SaveInput.WriteCount(_out, (uint)((number << 1) ^ (number >> 31))); // small ones are short, below zero as well
                    return;
                case float number:
                    Tag(SaveTag.Float);
                    _out.Write(number);
                    return;
                case double number:
                    Tag(SaveTag.Double);
                    _out.Write(number);
                    return;
                case string text:
                    Tag(SaveTag.Text);
                    Text(text);
                    return;
            }
            var type = value.GetType();
            if (type.IsEnum)
            {
                Tag(SaveTag.Enum);
                Text(value.ToString()); // by name: the numbers behind them move when one is added
                return;
            }
            if (type.IsValueType)
            {
                var fields = SaveInput.FieldsOfStruct(type) ?? throw new InvalidOperationException($"cannot save a {type.Name}, in {owner.Name}.{field}");
                Tag(SaveTag.Struct);
                Count(fields.Length);
                foreach (var inner in fields)
                    Value(inner.GetValue(value), owner, field);
                return;
            }
            if (value is IDictionary table)
            {
                Tag(SaveTag.Table);
                Count(table.Count);
                foreach (DictionaryEntry entry in table)
                {
                    Value(entry.Key, owner, field);
                    Value(entry.Value, owner, field);
                }
                return;
            }
            if (value is IEnumerable list)
            {
                int count = 0;
                foreach (object _ in list)
                    count++;
                Tag(SaveTag.List);
                Count(count);
                foreach (object item in list)
                    Value(item, owner, field);
                return;
            }
            Tag(SaveTag.Link);
            if (!_numbers.TryGetValue(value, out int link))
            {
                var made = SaveMap.Of(type);
                if (made == null || !made.IsMade)
                    throw new InvalidOperationException($"{owner.Name}.{field} has a {type.Name} that is not part of the place");
                _numbers[value] = link = _numbers.Count;
                _made.Add((value, made));
                Number(_types, _typeList, made);
            }
            Count(link);
        }
    }
}
