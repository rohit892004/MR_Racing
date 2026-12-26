#if ROOMRACER_META_XR && ROOMRACER_MRUK
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RoomRacer
{
    /// <summary>Builds the scene for the headset: Meta's camera rig, passthrough, your scanned room and the track builder.</summary>
    static class QuestScene
    {
        public const string Path = TrackAssets.Root + "/Scenes/QuestRoom.unity";

        const string CameraRig = "Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab";
        const string RoomLoader = "Packages/com.meta.xr.mrutilitykit/Core/Tools/MRUK.prefab";
        const string RoomSurfaces = "Packages/com.meta.xr.mrutilitykit/Core/Tools/EffectMesh.prefab";

        public static void Create()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.52f, 0.54f, 0.6f);

            AddCameraRig();
            new GameObject("Passthrough", typeof(OVRPassthroughLayer));
            AddRoom();
            AddLight();
            AddTrackBuilder();
            if (CarMaker.IsReady())
            {
                CarMaker.AddToScene();
#if ROOMRACER_ISDK
                HandMaker.AddToScene();
#endif
                GameMaker.AddToScene();
            }

            TrackAssets.MakeFolderFor(Path);
            EditorSceneManager.SaveScene(scene, Path);
            PutFirstInBuild();
            AssetDatabase.SaveAssets();
        }

        static void AddCameraRig()
        {
            GameObject rig = Place(CameraRig);

            var manager = rig.GetComponent<OVRManager>();
            manager.trackingOriginType = OVRManager.TrackingOrigin.FloorLevel;
            manager.isInsightPassthroughEnabled = true;

            // Sharper whenever the headset has time to spare.
            manager.enableDynamicResolution = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(manager);

            // The real room shows wherever this camera draws nothing.
            Camera eyes = rig.GetComponent<OVRCameraRig>().centerEyeAnchor.GetComponent<Camera>();
            eyes.clearFlags = CameraClearFlags.SolidColor;
            eyes.backgroundColor = Color.clear;
            PrefabUtility.RecordPrefabInstancePropertyModifications(eyes);
        }

        // The scanned room becomes solid, so the pointer can hit it, and invisible, so it only hides the track.
        static void AddRoom()
        {
            Place(RoomLoader);

            var surfaces = Place(RoomSurfaces).GetComponent<EffectMesh>();
            surfaces.SpawnOnStart = MRUK.RoomFilter.AllRooms;
            surfaces.MeshMaterial = TrackAssets.RoomOccluder();
            surfaces.Colliders = true;

            // The scan has every box and table in it. The other labels are plain blocks that would fill the
            // space under a table. ScannedRoom adds them only where there is no scan.
            surfaces.Labels = MRUKAnchor.SceneLabels.FLOOR | MRUKAnchor.SceneLabels.GLOBAL_MESH;
            PrefabUtility.RecordPrefabInstancePropertyModifications(surfaces);
            surfaces.gameObject.AddComponent<ScannedRoom>();
        }

        static void AddLight()
        {
            var light = new GameObject("Light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.None;
            light.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
        }

        static void AddTrackBuilder()
        {
            var added = (GameObject)PrefabUtility.InstantiatePrefab(TrackAssets.TrackBuilderPrefab());
            TrackAssets.Fill(added.GetComponent<TrackBuilder>(), "input", added.AddComponent<QuestTrackInput>());
            Selection.activeObject = added;
        }

        static GameObject Place(string prefab) =>
            (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab));

        // The app opens with the first scene in this list.
        static void PutFirstInBuild()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(scene => scene.path == Path);
            scenes.Insert(0, new EditorBuildSettingsScene(Path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
