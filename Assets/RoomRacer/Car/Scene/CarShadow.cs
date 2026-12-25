using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// A soft dark patch under the car. It works on the real floor too, and shows how high the car jumps. Without it
    /// the car seems to float.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Renderer))]
    [AddComponentMenu("Room Racer/Car Shadow")]
    public sealed class CarShadow : MonoBehaviour
    {
        const float Highest = 1.2f;
        const float AboveGround = 0.003f;

        static readonly int Strength = Shader.PropertyToID("_Strength");

        [SerializeField] Car car;
        [Range(0f, 1f)] [SerializeField] float darkness = 0.6f;

        Renderer patch;
        MaterialPropertyBlock block;

        void Awake()
        {
            patch = GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            Transform body = car.transform;
            Vector3 from = body.position + Vector3.up * 0.06f;
            RaycastHit ground = default;
            patch.enabled = car.gameObject.activeSelf && car.TryFindGround(from, Highest, out ground);
            if (!patch.enabled) return;

            // Higher up, a shadow gets bigger and fainter.
            float height = Mathf.Clamp01((ground.distance - 0.06f) / Highest);
            Vector3 ahead = Vector3.ProjectOnPlane(body.forward, ground.normal);
            if (ahead.sqrMagnitude < 0.0001f) ahead = Vector3.ProjectOnPlane(body.up, ground.normal);
            transform.SetPositionAndRotation(ground.point + ground.normal * AboveGround, Quaternion.LookRotation(ahead, ground.normal));
            transform.localScale = new Vector3(car.Size.x * 1.35f, 1f, car.Size.z * 1.15f) * ((1f + height) * body.localScale.x);
            block.SetFloat(Strength, darkness * (1f - height));
            patch.SetPropertyBlock(block);
        }
    }
}
