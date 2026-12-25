using UnityEngine;

namespace RoomRacer
{
    /// <summary>Draws dark marks where a tyre slides. The oldest ones make room for new ones.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [AddComponentMenu("Room Racer/Skid Marks")]
    public sealed class SkidMarks : MonoBehaviour
    {
        const int Pieces = 700;
        const float PieceLength = 0.012f;
        const float HalfWidth = 0.0065f;
        const float AboveGround = 0.0025f;
        const float FromSlip = 0.12f;

        // A longer gap than this is a jump, not a mark (metres).
        const float LongestPiece = 0.12f;

        [SerializeField] GameLook look;

        readonly Vector3[] vertices = new Vector3[Pieces * 4];
        readonly Vector3[] marks = new Vector3[Pieces * 4];
        Mesh mesh;
        Car car;
        End[] ends = new End[0];
        int next;
        bool changed;

        struct End
        {
            public bool isMarking;
            public Vector3 spot;
            public Vector3 left;
            public Vector3 right;
            public float strength;
        }

        void Awake()
        {
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh = new Mesh { name = "Skid Marks" };
            mesh.MarkDynamic();
            var triangles = new int[Pieces * 6];
            for (int i = 0; i < Pieces; i++)
            {
                int corner = i * 4;
                int at = i * 6;
                triangles[at] = corner;
                triangles[at + 1] = corner + 2;
                triangles[at + 2] = corner + 1;
                triangles[at + 3] = corner + 1;
                triangles[at + 4] = corner + 2;
                triangles[at + 5] = corner + 3;
            }
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, marks);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 60f);
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var view = GetComponent<MeshRenderer>();
            view.sharedMaterial = look.skidMark;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Start()
        {
            car = FindAnyObjectByType<CarOnTrack>()?.Car;
            if (car == null) enabled = false;
            else ends = new End[car.Wheels.Length];
        }

        void OnDestroy() => Destroy(mesh);

        void LateUpdate()
        {
            for (int i = 0; i < ends.Length; i++) Follow(car.Wheels[i], ref ends[i]);
            if (!changed) return;
            changed = false;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, marks);
        }

        void Follow(Wheel wheel, ref End end)
        {
            bool slides = car.isActiveAndEnabled && wheel.OnGround && wheel.Slip > FromSlip;
            if (!slides)
            {
                end.isMarking = false;
                return;
            }

            Vector3 spot = wheel.Contact + wheel.GroundUp * AboveGround;
            Vector3 step = spot - end.spot;
            if (end.isMarking && step.magnitude < PieceLength) return;

            bool joins = end.isMarking && step.magnitude < LongestPiece;
            Vector3 along = joins ? step : car.transform.forward;
            Vector3 side = Vector3.Cross(wheel.GroundUp, along).normalized * HalfWidth;
            var now = new End { isMarking = true, spot = spot, left = spot - side, right = spot + side, strength = wheel.Slip };
            if (joins) AddPiece(end, now);
            end = now;
        }

        void AddPiece(End from, End to)
        {
            // The shader fades them out by itself, starting from this moment.
            float time = Time.timeSinceLevelLoad;
            int corner = next * 4;
            vertices[corner] = from.left;
            vertices[corner + 1] = from.right;
            vertices[corner + 2] = to.left;
            vertices[corner + 3] = to.right;
            marks[corner] = new Vector3(-1f, from.strength, time);
            marks[corner + 1] = new Vector3(1f, from.strength, time);
            marks[corner + 2] = new Vector3(-1f, to.strength, time);
            marks[corner + 3] = new Vector3(1f, to.strength, time);
            next = (next + 1) % Pieces;
            changed = true;
        }
    }
}
