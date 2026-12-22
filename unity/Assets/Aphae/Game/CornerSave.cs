using System;
using System.Collections.Generic;
using System.IO;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    // One atomic file for both the sim and the moment in progress. No timestamps.
    public sealed class CornerSave
    {
        const int MaxBytes = 8 * 1024 * 1024;
        readonly string _path, _folder;
        public CornerPictures Pictures { get; private set; }
        readonly List<string> _setAside = new List<string>();

        public CornerSave(string folder)
        {
            _folder = folder;
            if (folder != null) _path = Path.Combine(folder, "corner.save");
        }

        // Countdown timers can legitimately run overdue while the room is quiet
        // or no pair is available. Social timestamps are in saved game minutes.
        static bool Valid(CornerRhythm.Timing t, float now)
        {
            bool Past(float value) => value >= 0 && value <= now;
            bool History(float[] values) => values == null || Array.TrueForAll(values, Past);
            return t != null && t.age >= 0 && t.age <= int.MaxValue &&
                t.next >= int.MinValue && t.next <= 270 &&
                t.big >= int.MinValue && t.big <= 18000 &&
                t.spread >= 0 && t.spread <= 45 && Past(t.pacedFrom) && History(t.turned) && History(t.moved);
        }

        public CornerRhythm Open(PlayableSetDefinition set, int seed)
        {
            _setAside.Clear();
            CornerRhythm room = null;
            // Check both, since a good main will also replace the backup.
            foreach (string path in _path == null ? Array.Empty<string>() : new[] { _path, _path + ".before" })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    using var reader = new BinaryReader(File.OpenRead(path));
                    // Bound the entire file before reading the variable-length JSON or allocating the sim.
                    if (reader.BaseStream.Length > MaxBytes) throw new InvalidDataException("Oversized room.");
                    var timing = JsonUtility.FromJson<CornerRhythm.Timing>(reader.ReadString());
                    var saved = SavedGame.Read(reader.ReadBytes((int)(reader.BaseStream.Length - reader.BaseStream.Position)));
                    if (saved.Place == set.id && Valid(timing, saved.Sim.Clock.GameMinutes) &&
                        Enum.IsDefined(typeof(CornerMoment), timing.last) &&
                        (uint)timing.first < saved.Sim.Agents.Count && (uint)timing.second < saved.Sim.Agents.Count)
                    {
                        room ??= new CornerRhythm(saved.Sim, timing);
                        continue;
                    }
                }
                catch (Exception ex) { Debug.LogWarning("Corner could not resume. " + ex.Message); }
                _setAside.Add(path);
            }
            Pictures = room == null ? new CornerPictures() : CornerPictures.Open(_folder, room.Sim);
            return room ?? new CornerRhythm(PlayableSetBuilder.CreateSimulation(set, seed));
        }

        public void Write(CornerRhythm room)
        {
            if (_path == null) return;
            try
            {
                var sim = room.Sim;
                var bytes = SavedGame.Write(sim.SetId, sim.Seed, new[] { new SavedGame.PlayedPlace(sim.SetId, sim) });
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                string temp = _path + ".new";
                using (var file = File.Create(temp))
                using (var writer = new BinaryWriter(file))
                {
                    writer.Write(JsonUtility.ToJson(room.Time));
                    writer.Write(bytes);
                    writer.Flush();
                    if (file.Length > MaxBytes) throw new InvalidDataException("Oversized room.");
                    file.Flush(true);
                }
                // Wait for a complete replacement. Moving a rejected main
                // first keeps it from rotating over the backup we resumed.
                while (_setAside.Count > 0)
                {
                    string path = _setAside[0];
                    if (File.Exists(path)) File.Move(path, $"{path}.unreadable-{Guid.NewGuid():N}");
                    _setAside.RemoveAt(0);
                }
                if (File.Exists(_path)) File.Replace(temp, _path, _path + ".before");
                else File.Move(temp, _path);
                Pictures?.Save(_folder, sim);
            }
            catch (Exception ex) { Debug.LogWarning("Corner could not save. " + ex.Message); }
        }
    }
}
