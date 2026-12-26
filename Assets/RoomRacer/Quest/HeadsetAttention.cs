using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Notices when the player does something else: Meta's menu is open, another app is in front, or the headset is off the head.
    /// Meta's store asks every game to stop then, and to leave the controllers alone.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public sealed class HeadsetAttention : MonoBehaviour
    {
        // Whoever pushes the headset up or laughs is gone for a blink (seconds).
        const float OffFor = 0.4f;

        bool hasButtons = true;
        bool isInFront = true;
        float offSince = float.PositiveInfinity;

        void OnEnable()
        {
            OVRManager.InputFocusLost += OnButtonsLost;
            OVRManager.InputFocusAcquired += OnButtonsBack;
            OVRManager.VrFocusLost += OnCovered;
            OVRManager.VrFocusAcquired += OnInFront;
            OVRManager.HMDUnmounted += OnTakenOff;
            OVRManager.HMDMounted += OnPutOn;
        }

        void OnDisable()
        {
            OVRManager.InputFocusLost -= OnButtonsLost;
            OVRManager.InputFocusAcquired -= OnButtonsBack;
            OVRManager.VrFocusLost -= OnCovered;
            OVRManager.VrFocusAcquired -= OnInFront;
            OVRManager.HMDUnmounted -= OnTakenOff;
            OVRManager.HMDMounted -= OnPutOn;
            Attention.IsHere = true;
        }

        void Update()
        {
            // Somebody who presses a button of the game sees the game, whatever the sensor at the forehead says.
            if (offSince < float.PositiveInfinity && OVRInput.Get(OVRInput.Button.Any)) offSince = float.PositiveInfinity;
            Attention.IsHere = hasButtons && isInFront && Time.unscaledTime < offSince + OffFor;
        }

        void OnButtonsLost() => hasButtons = false;
        void OnButtonsBack() => hasButtons = true;
        void OnCovered() => isInFront = false;
        void OnInFront() => isInFront = true;
        void OnTakenOff() => offSince = Time.unscaledTime;
        void OnPutOn() => offSince = float.PositiveInfinity;
    }
}
