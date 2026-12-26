using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace RoomRacer
{
    /// <summary>
    /// What the game asks Android for. Playing together needs the network, which Android allows without asking the player. It
    /// never needs the microphone, the camera, contacts or the place where the player is.
    /// </summary>
    sealed class AppPermissions : IPostGenerateGradleAndroidProject
    {
        const string Android = "http://schemas.android.com/apk/res/android";
        const string Tools = "http://schemas.android.com/tools";

        static readonly string[] Needed =
        {
#if ROOMRACER_NETCODE
            "android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE", "android.permission.ACCESS_WIFI_STATE", "android.permission.CHANGE_WIFI_MULTICAST_STATE",
#endif
        };

        // Unity adds these when any package in the project has code for a microphone, like the voice part of Meta's SDK. The headset
        // would then ask the player at the start whether the game may listen.
        static readonly string[] NotNeeded = { "android.permission.RECORD_AUDIO", "android.permission.MODIFY_AUDIO_SETTINGS", "android.permission.BLUETOOTH" };

        public int callbackOrder => 1000;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            if (!File.Exists(file)) return;
            var manifest = new XmlDocument();
            manifest.Load(file);
            var names = new XmlNamespaceManager(manifest.NameTable);
            names.AddNamespace("android", Android);
            XmlElement root = manifest.DocumentElement;
            if (root == null) return;
            foreach (string permission in Needed)
                if (root.SelectSingleNode($"uses-permission[@android:name='{permission}']", names) == null) Add(root, permission);

            // The second entry keeps them out when a library wants them, too.
            foreach (string permission in NotNeeded)
            {
                Remove(root, $"uses-permission[@android:name='{permission}']", names);
                Add(root, permission).SetAttribute("node", Tools, "remove");
            }
            Remove(root, "uses-feature[@android:name='android.hardware.microphone']", names);
            manifest.Save(file);
        }

        static XmlElement Add(XmlElement root, string permission)
        {
            XmlElement entry = root.OwnerDocument.CreateElement("uses-permission");
            entry.SetAttribute("name", Android, permission);
            root.AppendChild(entry);
            return entry;
        }

        static void Remove(XmlElement root, string what, XmlNamespaceManager names)
        {
            foreach (XmlNode old in root.SelectNodes(what, names)) root.RemoveChild(old);
        }
    }
}
