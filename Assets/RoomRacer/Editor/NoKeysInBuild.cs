using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Meta's SDK writes the address of this computer and the key of its developer helper into every build, also when the helper is
    /// switched off. Nobody who downloads the game should get those, so they are taken out again. The project keeps them: Meta's
    /// SDK puts them back after the build.
    /// </summary>
    sealed class NoKeysInBuild : IPreprocessBuildWithReport
    {
        static readonly string[] Private = { "serverAddress", "accessToken" };

        // After Meta's own step.
        public int callbackOrder => 1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            Object helper = Resources.Load("DevAgentSettings");
            if (helper == null) return;
            var settings = new SerializedObject(helper);
            SerializedProperty isOn = settings.FindProperty("enabled");
            if (isOn != null && isOn.boolValue) return;
            foreach (string name in Private)
            {
                SerializedProperty one = settings.FindProperty(name);
                if (one != null && one.propertyType == SerializedPropertyType.String) one.stringValue = "";
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
