using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Makes the room dark, also the real one, and lets the lamps shine in it. In passthrough it darkens the picture of
    /// the room; where a lamp shines, it lets the picture through again. That looks like real light on your real floor.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    [AddComponentMenu("Room Racer/Room Light")]
    public sealed class RoomLight : MonoBehaviour
    {
        // The same number as in RoomRacer.hlsl.
        const int MostLamps = 6;

        static readonly int Spots = Shader.PropertyToID("_RoomRacerLampSpot");
        static readonly int Aims = Shader.PropertyToID("_RoomRacerLampAim");
        static readonly int Colors = Shader.PropertyToID("_RoomRacerLampColor");
        static readonly int Count = Shader.PropertyToID("_RoomRacerLampCount");
        static readonly int Night = Shader.PropertyToID("_RoomRacerNight");

        [SerializeField] GameLook look;

        [Tooltip("Seconds from light to dark.")]
        [Range(0.1f, 5f)] [SerializeField] float fadeTime = 1.6f;

        readonly Vector4[] spots = new Vector4[MostLamps];
        readonly Vector4[] aims = new Vector4[MostLamps];
        readonly Vector4[] colors = new Vector4[MostLamps];
        Camera eyes;
        Color backgroundBefore;
        Light sun;
        float sunBefore;
        Color ambientBefore;
        float mirrorBefore;

        /// <summary>0 is the room as it is, 1 is night.</summary>
        public float Darkness { get; set; }

        /// <summary>How dark it is right now. It follows Darkness.</summary>
        public float DarknessNow { get; private set; }

        void Start()
        {
            eyes = Camera.main;
            if (eyes != null) backgroundBefore = eyes.backgroundColor;
            foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional) sun = light;
            if (sun != null) sunBefore = sun.intensity;
            ambientBefore = RenderSettings.ambientLight;
            mirrorBefore = RenderSettings.reflectionIntensity;
        }

        void OnDisable()
        {
            Shader.SetGlobalVector(Night, Vector4.zero);
            Shader.SetGlobalFloat(Count, 0f);
        }

        void LateUpdate()
        {
            DarknessNow = Mathf.MoveTowards(DarknessNow, Mathf.Clamp01(Darkness), Time.deltaTime / fadeTime);
            PassOnNight();
            PassOnLamps();
        }

        void PassOnNight()
        {
            Color tint = look.night.linear;
            float dark = look.night.a * DarknessNow;
            Shader.SetGlobalVector(Night, new Vector4(tint.r, tint.g, tint.b, dark));

            // Where the scan has no surface, the darkness comes from the background of the camera.
            if (eyes != null)
            {
                bool showsRoom = backgroundBefore.a < 0.5f;
                Color black = showsRoom ? new Color(tint.r * dark, tint.g * dark, tint.b * dark, dark).gamma : Color.Lerp(backgroundBefore, look.night, dark);
                black.a = showsRoom ? dark : 1f;
                eyes.backgroundColor = black;
            }

            if (sun != null) sun.intensity = sunBefore * (1f - 0.8f * DarknessNow);
            RenderSettings.ambientLight = ambientBefore * (1f - 0.7f * DarknessNow);
            RenderSettings.reflectionIntensity = mirrorBefore * (1f - 0.6f * DarknessNow);
        }

        void PassOnLamps()
        {
            int used = 0;
            foreach (Lamp lamp in Lamp.All)
            {
                if (used == MostLamps) break;
                float strength = lamp.brightness * lamp.Strength;
                if (strength <= 0.004f) continue;
                Transform place = lamp.transform;
                Vector3 spot = place.position;
                Vector3 aim = place.forward;
                Color color = lamp.color.linear * strength;
                spots[used] = new Vector4(spot.x, spot.y, spot.z, 1f / Mathf.Max(lamp.range, 0.01f));
                aims[used] = lamp.angle >= 180f ? new Vector4(0f, 0f, 0f, -9f) : new Vector4(aim.x, aim.y, aim.z, Mathf.Cos(lamp.angle * Mathf.Deg2Rad));
                colors[used] = new Vector4(color.r, color.g, color.b, lamp.clears * lamp.Strength);
                used++;
            }
            Shader.SetGlobalVectorArray(Spots, spots);
            Shader.SetGlobalVectorArray(Aims, aims);
            Shader.SetGlobalVectorArray(Colors, colors);
            Shader.SetGlobalFloat(Count, used);
        }
    }
}
