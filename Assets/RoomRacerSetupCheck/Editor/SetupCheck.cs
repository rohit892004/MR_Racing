// Temporary. Written by Claude to set up and test this project for Quest. "9 Remove" deletes this folder again.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Meta.XR.MRUtilityKit;

namespace RoomRacer.SetupCheck
{
    [InitializeOnLoad]
    static class SetupCheck
    {
        const string Menu = "Room Racer/Setup Check/";
        const string Out = "Logs/RoomRacer/";
        const string QuestScene = "Assets/RoomRacer/Scenes/QuestRoom.unity";
        const string Playing = "RoomRacer.SetupCheck.Playing";

        static readonly object Lock = new object();

        static SetupCheck()
        {
            // Unity's helpers that import things load this too.
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            Directory.CreateDirectory(Out);
            var console = new FileInfo(Out + "console.txt");
            if (console.Exists && console.Length > 2000000) console.Delete();
            Application.logMessageReceivedThreaded += (text, stack, type) =>
            {
                if (text.StartsWith("The On-Tile") || text.StartsWith("Shader warning") || text.Contains("exceeds previous array size")) return;
                lock (Lock) File.AppendAllText(Out + "console.txt", $"{DateTime.Now:HH:mm:ss} [{type}] {text}\n{(type == LogType.Log ? "" : stack + "\n")}");
            };
            File.WriteAllText(Out + "loaded.txt", $"{DateTime.Now:HH:mm:ss}\ntarget {EditorUserBuildSettings.activeBuildTarget}\nscene {SceneManager.GetActiveScene().path}\nplaying {EditorApplication.isPlayingOrWillChangePlaymode}\n");
            if (SessionState.GetBool(Playing, false)) EditorApplication.update += PlayStep;
            RoomRacer.Show.Say = text => Note("show.log", text);
            RoomRacer.Show.Shoot = name => ShootView(name);
            RoomRacer.Show.Finished = () => EditorApplication.ExitPlaymode();
            RoomRacer.Show.RunScenario = file => Scenario.Run(file);
        }

        internal static void Note(string file, string text) => File.AppendAllText(Out + file, $"{DateTime.Now:HH:mm:ss} {text}\n");

        [MenuItem(Menu + "1 Make Quest Scene")]
        static void MakeScene()
        {
            try
            {
                string id = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                if (id.Contains("template")) PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.roomracer.mrracing");
                Note("scene.txt", $"app id: {id} -> {PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)}");

                AssetDatabase.DeleteAsset(QuestScene);
                bool ran = EditorApplication.ExecuteMenuItem("Room Racer/Open Quest Scene");
                AssetDatabase.SaveAssets();
                Note("scene.txt", $"menu ran: {ran}, scene now: {SceneManager.GetActiveScene().path}");
                DescribeScene();
            }
            catch (Exception e) { Note("scene.txt", "FAILED " + e); }
            Rules();
        }

        static void DescribeScene()
        {
            var text = new StringBuilder();
            int missing = 0;
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    int gone = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                    missing += gone;
                    int depth = 0;
                    for (Transform p = t.parent; p != null; p = p.parent) depth++;
                    text.AppendLine($"{new string(' ', depth * 2)}{t.name}: {string.Join(", ", t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name))}{(gone > 0 ? "  MISSING SCRIPT" : "")}");
                }
            text.AppendLine($"missing scripts: {missing}");
            text.AppendLine("build list: " + string.Join(", ", EditorBuildSettings.scenes.Select(s => s.path + (s.enabled ? "" : " (off)"))));
            Note("scene.txt", "\n" + text);
        }

        [MenuItem(Menu + "2 Fix Setup Rules")]
        static async void FixRules()
        {
            try
            {
                await OVRProjectSetup.FixAllAsync(BuildTargetGroup.Android);
                SaveScenes();
                AssetDatabase.SaveAssets();
                Note("rules.txt", "fixed");
            }
            catch (Exception e) { Note("rules.txt", "FAILED " + e); }
            Rules();
        }

        // Meta's own report on what is still wrong with the project.
        static void Rules()
        {
            try
            {
                OVRProjectSetupCLI.GenerateProjectSetupReport();
                foreach (string file in Directory.GetFiles(".", "setuptoolreport_*.json"))
                {
                    File.Copy(file, Out + "rules.json", true);
                    File.Delete(file);
                }
                Note("rules.txt", "report written");
            }
            catch (Exception e) { Note("rules.txt", "FAILED " + e); }
        }

