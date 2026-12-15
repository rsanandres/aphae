using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// The words for secrets, from Resources/Data/secrets.json: what each
    /// character may be hiding, how a memory turns into a secret, and the
    /// lines around them that give nothing away.
    /// </summary>
    public sealed class SecretPool
    {
#pragma warning disable 0649
        [Serializable]
        public sealed class Entry
        {
            public string id;
            public string text;
        }

        [Serializable]
        public sealed class Character
        {
            public string id;
            public Entry[] secrets;
        }

        [Serializable]
        public sealed class FromMemory
        {
            /// <summary>The name of a <see cref="MemoryKind"/>.</summary>
            public string memory;
            /// <summary>Whether the person it is about would be glad to hear it.</summary>
            public bool warm;
            public string text;
        }

        [Serializable]
        sealed class Data
        {
            public float telling_rate = 1f;
            public Character[] characters;
            public FromMemory[] from_memories;
            public string[] whisper_own, whisper_other, booth_openers;
        }
#pragma warning restore 0649

        readonly Data _data;

        SecretPool(Data data) => _data = data;

        /// <summary>
        /// How readily secrets are told: scales the chance of confiding and
        /// of passing on after each talk. 1 is as measured, less means fewer
        /// secrets get out, 0 means none do. Who may be told, and how many
        /// it takes to expose one, stay the same.
        /// </summary>
        public float TellingRate => Mathf.Max(0f, _data.telling_rate);

        public IReadOnlyList<Character> Characters => _data.characters;
        public IReadOnlyList<FromMemory> FromMemories => _data.from_memories;
        /// <summary>Said aloud when telling a secret of one's own. The secret itself is whispered.</summary>
        public IReadOnlyList<string> WhisperOwn => _data.whisper_own;
        /// <summary>Said aloud when passing on somebody else's.</summary>
        public IReadOnlyList<string> WhisperOther => _data.whisper_other;
        /// <summary>The first words in the booth.</summary>
        public IReadOnlyList<string> BoothOpeners => _data.booth_openers;

        public static SecretPool Load()
        {
            var asset = Resources.Load<TextAsset>("Data/secrets");
            return FromJson(asset != null ? asset.text : "{}");
        }

        public static SecretPool FromJson(string json)
        {
            var data = JsonUtility.FromJson<Data>(json) ?? new Data();
            // Whatever the file leaves out just means nobody has that to say.
            data.characters ??= new Character[0];
            data.from_memories ??= new FromMemory[0];
            data.whisper_own ??= new string[0];
            data.whisper_other ??= new string[0];
            data.booth_openers ??= new string[0];
            return new SecretPool(data);
        }

        /// <summary>The same pool with the secrets that fit a place. A null place changes nothing.</summary>
        public SecretPool At(PlaceLines place)
        {
            if (place == null)
                return this;
            return new SecretPool(new Data
            {
                telling_rate = _data.telling_rate,
                characters = Array.ConvertAll(_data.characters, c => new Character { id = c.id, secrets = place.FitSecrets(c.id, c.secrets) }),
                from_memories = _data.from_memories,
                whisper_own = _data.whisper_own,
                whisper_other = _data.whisper_other,
                booth_openers = _data.booth_openers,
            });
        }

        /// <summary>What a character may arrive with; empty for one the file does not know.</summary>
        public IReadOnlyList<Entry> For(string id) => Array.Find(_data.characters, c => c.id == id)?.secrets ?? new Entry[0];

        /// <summary>How a memory of this kind is admitted, or null if it never is.</summary>
        public FromMemory For(MemoryKind kind) => Array.Find(_data.from_memories, m => m.memory == kind.ToString());
    }
}
