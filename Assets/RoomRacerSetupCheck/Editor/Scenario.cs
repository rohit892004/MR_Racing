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
        static string program;

        public static void Run(string file)
        {
            Stop();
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
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            Note($"{file}: {steps.Count} steps with {program}");
        }

        static void Note(string text) => File.AppendAllText(Out + "net.txt", $"{DateTime.Now:HH:mm:ss} {text}\n");

        static void Tick()
        {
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
            Note("packed");
        }
    }
}
