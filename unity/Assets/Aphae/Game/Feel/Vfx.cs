using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// The particle effects: a burst when something good happens, puffs
    /// under walking feet, confetti for a new day and dust motes drifting
    /// in the window light. One particle system per effect, reused with
    /// Emit, coloured from the palette; nothing is created per event.
    /// </summary>
    public sealed class Vfx : MonoBehaviour
    {
        ParticleSystem _burst, _puff, _confetti, _motes;

        public int SystemCount => transform.childCount;
        public int BurstParticles => _burst.particleCount;
        public int MoteParticles => _motes.particleCount;

        public static Vfx Create(Transform parent, Material particleMaterial, Room room)
        {
            var go = new GameObject("Vfx");
            go.transform.SetParent(parent, false);
            var vfx = go.AddComponent<Vfx>();
            vfx._burst = Make(go.transform, "Burst", particleMaterial, 0.6f, 0.09f, 0.6f, 200);
            vfx._puff = Make(go.transform, "Puff", particleMaterial, 0.32f, 0.07f, 0f, 120);
            vfx._confetti = Make(go.transform, "Confetti", particleMaterial, 1.2f, 0.11f, 1.6f, 200);
            vfx._motes = MakeMotes(go.transform, particleMaterial, room);
            return vfx;
        }

        static ParticleSystem Make(Transform parent, string name, Material material, float lifetime, float size,
            float gravity, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = lifetime;
            main.startSize = size;
            main.startSpeed = 0f;
            main.startColor = Palette.Cream; // every emit sets its own palette colour; this is only the fallback
            main.gravityModifier = gravity;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;

            var emission = system.emission;
            emission.enabled = false; // every particle is emitted by hand
            var shape = system.shape;
            shape.enabled = false;

            // Shrink to nothing and fade, so particles never pop out of existence.
            var sizeOver = system.sizeOverLifetime;
            sizeOver.enabled = true;
            sizeOver.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var colorOver = system.colorOverLifetime;
            colorOver.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Palette.NoTint, 0f), new GradientColorKey(Palette.NoTint, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colorOver.color = fade;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            system.Play();
            return system;
        }

        // Slow dust in the light from the windows: the one effect that loops, because it tells you the room is lived in.
        static ParticleSystem MakeMotes(Transform parent, Material material, Room room)
        {
            var system = Make(parent, "Motes", material, 9f, 0.045f, 0f, 40);
            var main = system.main;
            main.loop = true;
            main.startColor = Palette.WithAlpha(Palette.Cream, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.1f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.prewarm = true;
            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 2.2f;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(room.Width * 0.85f, 1.6f, room.Depth * 0.6f);
            shape.position = room.transform.position + new Vector3(0f, 1.5f, room.Depth * 0.12f);
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            // All three axes in the same curve mode, or Unity logs an error every frame.
            velocity.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.05f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.05f, -0.01f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.01f);
            system.Play();
            return system;
        }

        /// <summary>A ring of particles flying outward: a need restored, a good conversation.</summary>
        public void Burst(Vector3 at, Color color, int count = 10)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                direction.y = Mathf.Abs(direction.y) * 0.8f + 0.2f;
                var emit = new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = direction.normalized * Random.Range(1.6f, 2.6f),
                    startColor = color,
                };
                _burst.Emit(emit, 1);
            }
        }

        /// <summary>Drops thrown up from the water, and a ring running outward on top of it.</summary>
        public void Splash(Vector3 at, float strength = 1f)
        {
            int drops = Mathf.RoundToInt(24 * strength);
            for (int i = 0; i < drops; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f), outward = Random.Range(0.4f, 1.6f) * strength;
                var emit = new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = new Vector3(Mathf.Cos(angle) * outward, Random.Range(1.8f, 3.4f) * strength, Mathf.Sin(angle) * outward),
                    startColor = Palette.Spray,
                    startSize = Random.Range(0.08f, 0.2f),
                };
                _burst.Emit(emit, 1);
            }
            Ripple(at);
        }

        /// <summary>A ring of flecks spreading on the water.</summary>
        public void Ripple(Vector3 at)
        {
            const int flecks = 20;
            for (int i = 0; i < flecks; i++)
            {
                float angle = i * Mathf.PI * 2f / flecks;
                var away = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var emit = new ParticleSystem.EmitParams
                {
                    position = at + away * 0.5f + Vector3.up * 0.04f,
                    velocity = away * 1.3f,
                    startColor = Palette.Spray,
                    startSize = 0.09f,
                    startLifetime = 0.8f,
                };
                _puff.Emit(emit, 1);
            }
        }

        /// <summary>A few floor-coloured specks kicked up by a footstep.</summary>
        public void Puff(Vector3 at, Color color)
        {
            for (int i = 0; i < 3; i++)
            {
                var emit = new ParticleSystem.EmitParams
                {
                    position = at + new Vector3(Random.Range(-0.05f, 0.05f), 0.03f, Random.Range(-0.05f, 0.05f)),
                    velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.25f, 0.5f), Random.Range(-0.3f, 0.3f)),
                    startColor = color,
                };
                _puff.Emit(emit, 1);
            }
        }

        /// <summary>Reserved for the big moment: a new day beginning.</summary>
        public void Confetti(Vector3 at)
        {
            Color[] colors = { Palette.WarmYellow, Palette.Orange, Palette.Blue };
            for (int i = 0; i < 40; i++)
            {
                var emit = new ParticleSystem.EmitParams
                {
                    position = at + new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1f, 1f)),
                    velocity = new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(4f, 6.5f), Random.Range(-1.5f, 1.5f)),
                    startColor = colors[i % colors.Length],
                };
                _confetti.Emit(emit, 1);
            }
        }
    }
}
