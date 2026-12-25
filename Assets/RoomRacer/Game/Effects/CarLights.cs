using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Headlights that shine on the real floor, the glow of the boost, and the trails of the tail lights. While Mira
    /// talks, the headlights flicker along with her voice.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Car Lights")]
    public sealed class CarLights : MonoBehaviour
    {
        const float BeamLength = 0.5f;

        [SerializeField] GameLook look;

        Car car;
        CarOnTrack racer;
        CarInHand hand;
        BoostTank tank;
        RoomLight room;
        Radio radio;
        Lamp headlight;
        Lamp fire;
        Renderer beams;
        MaterialPropertyBlock block;
        TrailRenderer[] trails;
        float boost;

        static readonly int Strength = Shader.PropertyToID("_Strength");

        void Start()
        {
            racer = FindAnyObjectByType<CarOnTrack>();
            tank = FindAnyObjectByType<BoostTank>();
            room = FindAnyObjectByType<RoomLight>();
            radio = FindAnyObjectByType<Radio>();
            if (racer == null)
            {
                enabled = false;
                return;
            }
            car = racer.Car;
            hand = racer.GetComponent<CarInHand>();
            racer.WasPutBack += OnPutBack;
            Vector3 size = car.Size;

            headlight = Lamp.Add(gameObject, "Headlight", look.light, 1.9f, 1f, 0.95f);
            headlight.angle = 42f;

            // Behind the nose of the car, so the light is as wide as the car where it starts.
            headlight.transform.localPosition = new Vector3(0f, size.y * 0.5f, size.z * 0.22f);
            headlight.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);

            fire = Lamp.Add(gameObject, "Boost Glow", look.warm, 0.7f, 1f, 0.4f);
            fire.transform.localPosition = new Vector3(0f, size.y * 0.4f, -size.z * 0.55f);

            beams = NewBeams(size);
            block = new MaterialPropertyBlock();
            trails = new[] { NewTrail(-1f, size), NewTrail(1f, size) };
        }

        void OnDestroy()
        {
            if (racer != null) racer.WasPutBack -= OnPutBack;
        }

        void LateUpdate()
        {
            Transform body = car.transform;
            transform.SetPositionAndRotation(body.position, body.rotation);
            transform.localScale = body.localScale;
            bool there = car.isActiveAndEnabled;
            float dark = room != null ? room.DarknessNow : 0f;
            float voice = radio != null && radio.Current != null && radio.Current.speaker == Speaker.Mira ? radio.Loudness : 0f;

            headlight.Strength = there ? Mathf.Lerp(0.16f + voice * 0.5f, 1f - voice * 0.35f, dark) : 0f;
            beams.enabled = there && (dark > 0.05f || voice > 0.05f);
            block.SetFloat(Strength, dark * 0.5f * (1f - voice * 0.4f) + (1f - dark) * voice * 0.5f);
            beams.SetPropertyBlock(block);

            // On its way from the hand to the road it glows too.
            bool flies = hand != null && hand.IsFlying;
            bool burning = there && (flies || tank != null && tank.IsBurning);
            boost = Mathf.MoveTowards(boost, burning ? 1f : 0f, Time.deltaTime * (burning ? 8f : 3f));
            fire.Strength = boost * Random.Range(0.75f, 1.1f);
            foreach (TrailRenderer trail in trails)
            {
                trail.emitting = there;
                trail.widthMultiplier = 0.012f + 0.022f * boost;
                float speed = there ? Mathf.Clamp01(Mathf.Abs(car.Speed) / car.Settings.topSpeed - 0.35f) : 0f;
                Color color = Color.Lerp(look.danger, look.warm, boost);
                color.a = Mathf.Clamp01(speed * 0.55f + boost * 0.6f);
                trail.startColor = color;
                color.a = 0f;
                trail.endColor = color;
            }
        }

        void OnPutBack(bool asked)
        {
            foreach (TrailRenderer trail in trails) trail.Clear();
        }

        Renderer NewBeams(Vector3 size)
        {
            Mesh one = Shapes.Beam(BeamLength, 0.02f, 0.17f, 0.75f);
            var both = new CombineInstance[2];
            for (int i = 0; i < 2; i++)
            {
                both[i].mesh = one;
                both[i].transform = Matrix4x4.TRS(new Vector3((i * 2 - 1) * size.x * 0.34f, size.y * 0.47f, size.z * 0.47f), Quaternion.Euler(4f, (i * 2 - 1) * 2f, 0f), Vector3.one);
            }
            var mesh = new Mesh { name = "Beams" };
            mesh.CombineMeshes(both);
            Destroy(one);

            var thing = new GameObject("Beams", typeof(MeshFilter), typeof(MeshRenderer));
            thing.transform.SetParent(transform, false);
            thing.GetComponent<MeshFilter>().sharedMesh = mesh;
            var view = thing.GetComponent<MeshRenderer>();
            view.sharedMaterial = look.beam;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return view;
        }

        TrailRenderer NewTrail(float side, Vector3 size)
        {
            var trail = new GameObject("Tail Light Trail", typeof(TrailRenderer)).GetComponent<TrailRenderer>();
            trail.transform.SetParent(transform, false);
            trail.transform.localPosition = new Vector3(side * size.x * 0.4f, size.y * 0.55f, -size.z * 0.47f);
            trail.sharedMaterial = look.beam;
            trail.time = 0.28f;
            trail.minVertexDistance = 0.015f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.2f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return trail;
        }
    }
}
