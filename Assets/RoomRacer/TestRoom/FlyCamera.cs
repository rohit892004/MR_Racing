using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Hold the right mouse button to look around. W A S D to move, Q and E for down and up, Shift to go faster.
    /// F follows the car, and F again lets go of it.
    /// </summary>
    [AddComponentMenu("Room Racer/Fly Camera")]
    public sealed class FlyCamera : MonoBehaviour
    {
        // Where the camera goes behind the car, and the spot it looks at in front of it (metres).
        const float Behind = 0.75f;
        const float Above = 0.42f;
        const float LookAhead = 0.25f;

        [SerializeField] float metresPerSecond = 2f;
        [SerializeField] float degreesPerPixel = 0.15f;

        Car followed;

        void Update()
        {
            if (DesktopControls.FollowPressed) followed = followed == null ? FindAnyObjectByType<Car>() : null;
            if (followed != null) return;

            if (DesktopControls.LookHeld)
            {
                Vector2 delta = DesktopControls.LookDelta * degreesPerPixel;
                Vector3 angles = transform.eulerAngles;
                float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x) - delta.y, -89f, 89f);
                transform.rotation = Quaternion.Euler(pitch, angles.y + delta.x, 0f);
            }

            float speed = metresPerSecond * (DesktopControls.FastHeld ? 3f : 1f);
            transform.Translate(DesktopControls.Move * (speed * Time.deltaTime), Space.Self);
        }

        void LateUpdate()
        {
            if (followed == null) return;
            Transform car = followed.transform;
            Vector3 ahead = Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
            Vector3 spot = car.position - ahead * Behind + Vector3.up * Above;
            transform.position = Vector3.Lerp(transform.position, spot, 1f - Mathf.Exp(-6f * Time.deltaTime));
            transform.LookAt(car.position + ahead * LookAhead);
        }
    }
}
