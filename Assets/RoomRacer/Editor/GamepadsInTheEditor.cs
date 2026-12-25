using System;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Layouts;

namespace RoomRacer
{
    /// <summary>
    /// With Android as the target, OpenXR adds a layout named "DPad" in the Editor. For Unity's Input System that is the same
    /// name as "Dpad", the cross on every gamepad. So no gamepad works in the Editor any more. This puts the right one back.
    /// On the headset it doesn't happen: there OpenXR only adds the controllers that are switched on.
    /// </summary>
    static class GamepadsInTheEditor
    {
        const string Cross = "Dpad";

        [InitializeOnLoadMethod]
        static void Watch()
        {
            InputSystem.onLayoutChange += (name, change) =>
            {
                if (string.Equals(name, Cross, StringComparison.OrdinalIgnoreCase)) EditorApplication.delayCall += PutBack;
            };
            EditorApplication.delayCall += PutBack;
        }

        static void PutBack()
        {
            InputControlLayout layout = InputSystem.LoadLayout(Cross);
            if (layout == null || layout.isDeviceLayout) InputSystem.RegisterLayout<DpadControl>(Cross);
        }
    }
}
