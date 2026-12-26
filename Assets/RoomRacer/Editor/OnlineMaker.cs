#if ROOMRACER_NETCODE
using System.IO;
using RoomRacer.Online;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoomRacer
{
    /// <summary>
    /// Everything for playing together: the settings, the two prefabs that Netcode needs, the scene of the server program,
    /// and the program itself.
    /// </summary>
    static class OnlineMaker
    {
        const string ServerScene = TrackAssets.Root + "/Scenes/Server.unity";
        const string Program = "RoomRacerServer";

        public static OnlineSettings Settings() => TrackAssets.LoadOrMake("Settings/Online.asset", () =>
        {
            var settings = ScriptableObject.CreateInstance<OnlineSettings>();
            settings.desk = Part<Desk>("Online Desk");
            settings.room = Part<RoomLink>("Online Room");
            settings.car = AssetDatabase.LoadAssetAtPath<CarSettings>(TrackAssets.Root + "/Settings/CarSettings.asset");
            return settings;
        });

        /// <summary>Adds "Play together" to the game.</summary>
        public static void AddToGame(string prefab)
        {
            string path = $"{TrackAssets.Root}/{prefab}";
            GameObject game = PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool isNew = false;
                if (game.GetComponentInChildren<Together>(true) == null)
                {
                    TrackAssets.Fill(game.AddComponent<Together>(), "settings", Settings());
                    isNew = true;
                }
#if ROOMRACER_CLOUD
                if (game.GetComponentInChildren<UnityRelay>(true) == null)
                {
                    game.AddComponent<UnityRelay>();
                    isNew = true;
                }
#endif
                if (isNew) PrefabUtility.SaveAsPrefabAsset(game, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(game);
            }
        }

        static NetworkObject Part<T>(string name) where T : NetworkBehaviour
        {
            GameObject prefab = TrackAssets.LoadOrMakePrefab($"Prefabs/{name}.prefab", () =>
            {
                var root = new GameObject(name, typeof(NetworkObject), typeof(T));
                var part = root.GetComponent<NetworkObject>();
                part.SynchronizeTransform = false;
                part.AutoObjectParentSync = false;
                part.ActiveSceneSynchronization = false;
                part.SceneMigrationSynchronization = false;
                return root;
            });

            // Netcode gives every prefab a number when Unity imports it. Servers and headsets know the prefab by that number.
            var made = prefab.GetComponent<NetworkObject>();
            if (NumberOf(made) == 0)
            {
                AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(prefab), ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                made = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(prefab)).GetComponent<NetworkObject>();
            }
            if (NumberOf(made) == 0) Debug.LogError($"Netcode gave {name} no number. Select the prefab once and save the project.");
            return made;
        }

        static uint NumberOf(NetworkObject part) => new SerializedObject(part).FindProperty("GlobalObjectIdHash").uintValue;

        static void MakeServerScene()
        {
            OnlineSettings settings = Settings();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ServerScene) != null) return;

            // Beside the open scene, which stays as it is.
            Scene before = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var server = new GameObject("Server", typeof(ServerMain));
            TrackAssets.Fill(server.GetComponent<ServerMain>(), "settings", settings);
            var eye = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = Color.black;
            eye.cullingMask = 0;
            EditorSceneManager.SaveScene(scene, ServerScene);
            SceneManager.SetActiveScene(before);
            EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("Room Racer/Server/Make For Windows, With A Window")]
        static void MakeHomeServer() => Make(BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Player, "Home");

        [MenuItem("Room Racer/Server/Make For Windows")]
        static void MakeWindowsServer() => Make(BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Server, "Windows");

        [MenuItem("Room Racer/Server/Make For Linux")]
        static void MakeLinuxServer() => Make(BuildTarget.StandaloneLinux64, StandaloneBuildSubtarget.Server, "Linux");

        static void Make(BuildTarget target, StandaloneBuildSubtarget kind, string folder)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
            {
                Debug.LogError($"Unity can't build for {folder} here yet. In Unity Hub, open Installs, click the gear beside this version, choose Add Modules, and add Linux Dedicated Server Build Support.");
                return;
            }
            MakeServerScene();
            string place = $"Builds/Server/{folder}/{Program}{(target == BuildTarget.StandaloneWindows64 ? ".exe" : "")}";
            string home = Path.GetDirectoryName(place);
            try
            {
                // Some packages put files beside the program, and stumble over those of the last time.
                if (Directory.Exists(home)) Directory.Delete(home, true);
            }
            catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException)
            {
                // Windows keeps the files of a program that runs.
                Debug.LogError($"The server in {Path.GetFullPath(home)} is still running. Close it and try again.");
                return;
            }
            Directory.CreateDirectory(home);

            // A computer without a headset doesn't have to look for one.
            SerializedObject xr = HeadsetSettings();
            bool looksForHeadset = xr != null && xr.FindProperty("m_InitManagerOnStart").boolValue;
            if (looksForHeadset) SetLooks(xr, false);
            BuildTarget targetBefore = EditorUserBuildSettings.activeBuildTarget;
            StandaloneBuildSubtarget kindBefore = EditorUserBuildSettings.standaloneBuildSubtarget;
            try
            {
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ServerScene }, locationPathName = place, target = target, targetGroup = BuildTargetGroup.Standalone, subtarget = (int)kind,
                });
                string result = $"Server for {folder}: {report.summary.result}, {report.summary.totalSize / 1000000} MB, {report.summary.totalTime.TotalSeconds:0} seconds, {Path.GetFullPath(place)}";
                if (report.summary.result == BuildResult.Succeeded) Debug.Log(result);
                else Debug.LogError(result);
            }
            finally
            {
                if (looksForHeadset) SetLooks(xr, true);

                // The next build is for the headset again.
                EditorUserBuildSettings.standaloneBuildSubtarget = kindBefore;
                if (EditorUserBuildSettings.activeBuildTarget != targetBefore)
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(targetBefore), targetBefore);
            }
        }

        static SerializedObject HeadsetSettings()
        {
            foreach (string id in AssetDatabase.FindAssets("t:XRGeneralSettingsPerBuildTarget"))
                foreach (Object part in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(id)))
                    if (part != null && part.name == "Standalone Settings")
                    {
                        var settings = new SerializedObject(part);
                        if (settings.FindProperty("m_InitManagerOnStart") != null) return settings;
                    }
            return null;
        }

        static void SetLooks(SerializedObject settings, bool looks)
        {
            settings.FindProperty("m_InitManagerOnStart").boolValue = looks;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
