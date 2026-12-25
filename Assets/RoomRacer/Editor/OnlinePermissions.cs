#if ROOMRACER_NETCODE
using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace RoomRacer
{
    /// <summary>
    /// Playing together needs the network, and Android wants that written down in the app. The player isn't asked for any of
    /// these. The game doesn't use the microphone, the camera, contacts or the place where the player is.
    /// </summary>
    sealed class OnlinePermissions : IPostGenerateGradleAndroidProject
    {
        const string Android = "http://schemas.android.com/apk/res/android";

        static readonly string[] Needed =
        {
            "android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE", "android.permission.ACCESS_WIFI_STATE", "android.permission.CHANGE_WIFI_MULTICAST_STATE",
        };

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
            foreach (string permission in Needed)
            {
                if (root == null || root.SelectSingleNode($"uses-permission[@android:name='{permission}']", names) != null) continue;
                XmlElement entry = manifest.CreateElement("uses-permission");
                entry.SetAttribute("name", Android, permission);
                root.AppendChild(entry);
            }
            manifest.Save(file);
        }
    }
}
#endif
