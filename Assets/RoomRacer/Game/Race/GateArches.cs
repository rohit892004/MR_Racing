using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Shows the gates of a course as arches of light over the road. The next one is bright. The start gate is bigger,
    /// and has three lamps for the countdown.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Gate Arches")]
    public sealed class GateArches : MonoBehaviour
    {
        const float Width = 0.5f;

        // It stands this far outside the road on each side.
        const float Beside = 0.025f;
        const float Height = 0.2f;
        const float StartHeight = 0.3f;
        const float PopTime = 0.35f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Strength = Shader.PropertyToID("_Strength");

        [SerializeField] GameLook look;

        readonly List<Arch> arches = new List<Arch>();
        readonly Arch[] lamps = new Arch[3];
        Mesh small;
        Mesh big;
        Lamp glow;
        Course course;
        int next;
        Pose lampsHang;
        Arch line;
        int lampsOn;
        bool isGreen;
        float startedAt;
        float lampsLeaveAt;

        sealed class Arch
        {
            public Transform transform;
            public MeshFilter shape;
            public Material paint;
            public float poppedAt = -10f;
        }

        void Awake()
        {
            small = Shapes.Arch(Width, Height, 0.011f);
            big = Shapes.Arch(Width + 0.06f, StartHeight, 0.017f);
            Mesh ball = Shapes.Crystal(0.02f);
            for (int i = 0; i < 3; i++)
            {
                lamps[i] = NewView("Lamp", ball);
                lamps[i].transform.localScale = Vector3.one * 1.2f;
                lamps[i].transform.gameObject.SetActive(false);
            }
            line = NewView("Start Line", Shapes.Tube("Start Line", new List<Vector3> { Vector3.left * 0.5f, Vector3.right * 0.5f }, false, 0.012f));
            line.transform.gameObject.SetActive(false);
            glow = Lamp.Add(gameObject, "Gate Glow", look.good, 0.7f, 0.5f, 0.35f);
            glow.enabled = false;
        }

        void OnDestroy()
        {
            foreach (Arch arch in arches) Destroy(arch.paint);
            foreach (Arch lamp in lamps) Destroy(lamp.paint);
            if (line != null) Destroy(line.paint);
        }

        /// <summary>
        /// Puts an arch over every gate. A race can start somewhere else than at the big arch. Then a line lies there, and the lamps
        /// for the countdown hang over it.
        /// </summary>
        public void Show(Course newCourse, TrackSample start)
        {
            Show(newCourse);
            lampsHang = new Pose(start.position, Quaternion.LookRotation(start.forward, start.up));
            line.transform.SetPositionAndRotation(start.position + start.up * 0.012f, lampsHang.rotation);
            line.transform.localScale = new Vector3(start.half * 2f, 1f, 1f);
            line.paint.SetColor(BaseColor, look.light);
            line.paint.SetFloat(Strength, 0.9f);
            line.transform.gameObject.SetActive(true);
        }

        /// <summary>Puts an arch over every gate. The race starts at the big one.</summary>
        public void Show(Course newCourse)
        {
            course = newCourse;
            line.transform.gameObject.SetActive(false);
            if (course.Gates.Count > 0) lampsHang = new Pose(course.Gates[0].position, Quaternion.LookRotation(course.Gates[0].forward, course.Gates[0].up));
            startedAt = Time.time;
            next = 0;
            while (arches.Count < course.Gates.Count) arches.Add(NewView("Gate", small));
            for (int i = 0; i < arches.Count; i++)
            {
                bool used = i < course.Gates.Count;
                arches[i].transform.gameObject.SetActive(used);
                if (!used) continue;
                arches[i].shape.sharedMesh = i == 0 ? big : small;
                arches[i].poppedAt = -10f;
                Gate gate = course.Gates[i];
                arches[i].transform.SetPositionAndRotation(gate.position, Quaternion.LookRotation(gate.forward, gate.up));
            }
            glow.enabled = true;
        }

        public void Hide()
        {
            course = null;
            foreach (Arch arch in arches) arch.transform.gameObject.SetActive(false);
            SetLamps(0, false);
            line.transform.gameObject.SetActive(false);
            glow.enabled = false;
        }

        /// <summary>Lights up the arch that was passed, and the next one.</summary>
        public void Pass(int gate, int nextGate)
        {
            arches[gate].poppedAt = Time.time;
            next = nextGate;
        }

        /// <summary>The countdown: so many red lamps, or all green.</summary>
        public void SetLamps(int on, bool green)
        {
            lampsOn = on;
            isGreen = green;
            lampsLeaveAt = green ? Time.time + 1.2f : float.PositiveInfinity;
        }

        void LateUpdate()
        {
            ShowLamps();
            if (course == null) return;
            for (int i = 0; i < course.Gates.Count; i++) ShowArch(arches[i], i);
            Gate target = course.Gates[next];
            glow.transform.position = target.position + target.up * 0.1f;
        }

        void ShowArch(Arch arch, int index)
        {
            // They rise out of the road one after the other.
            float up = Mathf.Clamp01((Time.time - startedAt) * 2.2f - index * 0.12f);
            up = 1f - (1f - up) * (1f - up) * (1f - up);

            float pop = 1f - Mathf.Clamp01((Time.time - arch.poppedAt) / PopTime);
            bool isNext = index == next;
            float beat = isNext ? 0.85f + 0.15f * Mathf.Sin(Time.time * 7f) : 0.4f;
            Color color = index == 0 ? look.warm : look.good;
            float wide = Mathf.Max(1f, (course.Gates[index].half + Beside) * 2f / Width);
            arch.transform.localScale = new Vector3(wide * (1f + pop * 0.25f), Mathf.Max(up, 0.001f) * (1f + pop * 0.35f), 1f);
            arch.paint.SetColor(BaseColor, Color.Lerp(color, look.light, pop * 0.7f));
            arch.paint.SetFloat(Strength, Mathf.Lerp(beat, 1.8f, pop));
        }

        void ShowLamps()
        {
            bool shown = course != null && lampsOn > 0 && Time.time < lampsLeaveAt;

            // The race is on. The start line has done its work.
            if (isGreen && Time.time > lampsLeaveAt && line.transform.gameObject.activeSelf) line.transform.gameObject.SetActive(false);
            for (int i = 0; i < 3; i++)
            {
                GameObject lamp = lamps[i].transform.gameObject;
                if (lamp.activeSelf != shown) lamp.SetActive(shown);
                if (!shown) continue;
                lamps[i].transform.SetPositionAndRotation(lampsHang.position + lampsHang.rotation * new Vector3((i - 1) * 0.085f, StartHeight - 0.05f, -0.01f), Quaternion.Euler(0f, Time.time * 90f, 0f));
                lamps[i].paint.SetColor(BaseColor, isGreen ? look.good : look.danger);
                lamps[i].paint.SetFloat(Strength, i < lampsOn ? 1.6f : 0.12f);
            }
        }

        Arch NewView(string name, Mesh mesh)
        {
            var thing = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            thing.transform.SetParent(transform, false);
            var arch = new Arch { transform = thing.transform, shape = thing.GetComponent<MeshFilter>(), paint = new Material(look.neon) };
            arch.shape.sharedMesh = mesh;
            var view = thing.GetComponent<MeshRenderer>();
            view.sharedMaterial = arch.paint;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return arch;
        }
    }
}
