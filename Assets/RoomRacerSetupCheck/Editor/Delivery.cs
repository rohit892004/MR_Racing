// Temporary. Written by Claude, goes away with the Setup Check folder.
// Unpacks new files into the project, adds Unity packages and says what is installed here.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace RoomRacer.SetupCheck
{
    [InitializeOnLoad]
    static class Delivery
    {
        const string Out = "Logs/RoomRacer/";

        static readonly string[] Wanted =
        {
            "com.unity.netcode.gameobjects", "com.unity.transport", "com.unity.services.multiplayer", "com.unity.multiplayer.playmode",
            "com.unity.multiplayer.tools", "com.unity.dedicated-server", "com.unity.netcode",
        };

        static Delivery() => EditorApplication.update += StayAwake;

        static void Note(string file, string text) => File.AppendAllText(Out + file, $"{DateTime.Now:HH:mm:ss} {text}\n");

        public static bool ChangesFiles(string command) => command.StartsWith("unpack") || command.StartsWith("add ");

        public static bool Run(string command)
        {
            string[] words = command.Split(' ');
            switch (words[0])
            {
                case "unpack": Unpack(); return true;
                case "versions": Versions(words.Length > 1 ? words.Skip(1) : Wanted); return true;
                case "add": Add(words.Skip(1).ToArray()); return true;
                case "refs": PackRefs(words.Skip(1).ToArray()); return true;
                case "machine": Machine(); return true;
                case "scenario": Scenario.Run(words[1]); return true;
                case "menu":
                    // Only my own menu.
                    bool found = UnityEditor.EditorApplication.ExecuteMenuItem("Room Racer/" + command.Substring(5));
                    File.AppendAllText("Logs/RoomRacer/commands.txt", $"{System.DateTime.Now:HH:mm:ss} {command}: {found}\n");
                    return true;
                case "target":
                    UnityEditor.EditorUserBuildSettings.SwitchActiveBuildTarget(UnityEditor.BuildTargetGroup.Android, UnityEditor.BuildTarget.Android);
                    return true;
                case "server":
                    // The menu items under Room Racer > Server.
                    Scenario.StopLeftOvers();
                    string told = "FAILED, the console tells why";
                    UnityEngine.Application.LogCallback listen = (text, trace, type) => { if (text.StartsWith("Server for ")) told = text; };
                    UnityEngine.Application.logMessageReceived += listen;
                    try { EditorApplication.ExecuteMenuItem("Room Racer/Server/" + command.Substring(7)); }
                    finally { UnityEngine.Application.logMessageReceived -= listen; }
                    Note("commands.txt", $"{command}: {told}");
                    return true;
                case "awake":
                    File.WriteAllText(Out + "awake.txt", DateTime.UtcNow.AddMinutes(int.Parse(words[1])).Ticks.ToString());
                    return true;
                default: return false;
            }
        }

        // ---- New files. The zip has a list with what each file looked like when it was sent last. A file that somebody
        // changed here since then is left alone, and the new one is put beside the logs.
        static void Unpack()
        {
            string root = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/') + "/";
            int written = 0, same = 0, kept = 0, gone = 0;
            using (var archive = ZipFile.OpenRead(Out + "delivery.zip"))
            {
                string list;
                using (var reader = new StreamReader(archive.GetEntry("list.txt").Open())) list = reader.ReadToEnd();
                foreach (string line in list.Split('\n'))
                {
                    string[] part = line.Trim().Split('|');
                    if (part.Length != 3) continue;
                    string path = Path.GetFullPath(part[0]).Replace('\\', '/');
                    if (!path.StartsWith(root + "Assets/RoomRacer")) { Note("unpack.txt", "not allowed: " + part[0]); continue; }
                    string here = File.Exists(path) ? Hash(File.ReadAllBytes(path)) : "-";
                    if (part[2] == "gone")
                    {
                        if (here == "-") continue;
                        if (here != part[1]) { Note("unpack.txt", "changed here, not removed: " + part[0]); kept++; continue; }
                        AssetDatabase.DeleteAsset(part[0]);
                        gone++;
                        continue;
                    }
                    if (here == part[2] || here != "-" && path.EndsWith(".meta")) { same++; continue; }
                    byte[] bytes;
                    using (Stream stream = archive.GetEntry(part[0]).Open())
                    using (var memory = new MemoryStream()) { stream.CopyTo(memory); bytes = memory.ToArray(); }
                    if (here != "-" && part[1] != "*" && here != part[1])
                    {
                        string beside = Out + "kept/" + part[0];
                        Directory.CreateDirectory(Path.GetDirectoryName(beside));
                        File.WriteAllBytes(beside, bytes);
                        Note("unpack.txt", "changed here, left alone: " + part[0]);
                        kept++;
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path, bytes);
                    written++;
                }
            }
            Note("unpack.txt", $"{written} written, {same} were the same, {kept} left alone, {gone} removed");
            AssetDatabase.Refresh();
        }

        static string Hash(byte[] bytes)
        {
            using (MD5 md5 = MD5.Create()) return BitConverter.ToString(md5.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        // ---- Unity packages.
        static void Versions(IEnumerable<string> names)
        {
            var waiting = names.Select(name => Client.Search(name)).ToList();
            EditorApplication.CallbackFunction look = null;
            look = () =>
            {
                foreach (SearchRequest request in waiting.Where(one => one.IsCompleted).ToList())
                {
                    waiting.Remove(request);
                    if (request.Status != StatusCode.Success) { Note("packages.txt", $"{request.PackageIdOrName}: {request.Error?.message}"); continue; }
                    foreach (var found in request.Result)
                        Note("packages.txt", $"{found.name}: recommended {found.versions.recommended}, newest that fits {found.versions.latestCompatible}, fits {string.Join(" ", found.versions.compatible.Reverse().Take(8))}, needs {string.Join(" ", found.dependencies.Select(d => d.name + "@" + d.version))}");
                }
                if (waiting.Count > 0) return;
                EditorApplication.update -= look;
                Note("packages.txt", "looked");
            };
            EditorApplication.update += look;
        }

        static void Add(string[] ids)
        {
            AddAndRemoveRequest request = Client.AddAndRemove(ids.Where(id => !id.StartsWith("-")).ToArray(), ids.Where(id => id.StartsWith("-")).Select(id => id.Substring(1)).ToArray());
            EditorApplication.CallbackFunction look = null;
            look = () =>
            {
                if (!request.IsCompleted) return;
                EditorApplication.update -= look;
                Note("packages.txt", request.Status == StatusCode.Success ? "added " + string.Join(" ", ids) : "FAILED " + request.Error?.message);
            };
            EditorApplication.update += look;
        }

        // Compiled files and sources of some packages, to check new code against them.
        static void PackRefs(string[] names)
        {
            string zip = Out + "refs.zip";
            if (File.Exists(zip)) File.Delete(zip);
            int count = 0;
            using (var stream = new FileStream(zip, FileMode.Create))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                void Put(string file, string name)
                {
                    byte[] bytes = File.ReadAllBytes(file);
                    using (Stream entry = archive.CreateEntry(name).Open()) entry.Write(bytes, 0, bytes.Length);
                    count++;
                }
                foreach (string file in Directory.GetFiles("Library/ScriptAssemblies", "*.dll"))
                    if (names.Any(name => Path.GetFileName(file).StartsWith(name, StringComparison.OrdinalIgnoreCase))) Put(file, "dll/" + Path.GetFileName(file));
                foreach (string folder in Directory.GetDirectories("Library/PackageCache"))
                {
                    string package = Path.GetFileName(folder);
                    if (!names.Any(name => package.StartsWith(name + "@", StringComparison.OrdinalIgnoreCase))) continue;
                    foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                    {
                        string kind = Path.GetExtension(file).ToLowerInvariant();
                        if (!(kind == ".cs" || kind == ".asmdef" || kind == ".json" || kind == ".md" || kind == ".prefab" || kind == ".xml") || new FileInfo(file).Length > 1500000) continue;
                        Put(file, "src/" + file.Replace('\\', '/').Substring("Library/PackageCache/".Length));
                    }
                }
            }
            Note("commands.txt", $"refs: {count} files, {new FileInfo(zip).Length} bytes");
        }

        // What this computer can build and whether the project is linked to Unity's cloud. No names, no accounts.
        static void Machine()
        {
            var text = new StringBuilder();
            text.AppendLine($"unity {Application.unityVersion} at {EditorApplication.applicationPath}");
            text.AppendLine($"{SystemInfo.operatingSystem}, {SystemInfo.processorCount} threads, {SystemInfo.systemMemorySize} MB, {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsMemorySize} MB, battery {SystemInfo.batteryStatus} {SystemInfo.batteryLevel}");
            string engines = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines");
            foreach (string folder in Directory.GetDirectories(engines))
            {
                string variations = Path.Combine(folder, "Variations");
                text.AppendLine($"  {Path.GetFileName(folder)}: {(Directory.Exists(variations) ? string.Join(" ", Directory.GetDirectories(variations).Select(Path.GetFileName)) : "")}");
            }
            text.AppendLine($"cloud project linked: {!string.IsNullOrEmpty(CloudProjectSettings.projectId)}, organisation: {!string.IsNullOrEmpty(CloudProjectSettings.organizationId)}, signed in: {!string.IsNullOrEmpty(CloudProjectSettings.userId)}");
            text.AppendLine($"free disk: {new DriveInfo(Path.GetPathRoot(Path.GetFullPath("."))).AvailableFreeSpace / 1000000000} GB");
            text.AppendLine($"version {PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode}), company '{PlayerSettings.companyName}', product '{PlayerSettings.productName}', min {PlayerSettings.Android.minSdkVersion}, target {PlayerSettings.Android.targetSdkVersion}, own keystore {PlayerSettings.Android.useCustomKeystore}");
            File.WriteAllText(Out + "machine.txt", text.ToString());
        }

        // ---- A long build or test shouldn't end because the laptop goes to sleep. This only resets Windows' idle clock while
        // Unity runs and the time in awake.txt isn't over. It changes no setting.
        [DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint flags);

        static double nextWake;

        static void StayAwake()
        {
            if (EditorApplication.timeSinceStartup < nextWake) return;
            nextWake = EditorApplication.timeSinceStartup + 20.0;
            if (!File.Exists(Out + "awake.txt") || !long.TryParse(File.ReadAllText(Out + "awake.txt"), out long until)) return;
            if (DateTime.UtcNow.Ticks > until) { File.Delete(Out + "awake.txt"); return; }
            const uint systemRequired = 1;
            SetThreadExecutionState(systemRequired);
        }
    }
}
