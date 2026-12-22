using System;
using System.IO;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    // One atomic file for both the sim and the moment in progress. No timestamps.
    public sealed class CornerSave
    {
        readonly string _path;

        public CornerSave(string folder)
        {
            if (folder != null) _path = Path.Combine(folder, "corner.save");
        }

        public CornerRhythm Open(PlayableSetDefinition set, int seed)
        {
            foreach (string path in _path == null ? Array.Empty<string>() : new[] { _path, _path + ".before" })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    using var reader = new BinaryReader(File.OpenRead(path));
                    var timing = JsonUtility.FromJson<CornerRhythm.Timing>(reader.ReadString());
                    var saved = SavedGame.Read(reader.ReadBytes((int)(reader.BaseStream.Length - reader.BaseStream.Position)));
                    if (saved.Place == set.id && timing != null && timing.age >= 0 &&
                        Enum.IsDefined(typeof(CornerMoment), timing.last) &&
                        (uint)timing.first < saved.Sim.Agents.Count && (uint)timing.second < saved.Sim.Agents.Count)
                        return new CornerRhythm(saved.Sim, timing);
                }
                catch (Exception ex) { Debug.LogWarning("Corner could not resume. " + ex.Message); }
            }
            return new CornerRhythm(PlayableSetBuilder.CreateSimulation(set, seed));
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
                using (var writer = new BinaryWriter(File.Create(temp)))
                {
                    writer.Write(JsonUtility.ToJson(room.Time));
                    writer.Write(bytes);
                }
                if (File.Exists(_path)) File.Replace(temp, _path, _path + ".before");
                else File.Move(temp, _path);
            }
            catch (Exception ex) { Debug.LogWarning("Corner could not save. " + ex.Message); }
        }
    }
}
