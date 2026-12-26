using System;
using System.IO;
using UnityEditor;

namespace RoomRacer.SetupCheck
{
    /// Takes photos and films of the game over the cable, for the store page. Only while somebody plays it.
    /// They show the player's room, so everything stays on the headset until "photos" fetches it, and only this game's files are fetched.
    static class HeadsetCamera
    {
        public const string Fetched = "Store/FromHeadset";
        const string RoundsLeft = "RoomRacer.HeadsetCamera.RoundsLeft";
        const string Step = "RoomRacer.HeadsetCamera.Step";
        const string PhotosLeft = "RoomRacer.HeadsetCamera.PhotosLeft";
        const double FilmSeconds = 40.0;
        static double next, filmEnds;

        /// Runs a command that starts with "camera". One round is two photos and a film.
        public static bool Run(string command)
        {
            switch (command)
            {
                case "camera photo": Note("photo: " + TakePhoto()); return true;
                case "camera film": Film(true); return true;
                case "camera film ends": Film(false); return true;
                case "camera rests":
                    SessionState.SetInt(RoundsLeft, 0);
                    SessionState.SetInt(Step, 0);
                    Film(false);
                    return true;
            }
            if (command.StartsWith("camera photos ") && int.TryParse(command.Substring(14), out int photos))
            {
                SessionState.SetInt(PhotosLeft, photos);
                Note($"takes up to {photos} photos while a race is on");
                return true;
            }
            if (command.StartsWith("photos forget "))
            {
                Forget(command.Substring(14).Split(' '));
                return true;
            }
            if (!command.StartsWith("camera rounds ") || !int.TryParse(command.Substring(14), out int rounds)) return false;
            SessionState.SetInt(Step, 0);
            SessionState.SetInt(RoundsLeft, rounds);
            return true;
        }

        [InitializeOnLoadMethod]
        static void Watch()
        {
            if (!AssetDatabase.IsAssetImportWorkerProcess()) EditorApplication.update += Go;
        }

        static void Go()
        {
            int left = SessionState.GetInt(RoundsLeft, 0);
            double now = EditorApplication.timeSinceStartup;
            int photos = SessionState.GetInt(PhotosLeft, 0);
            if (photos > 0 && now >= next && !EditorApplication.isCompiling)
            {
                next = now + 1.0;
                if (!RobotsRace() || !SetupCheck.IsThere() || !SetupCheck.IsPlayed()) return;
                next = now + 3.0;
                TakePhoto();
                SessionState.SetInt(PhotosLeft, photos - 1);
                Note($"photo in the race, {photos - 1} left");
                return;
            }
            if (left <= 0 || now < next || EditorApplication.isCompiling) return;
            int step = SessionState.GetInt(Step, 0);
            bool isPlayed = SetupCheck.IsThere() && SetupCheck.IsPlayed();
            next = now + 3.0;
            if (step < 2)
            {
                if (!isPlayed) return;
                Note($"photo, {left} rounds left: " + TakePhoto());
                SessionState.SetInt(Step, step + 1);
            }
            else if (step == 2)
            {
                if (!isPlayed) return;
                Film(true);
                filmEnds = now + FilmSeconds;
                SessionState.SetInt(Step, 3);
            }
            else if (!isPlayed || now >= filmEnds)
            {
                Film(false);
                SessionState.SetInt(Step, 0);
                SessionState.SetInt(RoundsLeft, left - 1);
                if (left == 1) Note("the camera is done");
            }
        }

        // The robot players write down every tenth of a second what goes on in the room. So there are only photos of races, none of anything else.
        static long notesLength;
        static double notesGrewAt;

        static bool RobotsRace()
        {
            const string Notes = "Logs/RoomRacer/guests/g3.notes";
            try
            {
                using (var stream = new FileStream(Notes, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    // Old notes say nothing about now.
                    double now = EditorApplication.timeSinceStartup;
                    if (stream.Length != notesLength)
                    {
                        notesLength = stream.Length;
                        notesGrewAt = now;
                    }
                    if (now - notesGrewAt > 12.0) return false;
                    stream.Seek(-Math.Min(700L, stream.Length), SeekOrigin.End);
                    string[] lines = new StreamReader(stream).ReadToEnd().Split('\n');
                    string last = lines.Length > 1 ? lines[lines.Length - 2] : "";
                    return last.Contains("InRoom Racing") || last.Contains("InRoom CountDown");
                }
            }
            catch (IOException)
            {
                return false;
            }
        }

        static string TakePhoto() =>
            SetupCheck.Adb("shell am startservice -n com.oculus.metacam/.capture.CaptureService -a TAKE_SCREENSHOT --ei screenshot_width 2560 --ei screenshot_height 1440").Trim();

        // Afterwards the headset's own values come back. A restart of the headset forgets them as well.
        static void Film(bool isOn)
        {
            string said = "";
            if (isOn)
                said += SetupCheck.Adb("shell \"setprop debug.oculus.capture.width 2560; setprop debug.oculus.capture.height 1440; setprop debug.oculus.capture.bitrate 25000000; setprop debug.oculus.enableVideoCapture 1\"");
            else
                said += SetupCheck.Adb("shell \"setprop debug.oculus.enableVideoCapture 0; sleep 1; setprop debug.oculus.capture.width 1024; setprop debug.oculus.capture.height 1024; setprop debug.oculus.capture.bitrate 5000000\"");
            Note($"film {(isOn ? "starts" : "ends")} {said.Trim()}");
        }

        public static void Fetch()
        {
            Directory.CreateDirectory(Fetched);
            foreach (string folder in new[] { "/sdcard/Oculus/Screenshots/", "/sdcard/Oculus/VideoShots/" })
                foreach (string line in SetupCheck.Adb($"shell \"ls {folder} | grep com.roomracer.mrracing\"").Split('\n'))
                {
                    string name = line.Trim();
                    if (name.Length == 0 || name.Contains(" ") || File.Exists(Path.Combine(Fetched, name))) continue;
                    Note(SetupCheck.Adb($"pull \"{folder}{name}\" \"{Path.GetFullPath(Path.Combine(Fetched, name))}\"").Trim());
                }
            Note($"{Directory.GetFiles(Fetched).Length} files in {Fetched}");
        }

        /// Takes photos away again, here and on the headset, by their time (such as 20261226-140633). Somebody may be in them who never asked for it.
        static void Forget(string[] times)
        {
            foreach (string time in times)
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(time, "^[0-9]{8}-[0-9]{6}$")) continue;
                string name = $"com.roomracer.mrracing-{time}.jpg", here = Path.Combine(Fetched, name);
                if (File.Exists(here)) File.Delete(here);
                string said = SetupCheck.Adb($"shell rm \"/sdcard/Oculus/Screenshots/{name}\"").Trim();
                Note($"{name} is gone here: {!File.Exists(here)}, on the headset: {(said.Length == 0 ? "yes" : said)}");
            }
        }

        static void Note(string what) => SetupCheck.Note("headset.txt", "camera: " + what);
    }
}
