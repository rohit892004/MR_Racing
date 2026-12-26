using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>A copy of the car to look at: no motor, no physics. For Echo, and for Mira's arrival.</summary>
    public sealed class CarCopy
    {
        readonly List<Transform> wheels = new List<Transform>();
        readonly List<Transform> frontHubs = new List<Transform>();
        readonly List<Transform> fans = new List<Transform>();
        readonly float wheelRadius;

        public Transform Transform { get; }

        /// <summary>A copy of a copy. This one doesn't touch the car, so it can be made while somebody drives.</summary>
        public CarCopy(CarCopy original, Transform parent, Material paint = null)
        {
            GameObject copy = Object.Instantiate(original.Transform.gameObject, parent);
            copy.name = "Car Copy";
            copy.SetActive(true);
            Transform = copy.transform;
            wheelRadius = original.wheelRadius;
            FindWheels();
            if (paint != null) PaintAll(paint);
        }

        /// <summary>Pass a material to paint all of it with that.</summary>
        public CarCopy(Car car, Transform parent, Material paint = null)
        {
            // Copied while it is switched off, none of its scripts wake up.
            GameObject original = car.gameObject;
            bool wasOn = original.activeSelf;
            original.SetActive(false);
            GameObject copy = Object.Instantiate(original, parent);
            original.SetActive(wasOn);

            copy.name = "Car Copy";
            Transform = copy.transform;
            wheelRadius = car.Wheels.Length > 0 ? car.Wheels[0].radius : 0.03f;

            // Parts that show nothing, like those to grab the car with, can go as a whole.
            for (int i = Transform.childCount - 1; i >= 0; i--)
                if (Transform.GetChild(i).GetComponentInChildren<Renderer>(true) == null) Object.DestroyImmediate(Transform.GetChild(i).gameObject);

            // Scripts first: they need the physics, so that can't go before them.
            foreach (MonoBehaviour script in copy.GetComponentsInChildren<CarView>(true)) Object.DestroyImmediate(script);
            foreach (MonoBehaviour script in copy.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(script);
            foreach (Collider part in copy.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(part);
            foreach (Rigidbody part in copy.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(part);
            FindWheels();
            if (paint != null) PaintAll(paint);
        }

        void FindWheels()
        {
            foreach (Transform part in Transform.GetComponentsInChildren<Transform>(true))
            {
                if (part.name == "Rolling") wheels.Add(part);
                if (part.name == "Fan") fans.Add(part);
            }
            foreach (Transform wheel in wheels)
                if (wheel.parent != Transform && wheel.parent.localPosition.z > 0f) frontHubs.Add(wheel.parent);
        }

        void PaintAll(Material paint)
        {
            foreach (Renderer part in Transform.GetComponentsInChildren<Renderer>(true))
            {
                // Glass and lamps would only make the ghost cloudy.
                Material[] old = part.sharedMaterials;
                bool isSolid = old.Length > 0 && old[0] != null && old[0].renderQueue < 3000;
                part.enabled = isSolid;
                var painted = new Material[old.Length];
                for (int i = 0; i < painted.Length; i++) painted[i] = paint;
                part.sharedMaterials = painted;
            }
        }

        /// <summary>Moves it, and turns the wheels to match.</summary>
        public void MoveTo(Vector3 position, Quaternion rotation, float driven)
        {
            Transform.SetPositionAndRotation(position, rotation);
            float turn = driven / Mathf.Max(wheelRadius, 0.001f) * Mathf.Rad2Deg;
            foreach (Transform wheel in wheels) wheel.Rotate(turn, 0f, 0f, Space.Self);
            foreach (Transform fan in fans) fan.Rotate(0f, 0f, Mathf.Abs(driven) * CarView.FanTurn, Space.Self);
        }

        /// <summary>Turns the front wheels (degrees, to the right).</summary>
        public void Steer(float degrees)
        {
            foreach (Transform hub in frontHubs) hub.localRotation = Quaternion.Euler(0f, degrees, 0f);
        }

        public void Show(bool shown)
        {
            if (Transform.gameObject.activeSelf != shown) Transform.gameObject.SetActive(shown);
        }
    }
}
