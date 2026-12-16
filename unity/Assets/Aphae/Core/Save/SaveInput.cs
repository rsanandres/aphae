using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Bytes that may be wrong. Every count is held against what is left
    /// before anything is made from it, so a damaged one never asks for more
    /// memory than the file could fill.
    /// </summary>
    sealed class SaveInput
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);

        readonly byte[] _bytes;
        readonly int _end;
        int _at;

        public SaveInput(byte[] bytes, int from, int count)
        {
            _bytes = bytes;
            _at = from;
            _end = from + count;
        }

        public int At => _at;
        public int Left => _end - _at;

        public static SaveException Damaged(string what) => new SaveException(SaveProblem.Damaged, what);

        void Need(int count)
        {
            if (count < 0 || count > Left)
                throw Damaged("it ends too soon");
        }

        public byte Byte()
        {
            Need(1);
            return _bytes[_at++];
        }

        public byte[] Bytes(int count)
        {
            Need(count);
            var bytes = new byte[count];
            Array.Copy(_bytes, _at, bytes, 0, count);
            _at += count;
            return bytes;
        }

        public int Int()
        {
            Need(4);
            int value = BitConverter.ToInt32(_bytes, _at);
            _at += 4;
            return value;
        }

        public long Long()
        {
            Need(8);
            long value = BitConverter.ToInt64(_bytes, _at);
            _at += 8;
            return value;
        }

        uint Packed()
        {
            uint value = 0;
            for (int shift = 0; ; shift += 7)
            {
                byte next = Byte();
                if (shift == 28 && next > 15)
                    throw Damaged("a number is too big");
                value |= (uint)(next & 127) << shift;
                if (next < 128)
                    return value;
            }
        }

        public int Signed()
        {
            uint value = Packed();
            return (int)(value >> 1) ^ -(int)(value & 1);
        }

        /// <summary>How many of something follow. Each takes at least a byte, so there cannot be more than there are bytes left.</summary>
        public int Count()
        {
            uint count = Packed();
            if (count > Left)
                throw Damaged("it says there is more than there is");
            return (int)count;
        }

        /// <summary>One of so many.</summary>
        public int Index(int count)
        {
            uint index = Packed();
            if (index >= count)
                throw Damaged("it points at something that is not there");
            return (int)index;
        }

        public string Text()
        {
            int count = Count();
            string text = Utf8.GetString(_bytes, _at, count);
            _at += count;
            return text;
        }

        public static void WriteCount(BinaryWriter to, uint count)
        {
            for (; count >= 128; count >>= 7)
                to.Write((byte)(count | 128));
            to.Write((byte)count);
        }

        public static void WriteText(BinaryWriter to, string text)
        {
            byte[] bytes = Utf8.GetBytes(text);
            WriteCount(to, (uint)bytes.Length);
            to.Write(bytes);
        }

        // --- Structs ---

        static readonly Dictionary<Type, FieldInfo[]> Structs = new Dictionary<Type, FieldInfo[]>();

        /// <summary>What a struct is made of, or null for one a save does not know: the map's own, a point, and a few values in brackets.</summary>
        public static FieldInfo[] FieldsOfStruct(Type type)
        {
            if (Structs.TryGetValue(type, out var known))
                return known;
            var mapped = SaveMap.Of(type);
            if (mapped != null)
                known = mapped.Saved.ConvertAll(field => field.Info).ToArray();
            else if (type == typeof(Vector2))
                known = new[] { type.GetField("x"), type.GetField("y") };
            else if (type.IsGenericType && type.FullName.StartsWith("System.ValueTuple`", StringComparison.Ordinal))
            {
                known = new FieldInfo[type.GetGenericArguments().Length];
                for (int i = 0; i < known.Length; i++)
                    known[i] = type.GetField("Item" + (i + 1));
            }
            return Structs[type] = known;
        }
    }
}
