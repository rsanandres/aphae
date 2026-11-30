using Aphae.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace Aphae.Game
{
    /// <summary>
    /// Scene entry point. Owns the simulation, steps it every frame, and
    /// builds the views that show it. The scene itself holds only the
    /// camera, the global light and this object; the rest is built here.
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        [Tooltip("Run seed. 0 picks a new one each run; the chosen seed is logged.")]
        [SerializeField] int seed;

        public Simulation Sim { get; private set; }
        public Hud Hud { get; private set; }
        public OfficeView OfficeView { get; private set; }

        void Awake()
        {
            int runSeed = seed != 0 ? seed : System.Environment.TickCount;
            Sim = new Simulation(runSeed);
            Debug.Log($"[seed] {runSeed}");

            var globalLight = FindFirstObjectByType<Light2D>();
            OfficeView = OfficeView.Create(transform, Sim, globalLight);
            Hud = Hud.Create(transform, Sim);
        }

        void Update()
        {
            HandleSpeedKeys();
            Sim.Tick(Time.deltaTime);
        }

        // Same keys as the Godot build: space pauses, comma and period step the speed.
        void HandleSpeedKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            if (keyboard.spaceKey.wasPressedThisFrame)
                Sim.Clock.TogglePause();
            if (keyboard.periodKey.wasPressedThisFrame)
                Sim.Clock.IncreaseSpeed();
            if (keyboard.commaKey.wasPressedThisFrame)
                Sim.Clock.DecreaseSpeed();
        }
    }
}
