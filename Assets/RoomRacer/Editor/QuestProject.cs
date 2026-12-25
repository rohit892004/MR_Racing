#if ROOMRACER_META_XR
using UnityEditor;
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
