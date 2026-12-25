using UnityEngine;

namespace RoomRacer
{
    /// <summary>A round door of light. It opens with a crackle, lights up the room around it, and closes with a pop.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Room Racer/Portal")]
    public sealed class Portal : MonoBehaviour
    {
        const float Radius = 0.25f;
        const float OpenTime = 1.1f;
        const float CloseTime = 0.3f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Strength = Shader.PropertyToID("_Strength");
        static readonly int Open_ = Shader.PropertyToID("_Open");

        [SerializeField] GameLook look;
        [SerializeField] SoundBook sounds;

        Transform door;
        Renderer disc;
        Renderer rim;
        Lamp glow;
        AudioSource hum;
        MaterialPropertyBlock discBlock;
        MaterialPropertyBlock rimBlock;
        float open;
        bool isWanted;

        public bool IsOpen => isWanted && open > 0.9f;

        void Awake()
        {
            door = new GameObject("Door").transform;
            door.SetParent(transform, false);
            disc = NewView("Disc", Shapes.Square(Radius * 2f), look.portalDisc);
            rim = NewView("Rim", Shapes.Ring(Radius * 0.93f, 0.013f), look.neon);
            glow = Lamp.Add(door.gameObject, "Portal Glow", look.portal, 1.6f, 0.9f, 0.7f);
            hum = Sounds.AddSource(door.gameObject, sounds.portalHum);
            discBlock = new MaterialPropertyBlock();
            rimBlock = new MaterialPropertyBlock();
            door.gameObject.SetActive(false);
        }

        /// <summary>Opens it over a spot on the ground. The car drives through along forward.</summary>
        public void Open(Vector3 ground, Vector3 forward, Vector3 up)
        {
            isWanted = true;
            door.SetPositionAndRotation(ground + up * (Radius * 0.62f), Quaternion.LookRotation(forward, up));
            door.gameObject.SetActive(true);
            Sounds.PlayAt(Sound.Zap, door.position);
            Sounds.PlayAt(Sound.PortalOpen, door.position);
        }

        public void Close()
        {
            if (!isWanted) return;
            isWanted = false;
            Sounds.PlayAt(Sound.PortalClose, door.position);
        }

        /// <summary>Did something that moved from one spot to the other go through?</summary>
        public bool Passes(Vector3 from, Vector3 to)
        {
            if (!IsOpen) return false;
            float before = Vector3.Dot(from - door.position, door.forward);
            float after = Vector3.Dot(to - door.position, door.forward);
            return before <= 0f && after > 0f && Vector3.Distance(Vector3.Lerp(from, to, 0.5f), door.position) < Radius * 1.3f;
        }

        void Update()
        {
            open = Mathf.MoveTowards(open, isWanted ? 1f : 0f, Time.deltaTime / (isWanted ? OpenTime : CloseTime));
            bool shown = open > 0f;
            if (door.gameObject.activeSelf != shown) door.gameObject.SetActive(shown);
            if (!shown) return;

            // First a bright crack, then it springs open a little too far and settles.
            float wide = isWanted ? OutBack(Mathf.Clamp01(open * 1.6f - 0.6f)) : open;
            float tall = isWanted ? OutBack(Mathf.Clamp01(open * 1.9f)) : open;
            door.localScale = new Vector3(Mathf.Max(wide, 0.03f), Mathf.Max(tall, 0.03f), 1f);

            float beat = 1f + 0.08f * Mathf.Sin(Time.time * 6f);
            discBlock.SetFloat(Open_, open);
            disc.SetPropertyBlock(discBlock);
            rimBlock.SetColor(BaseColor, look.portal);
            rimBlock.SetFloat(Strength, 1.3f * beat);
            rim.SetPropertyBlock(rimBlock);
            glow.Strength = open * beat;

            hum.volume = open * 0.55f * Volumes.Effects;
            if (!hum.isPlaying && hum.clip != null) hum.Play();
        }

        static float OutBack(float t)
        {
            const float Over = 1.7f;
            float back = t - 1f;
            return 1f + (Over + 1f) * back * back * back + Over * back * back;
        }

        Renderer NewView(string name, Mesh mesh, Material material)
        {
            var thing = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            thing.transform.SetParent(door, false);
            thing.GetComponent<MeshFilter>().sharedMesh = mesh;
            var view = thing.GetComponent<MeshRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return view;
        }
    }
}
