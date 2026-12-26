using System.IO;
using UnityEditor.Android;

namespace RoomRacer
{
    /// <summary>
    /// Meta's SDK brings some of its libraries twice, also for old headsets with 32 bits. Quest 3 can't use those, and Meta's store
    /// complains about them. So they stay out of the file.
    /// </summary>
    sealed class NoOldLibraries : IPostGenerateGradleAndroidProject
    {
        const string Pattern = "ignoreAssetsPattern = \"";
        const string Old = "!armeabi-v7a:";

        public int callbackOrder => 1000;

        // The app itself puts everything together, in the folder beside the one that Unity gives.
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "../launcher/build.gradle");
            if (!File.Exists(file)) return;
            string before = File.ReadAllText(file);
            if (before.Contains(Old) || !before.Contains(Pattern)) return;
            File.WriteAllText(file, before.Replace(Pattern, Pattern + Old));
        }
    }
}
