// Temporary. Written by Claude, goes away with the Setup Check folder.
// Starts and stops the server program and robot players by a list with times, and packs what they wrote down.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;

namespace RoomRacer.SetupCheck
{
    static class Scenario
    {
        const string Out = "Logs/RoomRacer/";

        static readonly Dictionary<string, Process> running = new Dictionary<string, Process>();
        static List<(double at, string[] words)> steps;
        static double start;
        static string program, scenario = "none";

        public static void Run(string file)
        {
            Stop();
            scenario = Path.GetFileNameWithoutExtension(file);
            string folder = Path.GetFullPath(Out + "net").Replace('\\', '/');
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            steps = new List<(double, string[])>();
            foreach (string line in File.ReadAllLines(Out + file).Select(one => one.Trim().Replace("{net}", folder)))
            {
                if (line == "" || line.StartsWith("#")) continue;
                string[] words = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (words[0] == "program") program = Path.GetFullPath(words[1]);
                else steps.Add((double.Parse(words[0], System.Globalization.CultureInfo.InvariantCulture), words.Skip(1).ToArray()));
            }
            steps = steps.OrderBy(step => step.at).ToList();
            start = EditorApplication.timeSinceStartup;
            nextMeasure = 20.0;
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            Note($"{file}: {steps.Count} steps with {program}");
        }

        static void Note(string text) => File.AppendAllText(Out + "net.txt", $"{DateTime.Now:HH:mm:ss} {text}\n");

        // For long tests: does a program need more and more memory? Once a minute.
        static double nextMeasure;

        static void Measure()
        {
            double now = EditorApplication.timeSinceStartup - start;
            if (now < nextMeasure) return;
            nextMeasure = now + 60.0;
            string line = $"{now:0}";
            foreach (KeyValuePair<string, Process> one in running)
            {
                try
                {
                    one.Value.Refresh();
                    if (!one.Value.HasExited) line += $" {one.Key}:{one.Value.PrivateMemorySize64 / 1000000}MB:{one.Value.TotalProcessorTime.TotalSeconds:0}s";
                }
                catch (Exception)
                {
                    // It ended in this moment.
                }
            }
            File.AppendAllText(Out + "net/memory.txt", line + "\n");
        }

        static void Tick()
        {
            Measure();
            while (steps != null && steps.Count > 0 && EditorApplication.timeSinceStartup - start >= steps[0].at)
            {
                string[] words = steps[0].words;
                steps.RemoveAt(0);
                switch (words[0])
                {
                    case "run":
                        string log = Path.GetFullPath(Out + "net/" + words[1] + ".log");
                        running[words[1]] = Process.Start(new ProcessStartInfo
                        {
                            FileName = program, Arguments = $"-batchmode -nographics -logFile \"{log}\" " + string.Join(" ", words.Skip(2)), UseShellExecute = false, CreateNoWindow = true,
                        });
                        Note($"{EditorApplication.timeSinceStartup - start:0.0} run {words[1]}");
                        break;
                    case "guest":
                        Directory.CreateDirectory(Out + "guests");
                        Process guest = Process.Start(new ProcessStartInfo
                        {
                            FileName = program, Arguments = $"-batchmode -nographics -logFile \"{Path.GetFullPath(Out + "guests/" + words[1] + ".log")}\" " + string.Join(" ", words.Skip(2)),
                            UseShellExecute = false, CreateNoWindow = true,
                        });
                        SessionState.SetString(Guests, SessionState.GetString(Guests, "") + " " + guest.Id);
                        Note($"{EditorApplication.timeSinceStartup - start:0.0} guest {words[1]}");
                        break;
                    case "kill":
                        Kill(words[1]);
                        Note($"{EditorApplication.timeSinceStartup - start:0.0} kill {words[1]}");
                        break;
                    case "end":
                        Stop();
                        Pack();
                        return;
                }
            }
        }

        public static bool IsRunning => steps != null && steps.Count > 0;

        // Robot players that visit the headset. They go on while Unity compiles or builds, and end by themselves.
        const string Guests = "RoomRacer.Guests";

        // They get their own copy of the program, so a new one can be built while they play.
        public static void CopyForGuests()
        {
            SendGuestsAway();
            string from = Path.GetFullPath("Builds/Server/Windows"), to = Path.GetFullPath("Builds/Server/Guests");
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string copy = to + file.Substring(from.Length);
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                File.Copy(file, copy, true);
            }
            Note("the guests have the newest program");
        }

        public static void SendGuestsAway()
        {
            foreach (string id in SessionState.GetString(Guests, "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    Process one = Process.GetProcessById(int.Parse(id));
                    if (one.ProcessName != "RoomRacerServer") continue;
                    one.Kill();
                    one.WaitForExit(3000);
                    Note($"guest {id} went away");
                }
                catch (Exception)
                {
                    // It ended by itself.
                }
            }
            SessionState.SetString(Guests, "");
        }

        // Robots and servers from this project's own folder that are still there, for example after Unity was closed. Nobody
        // else starts these.
        public static void StopLeftOvers()
        {
            // Robots that visit the headset play from a copy in another folder, and may go on.
            string home = Path.GetFullPath("Builds/Server/Windows").Replace('/', '\\').TrimEnd('\\') + "\\";
            bool any = false;
            foreach (Process one in Process.GetProcessesByName("RoomRacerServer"))
            {
                any = true;
                try
                {
                    string place = one.MainModule.FileName.Replace('/', '\\');
                    if (!place.StartsWith(home, StringComparison.OrdinalIgnoreCase)) continue;
                    one.Kill();
                    one.WaitForExit(5000);
                    Note($"left over {one.Id} went away");
                }
                catch (Exception e)
                {
                    Note($"left over {one.Id}: {e.Message}");
                }
            }

            // Windows lets go of the files a moment later.
            if (any) System.Threading.Thread.Sleep(2500);
        }

        // Only programs that were started here.
        static void Kill(string name)
        {
            if (!running.TryGetValue(name, out Process one)) return;
            running.Remove(name);
            try
            {
                if (!one.HasExited) one.Kill();
                one.WaitForExit(3000);
            }
            catch (Exception)
            {
                // It ended by itself in the meantime.
            }
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            foreach (KeyValuePair<string, Process> one in running.ToList())
            {
                try
                {
                    if (!one.Value.HasExited) Note($"{one.Key}: {one.Value.WorkingSet64 / 1000000} MB, {one.Value.TotalProcessorTime.TotalSeconds:0.0} s of processor");
                    else Note($"{one.Key}: ended with {one.Value.ExitCode}");
                }
                catch (Exception)
                {
                }
                Kill(one.Key);
            }
            running.Clear();
            steps = null;
        }

        static void Pack()
        {
            string zip = Out + "net.zip";
            if (File.Exists(zip)) File.Delete(zip);
            using (var stream = new FileStream(zip, FileMode.Create))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
                foreach (string file in Directory.GetFiles(Out + "net"))
                    using (Stream entry = archive.CreateEntry(Path.GetFileName(file)).Open())
                    {
                        // The game itself may still write its notes.
                        using (var source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) source.CopyTo(entry);
                    }
            // Kept by name, so several runs can follow each other.
            string kept = Out + "runs/" + scenario;
            if (Directory.Exists(kept)) Directory.Delete(kept, true);
            Directory.CreateDirectory(Out + "runs");
            File.Copy(zip, Out + "runs/" + scenario + ".zip", true);
            Note("packed");
        }
    }
}