        [MenuItem(Menu + "3 Run Tests")]
        static void Tests()
        {
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Results());
            testingUntil = EditorApplication.timeSinceStartup + 240.0;
            api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, assemblyNames = new[] { "RoomRacer.Tests", "RoomRacer.Online.Tests", "RoomRacer.Online.Game.Tests" } }));
        }

        // The next command waits for the tests.
        static double testingUntil;

        sealed class Results : ICallbacks
        {
            public void RunStarted(ITestAdaptor tests) => Note("tests.txt", "started " + tests.TestCaseCount);
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result)
            {
                if (!result.HasChildren) Note("tests.txt", $"  {result.TestStatus} {result.Test.Name} {result.Message}");
            }
            public void RunFinished(ITestResultAdaptor result)
            {
                // The runner still has to put the scene back that was open before.
                testingUntil = EditorApplication.timeSinceStartup + 4.0;
                Note("tests.txt", $"finished: {result.PassCount} passed, {result.FailCount} failed, {result.SkipCount} skipped");
            }
        }

        // For a scene without a name, Unity would open a window and wait for a person.
        static void SaveScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isDirty && !string.IsNullOrEmpty(scene.path)) EditorSceneManager.SaveScene(scene);
            }
        }

        [MenuItem(Menu + "4 Play")]
        static void Play()
        {
            SaveScenes();
            EditorSceneManager.OpenScene(QuestScene);
            SessionState.SetBool(Playing, true);
            SessionState.SetInt(Playing + "Step", 0);
            SessionState.SetFloat(Playing + "Start", (float)EditorApplication.timeSinceStartup);
            Note("play.txt", "starting");
            EditorApplication.EnterPlaymode();
        }

        static int waited;

        static void PlayStep()
        {
            if (!EditorApplication.isPlaying) return;
            Application.runInBackground = true;
            waited++;
            int step = SessionState.GetInt(Playing + "Step", 0);
            try
            {
                double since = EditorApplication.timeSinceStartup - SessionState.GetFloat(Playing + "Start", 0f);
                MRUK kit = MRUK.Instance;
                if (step == 0)
                {
                    bool ready = kit != null && kit.IsInitialized && kit.Rooms.Count > 0;
                    if (!ready && since < 60) return;
                    Note("play.txt", $"room kit ready: {ready} after {since:0}s, frame {Time.frameCount}, headset present: {OVRManager.isHmdPresent}, xr device: '{UnityEngine.XR.XRSettings.loadedDeviceName}' active {UnityEngine.XR.XRSettings.isDeviceActive}");
                    if (ready)
                        foreach (MRUKRoom room in kit.Rooms)
                            Note("play.txt", $"  {room.name}: from headset {room.IsLocal}, scan mesh {room.GlobalMeshAnchor != null}, {string.Join(" ", room.Anchors.Select(a => a.Label))}");
                    Next(1);
                }
                else if (step == 1 && waited > 20)
                {
                    foreach (Collider c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
                        Note("play.txt", $"  solid: {c.transform.parent?.name}/{c.name} {c.GetType().Name} {c.bounds.center} {c.bounds.size}");
                    DrawTrack();
                    Next(2);
                }
                else if (step == 2 && waited > 20)
                {
                    var builder = UnityEngine.Object.FindAnyObjectByType<TrackBuilder>();
                    Note("play.txt", $"points {builder.Layout.Points.Count}, closed {builder.Layout.IsClosed}, length {builder.Path.Length:0.00} m, issues {builder.Path.Issues}, solid {UnityEngine.Object.FindAnyObjectByType<TrackView>().Solid.bounds.size}");
                    Pictures();
                    Next(3);
                }
                else if (step == 3 && waited > 5)
                {
                    Note("play.txt", "done");
                    Stop();
                }
            }
            catch (Exception e)
            {
                Note("play.txt", "FAILED " + e);
                Stop();
            }
        }

        static void Next(int step)
        {
            waited = 0;
            SessionState.SetInt(Playing + "Step", step);
        }

        static void Stop()
        {
            SessionState.SetBool(Playing, false);
            EditorApplication.update -= PlayStep;
            EditorApplication.ExitPlaymode();
        }

        // Puts points round the middle of the room, on whatever is solid there, like a player would.
        static void DrawTrack()
        {
            var builder = UnityEngine.Object.FindAnyObjectByType<TrackBuilder>();
            MRUKRoom room = MRUK.Instance.GetCurrentRoom() ?? MRUK.Instance.Rooms[0];
            Bounds area = room.GetRoomBounds();
            Note("play.txt", $"room {area.center} {area.size}");
            for (int i = 0; i < 8; i++)
            {
                float turn = i / 8f * Mathf.PI * 2f;
                Vector3 above = new Vector3(area.center.x + Mathf.Cos(turn) * area.extents.x * 0.6f, area.min.y + 1.6f, area.center.z + Mathf.Sin(turn) * area.extents.z * 0.6f);
                if (!Physics.Raycast(above, Vector3.down, out RaycastHit hit, 5f, builder.Settings.roomLayers, QueryTriggerInteraction.Ignore))
                {
                    Note("play.txt", $"  nothing under {above}");
                    continue;
                }
                builder.Layout.Add(hit.point + Vector3.up * builder.Settings.lift);
                Note("play.txt", $"  point on {hit.collider.transform.parent?.name} at {hit.point}");
            }
            if (builder.Layout.CanClose) builder.Layout.Close();
        }

        static void Pictures()
        {
            MRUKRoom room = MRUK.Instance.GetCurrentRoom() ?? MRUK.Instance.Rooms[0];
            Bounds area = room.GetRoomBounds();
            var eye = new GameObject("Setup Check Camera", typeof(Camera)).GetComponent<Camera>();
            eye.enabled = false;
            eye.nearClipPlane = 0.05f;
            eye.fieldOfView = 70f;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(0.45f, 0.5f, 0.55f, 1f);
            eye.transform.position = new Vector3(area.center.x + area.extents.x * 0.8f, area.min.y + 2.2f, area.center.z - area.extents.z * 0.8f);
            eye.transform.LookAt(new Vector3(area.center.x, area.min.y + 0.2f, area.center.z));
            Shoot(eye, "game.png");

            // The same view with the room made visible, to see what the track lies on and hides behind.
            var plain = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            plain.SetColor("_BaseColor", new Color(0.75f, 0.72f, 0.66f));
            foreach (EffectMesh mesh in UnityEngine.Object.FindObjectsByType<EffectMesh>(FindObjectsSortMode.None)) mesh.OverrideEffectMaterial(plain);
            Shoot(eye, "room.png");
            UnityEngine.Object.Destroy(eye.gameObject);
        }

        static void Shoot(Camera eye, string file)
        {
            var target = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            eye.targetTexture = target;
            eye.Render();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = before;
            eye.targetTexture = null;
            File.WriteAllBytes(Out + file, picture.EncodeToPNG());
            Note("play.txt", "picture " + file);
        }

        static bool justBuild;
        const string OwnKeyForTries = "RoomRacer.SetupCheck.OwnKeyForTries";

        [MenuItem(Menu + "5 Build APK")]
        static void Build()
        {
            SaveScenes();
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Builds");
            Note("build.txt", "started");
            // Android turns a new version with another key away. So a try has the same key as the version that is on the headset: Unity's
            // test key, or the user's own one as soon as the version from Meta's store is there.
            bool ownKey = PlayerSettings.Android.useCustomKeystore;
            PlayerSettings.Android.useCustomKeystore = ownKey && EditorPrefs.GetBool(OwnKeyForTries, false);
            Note("build.txt", "key: " + (PlayerSettings.Android.useCustomKeystore ? "the user's own" : "Unity's test key"));
            try
            {
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = "Builds/MR_Racing.apk",
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                });
                BuildSummary sum = report.summary;
                Note("build.txt", $"{sum.result}: {sum.totalErrors} errors, {sum.totalWarnings} warnings, {sum.totalTime}, {(File.Exists("Builds/MR_Racing.apk") ? new FileInfo("Builds/MR_Racing.apk").Length : 0)} bytes");
                foreach (BuildStep step in report.steps)
                    foreach (BuildStepMessage message in step.messages)
                        if (message.type != LogType.Log && !message.content.Contains("Shader warning")) Note("build.txt", $"  [{message.type}] {step.name}: {message.content}");
                if (sum.result == BuildResult.Succeeded && !justBuild)
                {
                    Install();
                    StartApp();
                }
            }
            catch (Exception e) { Note("build.txt", "FAILED " + e); }
            finally
            {
                PlayerSettings.Android.useCustomKeystore = ownKey;
                AssetDatabase.SaveAssets();
            }
        }

        static System.Reflection.MethodInfo StoreVersion(string method) => Type.GetType("RoomRacer.StoreVersion, RoomRacer.Editor").GetMethod(method);

        // Runs one step when its name is written to this file, so nobody has to give up the mouse for it.
        const string CommandFile = "Logs/RoomRacer/command.txt";
        static double nextLook;

        [InitializeOnLoadMethod]
        static void WatchForCommands()
        {
            if (!AssetDatabase.IsAssetImportWorkerProcess()) EditorApplication.update += LookForCommand;
        }

        static void LookForCommand()
        {
            if (EditorApplication.timeSinceStartup < nextLook || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            nextLook = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.timeSinceStartup < testingUntil || !File.Exists(CommandFile)) return;

            // Several lines are done one after the other, also when Unity loads its scripts again in between.
            string[] all = File.ReadAllText(CommandFile).Split('\n').Select(line => line.Trim()).Where(line => line != "").ToArray();
            string command = all.Length > 0 ? all[0] : "";

            // Changing scripts or scenes while the game runs breaks it, so these wait until it has stopped.
            bool needsStop = Delivery.ChangesFiles(command) || command == "import" || command == "hands" || command == "game" || command.StartsWith("show") || command == "refresh" || command == "car" || command == "build" || command == "tests" || command == "remove";
            if (needsStop && EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
                return;
            }
            if (command == "wait" && (EditorApplication.isPlayingOrWillChangePlaymode || Scenario.IsRunning)) return;
            // A build stops nothing that is still running. It waits for that.
            if ((command.StartsWith("build") || command.StartsWith("target ") || command.StartsWith("server ") || command.StartsWith("store ")) && EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (all.Length > 1) File.WriteAllLines(CommandFile, all.Skip(1));
            else File.Delete(CommandFile);
            if (command == "") return;
            Note("commands.txt", command + " starts");
            if (command.StartsWith("product ")) { PlayerSettings.productName = command.Substring(8).Trim(); AssetDatabase.SaveAssets(); Note("commands.txt", $"the game is called {PlayerSettings.productName} now"); return; }
            if (command.StartsWith("company ")) { PlayerSettings.companyName = command.Substring(8).Trim(); AssetDatabase.SaveAssets(); Note("commands.txt", $"made by {PlayerSettings.companyName}"); return; }
            if (command.StartsWith("version ")) { PlayerSettings.bundleVersion = command.Substring(8).Trim(); AssetDatabase.SaveAssets(); Note("commands.txt", $"version {PlayerSettings.bundleVersion}"); return; }
            if (command.StartsWith("app id "))
            {
                // The number of the game in Meta's store. It is no secret: every copy of the game carries it.
                Oculus.Platform.PlatformSettings.MobileAppID = command.Substring(7).Trim();
                EditorUtility.SetDirty(Oculus.Platform.PlatformSettings.Instance);
                AssetDatabase.SaveAssets();
                Note("commands.txt", $"{command} done, {AssetDatabase.GetAssetPath(Oculus.Platform.PlatformSettings.Instance)}");
                return;
            }
            if (command.StartsWith("pause ") && double.TryParse(command.Substring(6), out double rest))
            {
                nextLook = EditorApplication.timeSinceStartup + rest;
                return;
            }
            switch (command)
            {
                case "refresh": AssetDatabase.Refresh(); break;
                case "import": AssetDatabase.ImportPackage(Out + "RoomRacer.unitypackage", false); break;
                case "game": AddGame(); break;
                case "grab": Grab(); break;
                case "clear sound":
                    foreach (System.Reflection.Assembly part in AppDomain.CurrentDomain.GetAssemblies())
                        if (part.GetName().Name == "RoomRacer.Editor") part.GetType("RoomRacer.QuestProject").GetMethod("UseClearSound").Invoke(null, null);
                    Note("commands.txt", "sample rate now " + new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0]).FindProperty("m_SampleRate").intValue);
                    break;
                case "perf": Note("headset.txt", "perf\n" + Tail(Adb("logcat -d -v time -s VrApi:I"), 12)); break;
                case "auto story": case "auto free": case "auto off": Auto(command.Substring(5)); break;
                case "hands": AddHands(); break;
                case "show hold quest": case "show story": case "show story again": case "show story quest": case "show free": case "show forget": case "show together": case "show together host": case "show together bad": case "show together quest": case "show together relay": case "show pads": case "show one quest": case "show road": case "show away": case "show away quest": case "show stuck": StartShow(command.Substring(5)); break;
                case "tests": Tests(); break;
                case "wait": break;
                case "store check": Note("commands.txt", "still missing for the store: " + string.Join(" | ", (IEnumerable<string>)StoreVersion("Missing").Invoke(null, null))); break;
                case "store make":
                    // The real one. The owner of the game made the key and typed its passwords into Unity.
                    var missing = (List<string>)StoreVersion("Missing").Invoke(null, null);
                    if (missing.Count > 0)
                    {
                        Note("commands.txt", "store make: not yet, " + string.Join(" | ", missing));
                        break;
                    }
                    var why = new object[1];
                    var real = (string)StoreVersion("Make").Invoke(null, why);
                    Note("commands.txt", real == null ? "store make: FAILED, " + why[0] : $"store make: {real}, {new FileInfo(real).Length} bytes, number {PlayerSettings.Android.bundleVersionCode}");
                    break;
                case "traffic":
                    // How much the game sent and got, by the headset's own count. Only the game's own lines are kept.
                    string id = Adb("shell pm list packages -U com.roomracer.mrracing").Split(':').Last().Trim();
                    bool isGame = false;
                    string[] own = Adb("shell \"dumpsys netstats detail\"").Split('\n').Where(line =>
                    {
                        if (line.Contains("ident=")) isGame = line.Contains(" uid=" + id + " ");
                        return isGame;
                    }).ToArray();
                    File.WriteAllText(Out + "traffic.txt", $"{DateTime.Now:HH:mm:ss} uid {id}\n" + string.Join("\n", own));
                    break;
                case "store trial":
                    // The same steps as for the store, only for trying out.
                    // It moves out of the way, so nobody uploads this one, and the number stays free.
                    var answer = new object[1];
                    int numberBefore = PlayerSettings.Android.bundleVersionCode;
                    var made = (string)StoreVersion("Make").Invoke(null, answer);
                    PlayerSettings.Android.bundleVersionCode = numberBefore;
                    AssetDatabase.SaveAssets();
                    if (made != null)
                    {
                        if (File.Exists(Out + "store_trial.apk")) File.Delete(Out + "store_trial.apk");
                        File.Move(made, Out + "store_trial.apk");
                    }
                    Note("commands.txt", $"store trial: {made} {answer[0]}");
                    break;
                case "only quest 3":
                    OVRProjectConfig config = OVRProjectConfig.CachedProjectConfig;
                    config.targetDeviceTypes = new List<OVRProjectConfig.DeviceType> { OVRProjectConfig.DeviceType.Quest3, OVRProjectConfig.DeviceType.Quest3S };
                    OVRProjectConfig.CommitProjectConfig(config);
                    if (OVRManifestPreprocessor.DoesAndroidManifestExist()) OVRManifestPreprocessor.GenerateOrUpdateAndroidManifest(silentMode: true);
                    AssetDatabase.SaveAssets();
                    Note("commands.txt", "for " + string.Join(", ", config.targetDeviceTypes));
                    break;
                case "build": Build(); break;
                case "build only": justBuild = true; try { Build(); } finally { justBuild = false; } break;
                case "devices": FindHeadset(); break;
                case "photos": HeadsetCamera.Fetch(); break;
                case "tries with own key": EditorPrefs.SetBool(OwnKeyForTries, true); break;
                case "tries with test key": EditorPrefs.SetBool(OwnKeyForTries, false); break;
                case "where":
                    // Only about this game: for whom it is installed, from where, and whether it runs.
                    Note("headset.txt", "where\ncurrent user " + Adb("shell am get-current-user").Trim() + "\n" + Adb("shell \"dumpsys package com.roomracer.mrracing | grep -E 'User [0-9]+:|versionCode|installerPackageName|initiatingPackage|lastUpdateTime|firstInstallTime|enabled='\"")
                        + "running as: " + Adb("shell pidof com.roomracer.mrracing") + "worn: " + Worn());
                    break;
                case "network": NetworkCheck.Run(Adb); break;
                case "sources": PackSources(); break;
                case "sound": File.WriteAllText(Out + "sound.txt", "allowed: " + Adb("shell appops get com.roomracer.mrracing") + "\nall that may not play: " + Adb("shell appops query-op PLAY_AUDIO ignore") + "\n" + Adb("shell dumpsys audio") + "\n=====\n" + Adb("shell dumpsys media.audio_flinger")); break;
                case "install": Install(); break;
                case "guests away": Scenario.SendGuestsAway(); break;
                case "guests copy": Scenario.CopyForGuests(); break;
                case "install later": SessionState.SetBool(InstallsLater, true); break;
                case "start": StartApp(); break;
                case "log": ReadLog(); break;
                case "report": Note("headset.txt", "report\n" + Adb("pull /sdcard/Android/data/com.roomracer.mrracing/files/report.txt \"" + Path.GetFullPath("Logs/RoomRacer/report.txt") + "\"")); break;
                case "remove": Remove(); break;
                case "car": MakeCar(); break;
                case "input": ReadInput(); break;
                case "pad": PretendPad(); break;
                case "demo on": Note("headset.txt", "demo on\n" + Adb("shell touch " + Files + "demo.txt")); break;
                case "demo off": Note("headset.txt", "demo off\n" + Adb("shell rm " + Files + "demo.txt")); break;
                case "stop": Note("headset.txt", "stop\n" + Adb("shell am force-stop com.roomracer.mrracing")); break;
                default:
                    if (command.StartsWith("show ") && command.Contains("film"))
                    {
                        StartShow(command.Substring(5));
                        break;
                    }
                    if (HeadsetCamera.Run(command) || Delivery.Run(command)) break;
                    Note("commands.txt", "unknown");
                    return;
            }
            Note("commands.txt", command + " done");
        }

        const string Files = "/sdcard/Android/data/com.roomracer.mrracing/files/";

        static string Tail(string text, int lines) => string.Join("\n", text.Split('\n').Reverse().Take(lines).Reverse());

        // Puts the game in both scenes, with the menu item the user has too.
        static void AddGame()
        {
            foreach (string path in new[] { "Assets/RoomRacer/Scenes/TrackTestRoom.unity", QuestScene })
            {
                Scene scene = EditorSceneManager.OpenScene(path);
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (root.name.StartsWith("Game")) UnityEngine.Object.DestroyImmediate(root);
                EditorSceneManager.SaveScene(scene);
            }
            foreach (string old in new[] { "Prefabs/Game.prefab", "Settings/GameLook.asset", "Settings/Letters.asset", "Settings/Story.asset", "Settings/SoundBook.asset", "Materials/Game" })
                AssetDatabase.DeleteAsset("Assets/RoomRacer/" + old);
            foreach (string path in new[] { "Assets/RoomRacer/Scenes/TrackTestRoom.unity", QuestScene })
            {
                Scene scene = EditorSceneManager.OpenScene(path);
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (root.name == "Game") UnityEngine.Object.DestroyImmediate(root);
                bool ran = EditorApplication.ExecuteMenuItem("Room Racer/Add The Game");
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Note("commands.txt", $"game in {path}: {ran}, roots {string.Join(", ", scene.GetRootGameObjects().Select(root => root.name))}");
            }
        }

        // The menu item Room Racer > Add Hands, in both scenes.
        static void AddHands()
        {
            SaveScenes();
            foreach (string path in new[] { "Assets/RoomRacer/Scenes/TrackTestRoom.unity", QuestScene })
            {
                Scene scene = EditorSceneManager.OpenScene(path);
                bool ran = EditorApplication.ExecuteMenuItem("Room Racer/Add Hands");
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Note("commands.txt", $"hands in {path}: {ran}");
                DescribeScene();
            }
        }

        static void StartShow(string what)
        {
            SaveScenes();
            EditorSceneManager.OpenScene(what.Contains("quest") ? QuestScene : "Assets/RoomRacer/Scenes/TrackTestRoom.unity");
            File.WriteAllText(Out + "show.txt", what);
            Directory.CreateDirectory(Out + "show");
            foreach (string old in Directory.GetFiles(Out + "show")) File.Delete(old);
            Application.runInBackground = true;

            // Nobody asked for music while it plays by itself.
            EditorUtility.audioMasterMute = true;
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void SoundComesBack() => EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) EditorUtility.audioMasterMute = false;
        };

        static void ShootView(string name)
        {
            Camera eye = Camera.main;
            if (eye == null) return;
            var target = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            RenderTexture seen = eye.targetTexture;
            eye.targetTexture = target;
            eye.Render();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = before;
            eye.targetTexture = seen;
            File.WriteAllBytes(Out + "show/" + name + ".png", picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
            target.Release();
            Note("show.log", "picture " + name);
        }

        static void Grab()
        {
            Note("headset.txt", "grab\n" + Adb("shell screencap -p /sdcard/roomracer.png") + Adb("pull /sdcard/roomracer.png \"" + Path.GetFullPath(Out + "headset.png") + "\"") + Adb("shell rm /sdcard/roomracer.png"));
        }

        static void Auto(string what)
        {
            if (what == "off") { Note("headset.txt", "auto off\n" + Adb("shell rm " + Files + "demo.txt")); return; }
            File.WriteAllText(Out + "demo.txt", what);
            Note("headset.txt", "auto " + what + "\n" + Adb("push \"" + Path.GetFullPath(Out + "demo.txt") + "\" " + Files + "demo.txt"));
        }

        // Makes the car of the game again. Both scenes use its prefab, so they get it by themselves. Then it takes pictures.
        static void MakeCar()
        {
            try
            {
                const string Model = "Assets/RoomRacer/Car/Model/Bawandar.fbx";
                // Fresh materials, so new colours in the model arrive.
                foreach (string file in Directory.GetFiles("Assets/RoomRacer/Materials/Car", "Bawandar_*.mat")) AssetDatabase.DeleteAsset(file.Replace('\\', '/'));
                AssetDatabase.ImportAsset(Model, ImportAssetOptions.ForceUpdate);
                Type maker = Type.GetType("RoomRacer.CarMaker, RoomRacer.Editor");
                object made = maker.GetMethod("MakeOwn", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public).Invoke(null, null);
                AssetDatabase.SaveAssets();
                Note("commands.txt", "car made: " + made);
                foreach (UnityEngine.Object one in AssetDatabase.LoadAllAssetsAtPath(Model))
                    if (one is Material inside)
                    {
                        var mine = AssetDatabase.LoadAssetAtPath<Material>($"Assets/RoomRacer/Materials/Car/{inside.name}.mat");
                        Note("commands.txt", $"   {inside.name}: in the model {inside.GetColor("_BaseColor")}, on the car {(mine == null ? "nothing" : mine.GetColor("_BaseColor").ToString())}, {inside.shader.name}");
                    }
                foreach (string path in new[] { "Assets/RoomRacer/Scenes/TrackTestRoom.unity", QuestScene })
                {
                    Scene scene = EditorSceneManager.OpenScene(path);
                    GameObject racer = scene.GetRootGameObjects().FirstOrDefault(root => root.name == "Racer");
                    int broken = 0;
                    foreach (GameObject root in scene.GetRootGameObjects())
                        foreach (MonoBehaviour script in root.GetComponentsInChildren<MonoBehaviour>(true))
                        {
                            if (script == null) { broken++; continue; }
                            SerializedProperty one = new SerializedObject(script).GetIterator();
                            while (one.NextVisible(true))
                                if (one.propertyType == SerializedPropertyType.ObjectReference && one.objectReferenceValue == null && one.objectReferenceInstanceIDValue != 0)
                                {
                                    broken++;
                                    Note("commands.txt", $"lost: {script.GetType().Name}.{one.propertyPath} on {script.name}");
                                }
                        }
                    Renderer[] parts = racer.GetComponentsInChildren<Renderer>(true);
                    Note("commands.txt", $"{path}: {parts.Length} parts, {parts.Sum(part => part.sharedMaterials.Length)} draws, {broken} lost, materials {string.Join(", ", parts.SelectMany(part => part.sharedMaterials).Where(m => m != null).Select(m => m.name).Distinct())}");
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    if (path != QuestScene) ShootCar(racer);
                }
            }
            catch (Exception e) { Note("commands.txt", "FAILED " + e); }
        }

        // The car as it looks in the light of the test room.
        static void ShootCar(GameObject racer)
        {
            Directory.CreateDirectory(Out + "car");
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(PrefabUtility.GetCorrespondingObjectFromSource(racer));
            copy.transform.position = new Vector3(0f, 30f, 0f);
            foreach (Transform part in copy.GetComponentsInChildren<Transform>(true)) part.gameObject.SetActive(true);
            foreach (Transform part in copy.GetComponentsInChildren<Transform>(true)) if (part.name.StartsWith("number_") && part.name != "number_1") part.gameObject.SetActive(false);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, 29.95f, 0f);
            floor.transform.localScale = new Vector3(3f, 0.1f, 3f);
            var eye = new GameObject("Eye", typeof(Camera)).GetComponent<Camera>();
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(0.2f, 0.22f, 0.3f);
            eye.fieldOfView = 30f;
            eye.nearClipPlane = 0.02f;
            var places = new Dictionary<string, Vector3> { { "front", new Vector3(0.62f, 0.38f, 0.78f) }, { "back", new Vector3(-0.55f, 0.45f, -0.8f) }, { "player", new Vector3(0.1f, 1.2f, -1.3f) }, { "side", new Vector3(1.05f, 0.12f, 0f) } };
            foreach (KeyValuePair<string, Vector3> place in places)
            {
                eye.transform.position = copy.transform.position + place.Value;
                eye.transform.LookAt(copy.transform.position + Vector3.up * 0.045f);
                var target = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                eye.targetTexture = target;
                eye.Render();
                RenderTexture before = RenderTexture.active;
                RenderTexture.active = target;
                var picture = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                picture.Apply();
                RenderTexture.active = before;
                eye.targetTexture = null;
                File.WriteAllBytes(Out + "car/" + place.Key + ".png", picture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(picture);
                target.Release();
            }
            UnityEngine.Object.DestroyImmediate(eye.gameObject);
            UnityEngine.Object.DestroyImmediate(floor);
            UnityEngine.Object.DestroyImmediate(copy);
            Note("commands.txt", "car pictures");
        }

        // Which window gets the button presses, and what the headset thinks is connected.
        static void ReadInput()
        {
            File.WriteAllText(Out + "input.txt", Adb("shell dumpsys input"));
            Note("headset.txt", "focus\n" + Adb("shell \"dumpsys window | grep -E 'mCurrentFocus|mFocusedApp'; dumpsys power | grep -E 'mWakefulness=|Display Power'; which uinput; ls /system/usr/keylayout | grep 045e\""));
        }

        // A made-up Xbox controller on the headset, with Android's own test tool. It is gone when the tool ends.
        static void PretendPad()
        {
            string text = File.ReadAllText(Out + "pad.json");
            var start = new System.Diagnostics.ProcessStartInfo(AdbTool(), "shell uinput -")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var process = System.Diagnostics.Process.Start(start))
            {
                var errors = process.StandardError.ReadToEndAsync();
                var output = process.StandardOutput.ReadToEndAsync();
                process.StandardInput.Write(text);
                process.StandardInput.Close();
                process.WaitForExit(60000);
                Note("headset.txt", "pretend controller\n" + output.Result + errors.Result);
            }
        }

        // Meta's own scripts and prefabs of the Interaction SDK in one file, to read how they work.
        static void PackSources()
        {
            string zip = Out + "sources.zip";
            if (File.Exists(zip)) File.Delete(zip);
            int count = 0;
            using (var stream = new FileStream(zip, FileMode.Create))
            using (var archive = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Create))
                foreach (string folder in Directory.GetDirectories("Library/PackageCache", "com.meta.xr.sdk.interaction*"))
                    foreach (string part in new[] { "Runtime", "Editor" })
                        foreach (string file in Directory.GetFiles(folder + "/" + part, "*", SearchOption.AllDirectories))
                        {
                            string kind = Path.GetExtension(file).ToLowerInvariant();
                            if (file.Contains("Sample") || !(kind == ".cs" || kind == ".prefab" || kind == ".meta" || kind == ".mat" || kind == ".shader" || kind == ".cginc" || kind == ".hlsl" || kind == ".asmdef" || kind == ".asset")) continue;
                            if (new FileInfo(file).Length > 2000000) continue;
                            byte[] bytes = File.ReadAllBytes(file);
                            using (Stream entry = archive.CreateEntry(file.Replace('\\', '/').Substring("Library/PackageCache/".Length)).Open()) entry.Write(bytes, 0, bytes.Length);
                            count++;
                        }
            Note("commands.txt", $"{count} files, {new FileInfo(zip).Length} bytes");
        }

        [MenuItem(Menu + "6 Find Headset")]
        static void FindHeadset() => Note("headset.txt", "devices\n" + Adb("devices -l"));

        [MenuItem(Menu + "7 Install On Headset")]
        static void Install()
        {
            if (IsPlayed()) Note("headset.txt", "Somebody plays on the headset, so nothing is installed.");
            else Note("headset.txt", "install\n" + Adb("install -r \"" + Path.GetFullPath("Builds/MR_Racing.apk") + "\""));
        }

        // The headset is at the cable, awake, and allows this computer to talk to it.
        internal static bool IsThere() => Adb("devices").Contains("\tdevice");

        // The game can be open while nobody plays. The headset knows whether it is worn. Where it doesn't say so, the game's own notes tell it.
        internal static bool IsPlayed()
        {
            if (!int.TryParse(Adb("shell pidof com.roomracer.mrracing").Trim(), out int _)) return false;
            string worn = Worn();
            if (worn.Contains("HEADSET_MOUNTED")) return true;
            if (worn.Contains("State:")) return false;
            string last = Adb("shell tail -c 60000 /sdcard/Android/data/com.roomracer.mrracing/files/report.txt");
            int waits = last.LastIndexOf("paused True", StringComparison.Ordinal);
            return waits < 0 || last.IndexOf("paused False", waits, StringComparison.Ordinal) >= 0;
        }

        static string Worn() => Adb("shell \"dumpsys vrpowermanager | grep -E 'State:|proximity state' | head -4\"");

        // Puts the new version on the headset as soon as nobody plays any more.
        const string InstallsLater = "RoomRacer.InstallsLater";
        static double nextInstallTry;

        [InitializeOnLoadMethod]
        static void WatchForQuitting()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            EditorApplication.update += () =>
            {
                if (EditorApplication.timeSinceStartup < nextInstallTry || EditorApplication.isCompiling || !SessionState.GetBool(InstallsLater, false)) return;
                nextInstallTry = EditorApplication.timeSinceStartup + 6.0;
                if (!IsThere() || IsPlayed()) return;
                SessionState.SetBool(InstallsLater, false);
                Install();
            };
        }

        [MenuItem(Menu + "8 Start On Headset")]
        static void StartApp() => Note("headset.txt", "start\n" + Adb("shell am start -n com.roomracer.mrracing/com.unity3d.player.UnityPlayerGameActivity"));

        // Only this game's own lines, not the rest of the headset's log.
        [MenuItem(Menu + "8 Read Game Log")]
        static void ReadLog()
        {
            string id = Adb("shell pidof com.roomracer.mrracing").Trim();
            int number;
            Note("headset.txt", "running as: " + id);
            if (int.TryParse(id, out number)) File.WriteAllText(Path.Combine("Logs/RoomRacer", "applog.txt"), Adb("logcat -d -v time --pid=" + number));
        }

        // Unity's own copy of Android's device tool.
        static string AdbTool()
        {
            string tool = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe");
            return File.Exists(tool) ? tool : Path.Combine(EditorPrefs.GetString("AndroidSdkRoot"), "platform-tools/adb.exe");
        }

        internal static string Adb(string arguments)
        {
            string tool = AdbTool();
            if (!File.Exists(tool)) return "no adb at " + tool;
            using (var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(tool, arguments)
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }))
            {
                var errors = process.StandardError.ReadToEndAsync();
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit(120000);
                return output + errors.Result;
            }
        }

        [MenuItem(Menu + "9 Remove")]
        static void Remove()
        {
            AssetDatabase.DeleteAsset("Assets/RoomRacer/Quest/LiveOccluder.cs");
            // "#Meta" came from opening Meta's Runtime Optimizer by accident.
            Note("commands.txt", "removed #Meta: " + AssetDatabase.DeleteAsset("Assets/#Meta"));
            Note("commands.txt", "removed helper: " + AssetDatabase.DeleteAsset("Assets/RoomRacerSetupCheck"));
        }
    }
}
