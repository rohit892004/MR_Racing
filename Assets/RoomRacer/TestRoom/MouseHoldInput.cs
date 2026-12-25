using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Takes the car with the keyboard and the mouse, to try it without a headset. Hold G: the car flies in front of the
    /// camera. Move the mouse to turn it, and let go of G to put it down.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CarInHand))]
    [DefaultExecutionOrder(-55)]
    [AddComponentMenu("Room Racer/Mouse Hold Input")]
    public sealed class MouseHoldInput : HoldInput
    {
        // Where the hand would be, seen from the camera (metres).
        static readonly Vector3 HandSpot = new Vector3(0.05f, -0.07f, 0.42f);

        // From straight away from the camera to where the nose points (degrees).
        const float NoseTurn = -125f;
        const float FlyTime = 0.2f;
        const float DegreesPerPixel = 0.4f;

        CarInHand hand;
        Vector3 fromSpot;
        Quaternion fromTurn;
        Quaternion turn;
        float done;

        public override string HowTo => "Hold G: the car flies to you. Move the mouse to turn it.";

        void Start() => hand = GetComponent<CarInHand>();

        void Update()
        {
            if (!hand.IsInHand)
            {
                if (DesktopControls.HoldPressed) Take();
                return;
            }
            if (DesktopControls.HoldHeld) Carry();
            else hand.LetGo();
        }

        void Take()
        {
            if (!hand.Take()) return;
            Transform car = hand.Car.transform;
            Transform eye = Camera.main.transform;
            fromSpot = car.position;
            fromTurn = car.rotation;
            Vector3 away = Vector3.ProjectOnPlane(eye.forward + eye.up * 0.01f, Vector3.up);
            turn = Quaternion.Inverse(eye.rotation) * Quaternion.LookRotation(away) * Quaternion.Euler(0f, NoseTurn, 0f);
            done = 0f;
        }

        void Carry()
        {
            if (!DesktopControls.LookHeld)
            {
                Vector2 delta = DesktopControls.LookDelta * DegreesPerPixel;
                turn = Quaternion.Euler(delta.y, -delta.x, 0f) * turn;
            }
            done = Mathf.Min(done + Time.deltaTime / FlyTime, 1f);
            float way = 1f - (1f - done) * (1f - done);
            Transform eye = Camera.main.transform;
            hand.Car.transform.SetPositionAndRotation(
                Vector3.Lerp(fromSpot, eye.TransformPoint(HandSpot), way),
                Quaternion.Slerp(fromTurn, eye.rotation * turn, way));
        }
    }
}
