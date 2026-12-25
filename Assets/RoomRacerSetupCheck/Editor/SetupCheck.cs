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

        static void Note(string file, string text) => File.AppendAllText(Out + file, $"{DateTime.Now:HH:mm:ss} {text}\n");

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
                EditorSceneManager.SaveOpenScenes();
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
                testingUntil = 0.0;
                Note("tests.txt", $"finished: {result.PassCount} passed, {result.FailCount} failed, {result.SkipCount} skipped");
            }
        }

        [MenuItem(Menu + "4 Play")]
        static void Play()
        {
            EditorSceneManager.SaveOpenScenes();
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

        [MenuItem(Menu + "5 Build APK")]
        static void Build()
        {
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Builds");
            Note("build.txt", "started");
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
        }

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
            if (command == "wait" && EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (all.Length > 1) File.WriteAllLines(CommandFile, all.Skip(1));
            else File.Delete(CommandFile);
            if (command == "") return;
            Note("commands.txt", command + " starts");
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
                case "show hold quest": case "show story": case "show story again": case "show story quest": case "show free": case "show forget": case "show together": case "show together host": case "show together bad": case "show together quest": case "show together relay": case "show pads": case "show road": StartShow(command.Substring(5)); break;
                case "tests": Tests(); break;
                case "wait": break;
                case "build": Build(); break;
                case "build only": justBuild = true; try { Build(); } finally { justBuild = false; } break;
                case "devices": FindHeadset(); break;
                case "network": NetworkCheck.Run(Adb); break;
                case "sources": PackSources(); break;
                case "sound": File.WriteAllText(Out + "sound.txt", "allowed: " + Adb("shell appops get com.roomracer.mrracing") + "\nall that may not play: " + Adb("shell appops query-op PLAY_AUDIO ignore") + "\n" + Adb("shell dumpsys audio") + "\n=====\n" + Adb("shell dumpsys media.audio_flinger")); break;
                case "install": Install(); break;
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
                    if (Delivery.Run(command)) break;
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
            EditorSceneManager.SaveOpenScenes();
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
            EditorSceneManager.SaveOpenScenes();
            EditorSceneManager.OpenScene(what.Contains("quest") ? QuestScene : "Assets/RoomRacer/Scenes/TrackTestRoom.unity");
            File.WriteAllText(Out + "show.txt", what);
            Directory.CreateDirectory(Out + "show");
            foreach (string old in Directory.GetFiles(Out + "show")) File.Delete(old);
            Application.runInBackground = true;
            EditorApplication.EnterPlaymode();
        }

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

        // Makes the toy car again and puts it in both scenes.
        static void MakeCar()
        {
            try
            {
                Type maker = Type.GetType("RoomRacer.CarMaker, RoomRacer.Editor");
                var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/delorean_alpha5_L0/delorean_alpha5_L0.fbx");
                maker.GetMethod("MakeFrom", flags).Invoke(null, new object[] { model });
                foreach (string path in new[] { QuestScene, "Assets/RoomRacer/Scenes/TrackTestRoom.unity" })
                {
                    Scene scene = EditorSceneManager.OpenScene(path);
                    foreach (GameObject root in scene.GetRootGameObjects())
                        if (root.name == "Racer") UnityEngine.Object.DestroyImmediate(root);
                    maker.GetMethod("AddToScene", flags).Invoke(null, null);
                    EditorSceneManager.SaveScene(scene);
                    DescribeScene();
                }
                Note("commands.txt", "car made");
            }
            catch (Exception e) { Note("commands.txt", "FAILED " + e); }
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
            string running = Adb("shell pidof com.roomracer.mrracing").Trim();
            if (int.TryParse(running, out int _)) Note("headset.txt", "The game is open on the headset, so nothing is installed.");
            else Note("headset.txt", "install\n" + Adb("install -r \"" + Path.GetFullPath("Builds/MR_Racing.apk") + "\""));
        }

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
                if (int.TryParse(Adb("shell pidof com.roomracer.mrracing").Trim(), out int _)) return;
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

        static string Adb(string arguments)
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
