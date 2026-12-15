using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Aphae.Tests
{
    // Inject immediately before game Update, including in an unfocused batch Game view.
    [DefaultExecutionOrder(-10000)]
    public sealed class GalleryKeyboard : MonoBehaviour
    {
        public Keyboard Device;
        public KeyboardState State;

        void Update()
        {
            Device.MakeCurrent();
            InputSystem.QueueStateEvent(Device, State);
            InputSystem.Update();
        }
    }
}
