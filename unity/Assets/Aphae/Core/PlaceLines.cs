using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// What is said in one kind of place, from Resources/Data/places.json.
    /// The file marks the lines and secrets that only make sense in an
    /// office, and gives each place lines and secrets of its own. A set
    /// names its place in its data; a set that names none says everything.
    /// </summary>
    public sealed class PlaceLines
    {
#pragma warning disable 0649
        [Serializable]
        sealed class File
        {
            public string[] office_only, office_only_secrets;
            public Place[] places;
        }

        [Serializable]
        sealed class Place
        {
            public string id;
            /// <summary>Shared lines nobody says here, besides those that stay in the office.</summary>
            public string[] left_out;
            /// <summary>People come here to work, so their reasons may say so.</summary>
            public bool work;
            /// <summary>Lines that stay in the office everywhere else, and fit here too.</summary>
            public string[] office_too;
            /// <summary>More lines for the shared pools, by pool name as in dialogue.json.</summary>
            public DialogueLines.Data lines;
            public Character[] characters;
        }

        [Serializable]
        sealed class ActivityData
        {
            public string[] watch;
            public string[] airHockeyWin;
            public string[] airHockeyLossSore;
            public string[] airHockeyLossFriend;
            public string[] airHockeyNoShow;
            public string[] dance;
            public string[] swim;
            public string[] dip;
            public string[] table;
            public string[] chat;
            public string[] splash;
            public string[] splashedFriend;
            public string[] splashedRival;
            public string[] stayOut;
            public string[] pitch, build, shootDown, react, pitchNoShow;
            public string[] pin, moveCard, putBack, stare, cardMovedFriend, cardMovedRival;
            public string[] wrote, stuck;

            public string[] For(string key)
            {
                switch (key)
                {
                    case "watch": return watch;
                    case "airHockeyWin": return airHockeyWin;
                    case "airHockeyLossSore": return airHockeyLossSore;
                    case "airHockeyLossFriend": return airHockeyLossFriend;
                    case "airHockeyNoShow": return airHockeyNoShow;
                    case "dance": return dance;
                    case "swim": return swim;
                    case "dip": return dip;
                    case "table": return table;
                    case "chat": return chat;
                    case "splash": return splash;
                    case "splashedFriend": return splashedFriend;
                    case "splashedRival": return splashedRival;
                    case "stayOut": return stayOut;
                    case "pitch": return pitch;
                    case "build": return build;
                    case "shootDown": return shootDown;
                    case "react": return react;
                    case "pitchNoShow": return pitchNoShow;
                    case "pin": return pin;
                    case "moveCard": return moveCard;
                    case "putBack": return putBack;
                    case "stare": return stare;
                    case "cardMovedFriend": return cardMovedFriend;
                    case "cardMovedRival": return cardMovedRival;
                    case "wrote": return wrote;
                    case "stuck": return stuck;
                    default: return null;
                }
            }
        }

        [Serializable]
        sealed class Character
        {
            public string id;
            public string[] lines;
            public SecretPool.Entry[] secrets;
            /// <summary>What they say to the producer here, in place of the shared answer.</summary>
            public ProducerData.Voice producer;
            /// <summary>Short activity remarks for this place (watching cabinets, matches, dancing, the pool, the round table and the card wall).</summary>
            public ActivityData activities;
        }
#pragma warning restore 0649

        static readonly string[] None = new string[0];

        readonly File _file;
        readonly Place _place;

        PlaceLines(File file, Place place)
        {
            _file = file;
            _place = place;
        }

        internal DialogueLines.Data Pools => _place.lines;
        /// <summary>Lines that stay in the office.</summary>
        public IReadOnlyList<string> OfficeOnly => _file.office_only;
        /// <summary>Shared lines this place alone leaves out.</summary>
        public IReadOnlyList<string> LeftOut => _place.left_out;
        /// <summary>Lines that stay in the office everywhere else, and are said here too.</summary>
        public IReadOnlyList<string> OfficeToo => _place.office_too;
        /// <summary>Whether people come here to work. If not, no reason they give mentions it.</summary>
        public bool IsForWork => _place.work;
        /// <summary>Secrets that stay in the office, by id.</summary>
        public IReadOnlyList<string> OfficeOnlySecrets => _file.office_only_secrets;

        /// <summary>The lines for a place, or null when the set names none or the file does not know it.</summary>
        public static PlaceLines Load(string id)
        {
            var asset = string.IsNullOrEmpty(id) ? null : Resources.Load<TextAsset>("Data/places");
            return asset != null ? FromJson(asset.text, id) : null;
        }

        public static PlaceLines FromJson(string json, string id)
        {
            var file = JsonUtility.FromJson<File>(json);
            var place = file?.places != null ? Array.Find(file.places, p => p.id == id) : null;
            if (place == null)
                return null;
            file.office_only ??= None;
            file.office_only_secrets ??= None;
            place.left_out ??= None;
            place.office_too ??= None;
            place.lines ??= new DialogueLines.Data();
            place.characters ??= new Character[0];
            return new PlaceLines(file, place);
        }

        /// <summary>A pool without its office lines, and with the ones this place adds.</summary>
        internal string[] Fit(string[] pool, string[] own)
        {
            var fits = new List<string>(Array.FindAll(pool ?? None, line => (Array.IndexOf(_file.office_only, line) < 0 || Array.IndexOf(_place.office_too, line) >= 0) && Array.IndexOf(_place.left_out, line) < 0));
            fits.AddRange(own ?? None);
            return fits.ToArray();
        }

        /// <summary>What one person alone says here. Empty for someone the file does not know.</summary>
        public IReadOnlyList<string> Own(string characterId) => Find(characterId)?.lines ?? None;

        /// <summary>Short activity remarks for one person and activity key, or empty.</summary>
        public IReadOnlyList<string> Activity(string characterId, string key) =>
            Find(characterId)?.activities?.For(key) ?? None;

        internal string[] WithOwn(string characterId, string[] pool)
        {
            var all = new List<string>(pool);
            all.AddRange(Own(characterId));
            return all.ToArray();
        }

        internal SecretPool.Entry[] FitSecrets(string characterId, SecretPool.Entry[] secrets)
        {
            var fits = new List<SecretPool.Entry>(Array.FindAll(secrets ?? new SecretPool.Entry[0], s => Array.IndexOf(_file.office_only_secrets, s.id) < 0));
            fits.AddRange(Find(characterId)?.secrets ?? new SecretPool.Entry[0]);
            return fits.ToArray();
        }

        /// <summary>Their answer to the producer: the one this place has for it, or else the shared one unless it stays in the office.</summary>
        internal string FitAnswer(string characterId, string key, string line)
        {
            string own = Find(characterId)?.producer?.Line(key);
            if (!string.IsNullOrEmpty(own))
                return own;
            return Array.IndexOf(_file.office_only, line) < 0 ? line : "...";
        }

        Character Find(string id) => Array.Find(_place.characters, c => c.id == id);
    }
}
