using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Floats over the car while there is nothing to drive with, and says what to do. For a scene without the game. The game
    /// has a better one, see Pad Sign.
    /// </summary>
    [RequireComponent(typeof(CarOnTrack))]
    [RequireComponent(typeof(CarDriver))]
    [AddComponentMenu("Room Racer/Controller Hint")]
    public sealed class ControllerHint : MonoBehaviour
    {
        const string Words = "Switch on a gamepad, or take your Quest controllers.\nFirst time? Pair a gamepad in the headset:\nSettings > Devices > Gamepad.";
        const float AboveCar = 0.32f;
        const float LetterHeight = 0.022f;

        CarOnTrack racer;
        CarDriver driver;
        Transform eyes;
        GameObject sign;
        bool notNeeded;

        void Start()
        {
            racer = GetComponent<CarOnTrack>();
            driver = GetComponent<CarDriver>();
            OVRCameraRig rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig != null) eyes = rig.centerEyeAnchor;

            const int Sharpness = 80;
            sign = new GameObject("Controller Hint");
            sign.transform.SetParent(transform, false);
            var text = sign.AddComponent<TextMesh>();
            text.text = Words;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = Sharpness;
            text.characterSize = LetterHeight * 10f / Sharpness;
            text.anchor = TextAnchor.LowerCenter;
            text.alignment = TextAlignment.Center;
            sign.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
        }

        void LateUpdate()
        {
            if (driver.IsDriving) notNeeded = true;
            Transform car = racer.Car.transform;
            bool shown = !notNeeded && InHands.Now == null && car.gameObject.activeSelf && eyes != null;
            if (sign.activeSelf != shown) sign.SetActive(shown);
            if (!shown) return;

            Vector3 spot = car.position + Vector3.up * AboveCar;
            sign.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(spot - eyes.position));
        }
    }
}
