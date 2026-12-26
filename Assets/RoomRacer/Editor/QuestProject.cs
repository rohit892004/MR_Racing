#if ROOMRACER_META_XR
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>Switches on what the game needs from the headset. OVRManager's Inspector shows the same switches.</summary>
    static class QuestProject
    {
        public static void Prepare()
        {
            OVRProjectConfig config = OVRProjectConfig.CachedProjectConfig;
            config.insightPassthroughSupport = OVRProjectConfig.FeatureSupport.Required;
            config.sceneSupport = OVRProjectConfig.FeatureSupport.Required;
            config.anchorSupport = OVRProjectConfig.AnchorSupport.Enabled;

            // The player keeps seeing the room while the app loads, instead of a black screen with a logo.
            config.systemLoadingScreenBackground = OVRProjectConfig.SystemLoadingScreenBackground.ContextualPassthrough;
            PlayerSettings.SplashScreen.show = false;

            Save(config);
            UsePictures();
            SendNoReports();
        }

        /// <summary>
        /// The game tells its players that it sends nothing while they play alone. Unity would send its own reports from
        /// it, about crashes and the headset, unless the project says no. Older versions of Unity don't have these switches.
        /// </summary>
        public static void SendNoReports()
        {
            Assembly editor = typeof(PlayerSettings).Assembly;
            bool wereOn = SwitchOff(editor.GetType("UnityEditor.EngineDiagnostics.EngineDiagnosticsSettings"), "enabled") | SwitchOff(typeof(PlayerSettings), "submitAnalytics");
            if (wereOn) Debug.Log("The game doesn't send reports to Unity any more. It tells its players so in Settings > Privacy.");
        }

        static bool SwitchOff(System.Type settings, string name)
        {
            PropertyInfo one = settings?.GetProperty(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (one == null || !one.CanWrite || !Equals(one.GetValue(null), true)) return false;
            one.SetValue(null, false);
            return true;
        }

        /// <summary>
        /// Lets the player put the Quest controllers down and hold an Xbox controller. Without this the headset asks
        /// for the Quest controllers back.
        /// </summary>
        public static void AllowEmptyHands()
        {
            OVRProjectConfig config = OVRProjectConfig.CachedProjectConfig;
            if (config.handTrackingSupport != OVRProjectConfig.HandTrackingSupport.ControllersOnly) return;
            config.handTrackingSupport = OVRProjectConfig.HandTrackingSupport.ControllersAndHands;
            Save(config);
        }

        /// <summary>Unity plays at 24 kHz on the headset when nobody chose a rate. That sounds dull. Meta advises 48.</summary>
        public static void UseClearSound()
        {
            Object[] settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset");
            if (settings.Length == 0) return;
            var audio = new SerializedObject(settings[0]);
            SerializedProperty rate = audio.FindProperty("m_SampleRate");
            if (rate == null || rate.intValue != 0) return;
            rate.intValue = 48000;
            audio.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// The picture of the game in the app library, and the one while it loads. A project that has its own ones keeps them.
        /// </summary>
        public static void UsePictures()
        {
            Texture2D[] icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            Texture2D icon = Picture("Icon"), logo = Picture("Logo");
            if (icon != null && (icons.Length == 0 || icons[0] == null))
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                Debug.Log("The game has its icon now.");
            }

            OVRProjectConfig config = OVRProjectConfig.CachedProjectConfig;
            if (config.systemSplashScreen != null || logo == null) return;
            Debug.Log("The game has its logo for the start now.");
            config.systemSplashScreen = logo;
            config.systemSplashScreenType = OVRProjectConfig.SystemSplashScreenType.Mono;
            Save(config);
        }

        static Texture2D Picture(string name)
        {
            string path = $"{TrackAssets.Root}/Pictures/{name}.png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            // A project can have its own usual settings for new pictures, so nothing is left to them. In one they all became skies.
            if (AssetImporter.GetAtPath(path) is TextureImporter importer
                && (importer.textureShape != TextureImporterShape.Texture2D || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.mipmapEnabled))
            {
                importer.textureType = TextureImporterType.Default;
                importer.textureShape = TextureImporterShape.Texture2D;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (picture == null) Debug.LogWarning($"{path} can't be used as a picture. Importer: {AssetImporter.GetAtPath(path)}, it became: {AssetDatabase.GetMainAssetTypeAtPath(path)}");
            return picture;
        }

        static void Save(OVRProjectConfig config)
        {
            OVRProjectConfig.CommitProjectConfig(config);
            AssetDatabase.SaveAssets();

            // A project without its own manifest gets these entries during the build instead.
            if (OVRManifestPreprocessor.DoesAndroidManifestExist())
                OVRManifestPreprocessor.GenerateOrUpdateAndroidManifest(silentMode: true);
        }
    }
}
#endif
