using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RoomRacer
{
    /// <summary>Builds the scene for trying the track with a mouse, from the list in TestRoomPlan.</summary>
    static class TestRoomScene
    {
        public const string Path = TrackAssets.Root + "/Scenes/TrackTestRoom.unity";

        public static void Create()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.52f, 0.54f, 0.6f);

            AddRoom();
            AddLight();
            GameObject camera = AddCamera();

            var builder = (GameObject)PrefabUtility.InstantiatePrefab(TrackAssets.TrackBuilderPrefab());
            TrackAssets.Fill(builder.GetComponent<TrackBuilder>(), "input", camera.GetComponent<MouseTrackInput>());

            var help = new GameObject("Help", typeof(TestRoomHelp));
            TrackAssets.Fill(help.GetComponent<TestRoomHelp>(), "builder", builder.GetComponent<TrackBuilder>());
            if (CarMaker.IsReady())
            {
                CarMaker.AddToScene();
                GameMaker.AddToScene();
            }

            TrackAssets.MakeFolderFor(Path);
            EditorSceneManager.SaveScene(scene, Path);
            AssetDatabase.SaveAssets();
        }

        static void AddRoom()
        {
            Transform room = new GameObject("Room").transform;
            foreach (TestRoomPlan.Piece piece in TestRoomPlan.Pieces)
            {
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = piece.name;
                box.transform.SetParent(room, false);
                box.transform.SetPositionAndRotation(piece.centre, Quaternion.Euler(piece.tilt, 0f, 0f));
                box.transform.localScale = piece.size;
                box.GetComponent<Renderer>().sharedMaterial = TrackAssets.Coloured($"TestRoom/{piece.kind}", ColourOf(piece.kind));
            }
        }

        static Color ColourOf(TestRoomPlan.Kind kind)
        {
            switch (kind)
            {
                case TestRoomPlan.Kind.Carton: return new Color(0.72f, 0.55f, 0.38f);
                case TestRoomPlan.Kind.Board: return new Color(0.86f, 0.82f, 0.74f);
                case TestRoomPlan.Kind.Table: return new Color(0.42f, 0.30f, 0.22f);
                default: return new Color(0.62f, 0.62f, 0.64f);
            }
        }

        static void AddLight()
        {
            var light = new GameObject("Light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
        }

        static GameObject AddCamera()
        {
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(MouseTrackInput), typeof(FlyCamera));
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(3.3f, 3f, -3.9f);
            camera.transform.LookAt(new Vector3(-0.15f, 0f, 0.75f));

            var view = camera.GetComponent<Camera>();
            view.nearClipPlane = 0.05f;
            view.farClipPlane = 50f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.20f, 0.21f, 0.24f);
            return camera;
        }
    }
}
