using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Game
{
    // One cache per stage. Keep the imported material for each slot, including multi-material
    // meshes and hidden poses, so returning to Night or Paper is exact.
    internal sealed class SetMaterials
    {
        readonly Dictionary<(Material source, bool noir, bool actor), Material> _copies = new();
        readonly Dictionary<Material, Material> _originals = new();
        readonly List<Material> _slots = new();
        readonly List<MeshRenderer> _parts = new();

        public void Dress(GameObject model, StyleAssets assets, string look, bool actor = false)
        {
            bool styled = look == "Noir" || look == "Pixel";
            if (model == null || (!styled && _copies.Count == 0))
                return;
            model.GetComponentsInChildren(true, _parts);
            foreach (var part in _parts)
            {
                // The office owns selection rings and contact shadows.
                if (part.TryGetComponent<StyledRenderer>(out _))
                    continue;
                part.GetSharedMaterials(_slots);
                bool changed = false;
                for (int i = 0; i < _slots.Count; i++)
                {
                    var current = _slots[i];
                    if (current == null)
                        continue;
                    if (!_originals.TryGetValue(current, out var source))
                        source = current;
                    var next = styled ? Copy(assets, source, look == "Noir", actor) : source;
                    if (next == current)
                        continue;
                    _slots[i] = next;
                    changed = true;
                }
                if (changed)
                    part.SetSharedMaterials(_slots);
            }
        }

        Material Copy(StyleAssets assets, Material source, bool noir, bool actor)
        {
            var key = (source, noir, actor);
            if (_copies.TryGetValue(key, out var copy))
                return copy;

            // glTFast writes the gamma swatch as a vector. This works for named props as
            // well as the numbered swatches, even where the name includes lamp strength.
            Color swatch = source.HasProperty("baseColorFactor")
                ? (Color)source.GetVector("baseColorFactor") : source.color;
            var ink = noir ? Palette.Noir(swatch, actor) : Palette.Pixel(swatch);
            bool lamp = source.HasProperty("emissiveFactor") && source.GetColor("emissiveFactor").maxColorComponent > 0;
            copy = new Material(lamp ? assets.glow : assets.toon)
            {
                name = (noir ? "Noir " : "Pixel ") + source.name,
                hideFlags = HideFlags.DontSave
            };
            copy.SetColor("_BaseColor", ink);
            if (lamp)
                copy.SetFloat("_Intensity", 1f);
            else
            {
                // Preserve a lighter shadow band on the cast, particularly behind the eyes.
                Color shade = Color.Lerp(ink, noir ? Palette.NoirBlack : Palette.PixelShadow,
                    actor ? .29f : noir ? .63f : .42f);
                copy.SetColor("_ShadowColor", shade);
                copy.SetFloat("_Bands", noir ? 2f : 3f);
                copy.SetFloat("_BandEdge", .008f);
                copy.SetFloat("_LampStrength", noir ? .05f : .22f);
            }
            _copies.Add(key, copy);
            _originals.Add(copy, source);
            return copy;
        }

        public void Dispose()
        {
            foreach (var copy in _copies.Values)
                Object.Destroy(copy);
        }
    }
}
