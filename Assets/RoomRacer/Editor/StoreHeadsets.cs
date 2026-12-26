using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace RoomRacer
{
    /// <summary>
    /// Tells Meta's store which headsets the game is for. Without this the store offers every new file to all headsets, and
    /// somebody has to take the old ones out by hand after each upload. In the store it can still be changed for every file.
    /// </summary>
    sealed class StoreHeadsets : IPostGenerateGradleAndroidProject
    {
        const string Android = "http://schemas.android.com/apk/res/android";
        const string Name = "com.meta.store.defaultDeviceTargets";
        const string Headsets = "quest3only";

        public int callbackOrder => 1000;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            if (!File.Exists(file)) return;
            var manifest = new XmlDocument();
            manifest.Load(file);
            var names = new XmlNamespaceManager(manifest.NameTable);
            names.AddNamespace("android", Android);
            XmlNode app = manifest.SelectSingleNode("/manifest/application");
            if (app == null || app.SelectSingleNode($"meta-data[@android:name='{Name}']", names) != null) return;
            XmlElement entry = manifest.CreateElement("meta-data");
            entry.SetAttribute("name", Android, Name);
            entry.SetAttribute("value", Android, Headsets);
            app.AppendChild(entry);
            manifest.Save(file);
        }
    }
}
