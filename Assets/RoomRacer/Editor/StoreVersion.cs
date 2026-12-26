#if ROOMRACER_META_XR && ROOMRACER_MRUK && ROOMRACER_PLATFORM
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Oculus.Platform;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Makes the file for Meta's store. First it says what is still missing, because the store turns a wrong file away, and a
    /// signing key that gets lost can't be replaced. In this version only players who own the game can play it.
    /// </summary>
    static class StoreVersion
    {
        const string Folder = "Builds/Store";

        // The scripts of this version are compiled with this word. MetaStorePass looks for it.
        const string ForStore = "ROOMRACER_STORE";

        [MenuItem("Room Racer/Make The Store Version")]
        static void MakeClicked()
        {
            List<string> missing = Missing();
            if (missing.Count > 0)
            {
                Tell("Before that, please do this:\n\n" + string.Join("\n\n", missing.Select((text, i) => $"{i + 1}. {text}")));
                return;
            }
            string file = Make(out string problem);
            if (file == null)
            {
                Tell(problem);
                return;
            }
            EditorUtility.RevealInFinder(file);
            Tell($"{Path.GetFileName(file)} is ready.\n\n1. Open Meta's Developer Dashboard in the browser and choose your app. Then go to Distribution > Release Channels > ALPHA > Upload new build.\n\n"
                + "2. Delete the version for trying out from your headset. It has another key, so the one from Meta can't replace it.\n\n3. Install the new one from Meta on the headset and play it once.");
        }

        /// <summary>What nobody but the owner of the game can do. Empty when everything is there.</summary>
        public static List<string> Missing()
        {
            var missing = new List<string>();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) missing.Add("Open File > Build Profiles, choose Meta Quest or Android, and click Switch Platform.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(QuestScene.Path) == null) missing.Add("Click Room Racer > Open Quest Scene. The game needs this scene.");
            if (string.IsNullOrEmpty(PlatformSettings.MobileAppID)) missing.Add("Write the number of your app into Meta > Platform > Edit Settings. Meta's dashboard shows it under Development > API.");
            if (PlayerSettings.companyName == "" || PlayerSettings.companyName == "DefaultCompany") missing.Add("Write your name or your company into Project Settings > Player > Company Name.");
            string package = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if (package.ToLowerInvariant().Contains("defaultcompany") || package.ToLowerInvariant().Contains("unity")) missing.Add("Choose a package name in Project Settings > Player > Identification, like com.yourname.yourgame. It can never be changed after the first upload.");

            if (!PlayerSettings.Android.useCustomKeystore || PlayerSettings.Android.keystoreName == "")
            {
                missing.Add("Make your own signing key: Project Settings > Player > Publishing Settings > Keystore Manager > Keystore > Create New. Keep a copy of the file and of "
                    + "both passwords in a safe place. Without them you can never publish an update.");
            }
            else if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName))
                missing.Add("Choose your signing key and type its two passwords in Project Settings > Player > Publishing Settings. Unity forgets them when it closes.");
            return missing;
        }

        /// <summary>Builds it. Gives the path of the file, or null and what went wrong.</summary>
        public static string Make(out string problem)
        {
            // The store takes every number only once.
            int number = Mathf.Max(PlayerSettings.Android.bundleVersionCode, 1);
            while (File.Exists(PathFor(number))) number++;
            PlayerSettings.Android.bundleVersionCode = number;
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            QuestProject.SendNoReports();
            AssetDatabase.SaveAssets();

            Directory.CreateDirectory(Folder);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { QuestScene.Path }, locationPathName = PathFor(number), target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android,
                extraScriptingDefines = new[] { ForStore },
            });
            problem = report.summary.result == BuildResult.Succeeded ? "" : "That didn't work. The first red line in the console says why.";
            return problem == "" ? Path.GetFullPath(PathFor(number)) : null;
        }

        static string PathFor(int number) => $"{Folder}/{PlayerSettings.productName.Replace(' ', '_')}_{PlayerSettings.bundleVersion}_{number}.apk";

        static void Tell(string text) => EditorUtility.DisplayDialog("The store version", text, "OK");
    }
}
#endif
