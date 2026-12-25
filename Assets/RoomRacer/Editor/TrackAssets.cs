using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RoomRacer
{
    /// <summary>
    /// The settings, materials and prefabs. Each is made the first time it is needed. After that it is yours
    /// to change: nothing here overwrites a file that already exists.
    /// </summary>
    static class TrackAssets
    {
        public const string Root = "Assets/RoomRacer";

        const int IgnoreRaycastLayer = 2;
        const int FirstFreeLayer = 6;
        const float BallSize = 0.045f;
        const float DotSize = 0.05f;
        const float LineWidth = 0.004f;

        public static TrackSettings Settings() => LoadOrMake("Settings/TrackSettings.asset", () =>
        {
            var settings = ScriptableObject.CreateInstance<TrackSettings>();
            settings.roomLayers = ~(1 << IgnoreRaycastLayer | 1 << TrackLayer());
            return settings;
        });

        public static Material Track() =>
            LoadOrMake("Materials/Track.mat", () => new Material(Shader.Find("RoomRacer/Track")));

        public static Material RoomOccluder() =>
            LoadOrMake("Materials/RoomOccluder.mat", () => new Material(Shader.Find("RoomRacer/Room Occluder")));

        /// <summary>The same for the player's hands. Those are measured well, so they stay where they are.</summary>
        public static Material HandOccluder() =>
            LoadOrMake("Materials/HandOccluder.mat", () =>
            {
                var material = new Material(Shader.Find("RoomRacer/Room Occluder"));
                material.SetFloat("_PushBack", 0f);
                return material;
            });

        /// <summary>A plain coloured material.</summary>
        public static Material Coloured(string name, Color color, bool lit = true) =>
            LoadOrMake($"Materials/{name}.mat", () =>
            {
                var material = new Material(Shader.Find(lit ? "Universal Render Pipeline/Lit" : "Universal Render Pipeline/Unlit"));
                material.SetColor("_BaseColor", color);
                if (lit) material.SetFloat("_Smoothness", 0.15f);
                return material;
            });

        /// <summary>Everything the track needs, ready to drop in a scene. Only the input has to be filled in.</summary>
        public static GameObject TrackBuilderPrefab() => LoadOrMakePrefab("Prefabs/TrackBuilder.prefab", () =>
        {
            var root = new GameObject("Track Builder", typeof(TrackBuilder));

            GameObject track = Child(root, "Track", typeof(MeshFilter), typeof(MeshRenderer), typeof(TrackView));
            Dress(track.GetComponent<Renderer>(), Track());

            GameObject pointer = Child(root, "Pointer", typeof(TrackPointer));
            Material pointerMaterial = Coloured("Pointer", Color.white, lit: false);

            var line = Child(pointer, "Line", typeof(LineRenderer)).GetComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = LineWidth;
            Dress(line, pointerMaterial);

            GameObject dot = Shape(PrimitiveType.Cylinder, "Dot", new Vector3(DotSize, 0.001f, DotSize), pointerMaterial);
            dot.transform.SetParent(pointer.transform, false);

            GameObject balls = Child(root, "Balls", typeof(PointMarkers));

            Fill(pointer.GetComponent<TrackPointer>(), "line", line);
            Fill(pointer.GetComponent<TrackPointer>(), "dot", dot.GetComponent<Renderer>());
            Fill(balls.GetComponent<PointMarkers>(), "ballPrefab", BallPrefab());

            var builder = root.GetComponent<TrackBuilder>();
            Fill(builder, "settings", Settings());
            Fill(builder, "view", track.GetComponent<TrackView>());
            Fill(builder, "pointer", pointer.GetComponent<TrackPointer>());
            Fill(builder, "markers", balls.GetComponent<PointMarkers>());
            return root;
        });

        static GameObject BallPrefab() => LoadOrMakePrefab("Prefabs/Ball.prefab", () =>
            Shape(PrimitiveType.Sphere, "Ball", Vector3.one * BallSize, Coloured("Ball", new Color(1f, 0.52f, 0.1f))));

        /// <summary>Sets a slot in the Inspector.</summary>
        public static void Fill(Object target, string slot, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(slot).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // The track gets a layer of its own, so the pointer can look past it at the room.
        static int TrackLayer()
        {
            int layer = LayerMask.NameToLayer(TrackView.LayerName);
            if (layer >= 0) return layer;

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            for (int i = FirstFreeLayer; i < layers.arraySize; i++)
            {
                SerializedProperty name = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(name.stringValue)) continue;
                name.stringValue = TrackView.LayerName;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }

            // All 32 layers are taken. TrackView falls back to this one too.
            return IgnoreRaycastLayer;
        }

        static GameObject Child(GameObject parent, string name, params Type[] components)
        {
            var child = new GameObject(name, components);
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        static GameObject Shape(PrimitiveType type, string name, Vector3 size, Material material)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            shape.transform.localScale = size;
            Object.DestroyImmediate(shape.GetComponent<Collider>());
            Dress(shape.GetComponent<Renderer>(), material);
            return shape;
        }

        static void Dress(Renderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public static T LoadOrMake<T>(string path, Func<T> make) where T : Object
        {
            path = $"{Root}/{path}";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;

            T made = make();
            MakeFolderFor(path);
            AssetDatabase.CreateAsset(made, path);
            return made;
        }

        public static GameObject LoadOrMakePrefab(string path, Func<GameObject> make)
        {
            path = $"{Root}/{path}";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            GameObject made = make();
            MakeFolderFor(path);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(made, path);
            Object.DestroyImmediate(made);
            return prefab;
        }

        public static void MakeFolderFor(string path)
        {
            string folder = path.Substring(0, path.LastIndexOf('/'));
            if (AssetDatabase.IsValidFolder(folder)) return;
            MakeFolderFor(folder);
            AssetDatabase.CreateFolder(folder.Substring(0, folder.LastIndexOf('/')), folder.Substring(folder.LastIndexOf('/') + 1));
        }
    }
}
