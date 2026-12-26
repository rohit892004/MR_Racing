// Temporary. Written by Claude to film the game for the trailer. Goes away with the Setup Check folder.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoomRacer
{
    /// <summary>A drawn living room instead of the bare test room. Its pictures and shapes lie in the Logs folder, not in the project.</summary>
    public static class FilmRoom
    {
        const string Folder = "Logs/RoomRacer/film/room/";
        const float Lift = 0.015f;

        /// <summary>The top of the flat box that the road goes over.</summary>
        public static readonly Vector3 Box = new Vector3(-0.75f, 0.16f, -2.28f);

        static readonly Vector2[] Balls =
        {
            new Vector2(1.60f, 0.90f), new Vector2(1.60f, 0.25f), new Vector2(1.60f, -0.40f), new Vector2(1.60f, -1.03f), new Vector2(1.43f, -1.65f),
            new Vector2(0.98f, -2.11f), new Vector2(0.35f, -2.28f), new Vector2(-0.20f, -2.28f), new Vector2(-0.75f, -2.28f), new Vector2(-1.30f, -2.28f),
            new Vector2(-1.65f, -2.28f), new Vector2(-2.14f, -2.08f), new Vector2(-2.34f, -1.59f), new Vector2(-2.14f, -1.10f), new Vector2(-1.65f, -0.90f),
            new Vector2(-1.00f, -0.90f), new Vector2(-0.56f, -0.72f), new Vector2(-0.38f, -0.28f), new Vector2(-0.56f, 0.17f), new Vector2(-1.00f, 0.35f),
            new Vector2(-1.68f, 0.35f), new Vector2(-2.35f, 0.35f), new Vector2(-2.79f, 0.53f), new Vector2(-2.98f, 0.97f), new Vector2(-2.79f, 1.42f),
            new Vector2(-2.35f, 1.60f), new Vector2(-1.80f, 1.60f), new Vector2(-1.32f, 1.60f), new Vector2(-0.75f, 1.60f), new Vector2(-0.10f, 1.60f),
            new Vector2(0.42f, 1.60f), new Vector2(0.90f, 1.60f), new Vector2(1.25f, 1.51f), new Vector2(1.51f, 1.25f),
        };

        public static bool IsBuilt { get; private set; }

        /// <summary>The road of the film, as balls on the floor and one on the box.</summary>
        public static List<Vector3> Road()
        {
            var points = new List<Vector3>();
            foreach (Vector2 ball in Balls) points.Add(new Vector3(ball.x, Lift + (Mathf.Abs(ball.x - Box.x) < 0.01f && Mathf.Abs(ball.y - Box.z) < 0.01f ? Box.y : 0f), ball.y));
            return points;
        }

        public static void Build()
        {
            GameObject old = GameObject.Find("Room");
            if (old != null) Object.DestroyImmediate(old);
            Transform home = new GameObject("Room").transform;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/RoomRacerSetupCheck/Film/FilmRoom.shader");
            using (var file = new BinaryReader(File.OpenRead(Folder + "room.bin")))
            {
                int parts = file.ReadInt32();
                for (int i = 0; i < parts; i++) AddPart(file, home, shader);
            }
            foreach (string line in File.ReadAllLines(Folder + "boxes.txt")) AddBox(line, home);

            // In the headset nothing of the game throws a hard shadow, because the real floor can't show it.
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) light.shadows = LightShadows.None;
            Physics.SyncTransforms();
            IsBuilt = true;
        }

        static void AddPart(BinaryReader file, Transform home, Shader shader)
        {
            string name = new string(file.ReadChars(file.ReadInt32()));
            int count = file.ReadInt32();
            var spots = new Vector3[count];
            var uvs = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                spots[i] = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
                uvs[i] = new Vector2(file.ReadSingle(), file.ReadSingle());
            }
            var corners = new int[file.ReadInt32()];
            for (int i = 0; i < corners.Length; i++) corners[i] = file.ReadInt32();

            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32, vertices = spots, uv = uvs, triangles = corners };
            mesh.RecalculateBounds();
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { anisoLevel = 16, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            string at = Folder + name + ".jpg";
            picture.LoadImage(File.ReadAllBytes(File.Exists(at) ? at : Folder + name + ".png"), false);
            var paint = new Material(shader) { mainTexture = picture };
            paint.SetFloat("_Shine", name.StartsWith("floor") ? 1f : 0f);

            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(home, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var view = part.GetComponent<MeshRenderer>();
            view.sharedMaterial = paint;
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
        }

        // name, middle, size, degrees around the upright axis
        static void AddBox(string line, Transform home)
        {
            string[] words = line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 8) return;
            float[] n = words.Skip(1).Select(word => float.Parse(word, CultureInfo.InvariantCulture)).ToArray();
            var box = new GameObject(words[0], typeof(BoxCollider));
            box.transform.SetParent(home, false);
            box.transform.SetPositionAndRotation(new Vector3(n[0], n[1], n[2]), Quaternion.Euler(0f, n[6], 0f));
            box.transform.localScale = new Vector3(n[3], n[4], n[5]);
        }
    }
}
#endif
