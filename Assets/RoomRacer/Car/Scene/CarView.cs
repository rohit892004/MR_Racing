using System;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>Turns and steers the wheels you see, and switches on the brake lights. It doesn't change how the car drives.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Car))]
    [AddComponentMenu("Room Racer/Car View")]
    public sealed class CarView : MonoBehaviour
    {
        [Serializable]
        public struct WheelParts
        {
            [Tooltip("Moves up and down and steers. The brakes hang on this.")]
            public Transform hub;

            [Tooltip("Inside the hub. This one rolls.")]
            public Transform rolling;
        }

        [Tooltip("In the same order as the wheels of the car.")]
        [SerializeField] WheelParts[] wheels = new WheelParts[0];
        [SerializeField] Renderer[] brakeLights = new Renderer[0];

        Car car;

        public void SetUp(WheelParts[] wheelParts, Renderer[] lights)
        {
            wheels = wheelParts;
            brakeLights = lights;
        }

        void Awake() => car = GetComponent<Car>();

        void LateUpdate()
        {
            for (int i = 0; i < wheels.Length; i++)
            {
                Wheel wheel = car.Wheels[i];
                wheels[i].hub.localPosition = wheel.centre + Vector3.up * wheel.Height;
                wheels[i].hub.localRotation = Quaternion.Euler(0f, wheel.SteerAngle, 0f);
                wheels[i].rolling.localRotation = Quaternion.Euler(wheel.RollAngle, 0f, 0f);
            }
            foreach (Renderer brakeLight in brakeLights) brakeLight.enabled = car.IsBraking;
        }
    }
}
