using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;

namespace Moonlit.Editor
{
    public sealed class ConfigureAndroidPictureInPicture : IPostGenerateGradleAndroidProject
    {
        const string AndroidNamespace = "http://schemas.android.com/apk/res/android";
        const string UnityActivity = "com.unity3d.player.UnityPlayerActivity";
        const string PreviousActivity = "com.unity3d.player.UnityPlayerGameActivity";
        const string MoonlitActivity = "local.moonlit.MoonlitGameActivity";

        public int callbackOrder => 1001;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var id=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if (id != "local.moonlit.full" && id != "local.moonlit.bilingual") return;

            string activitySource = Path.Combine(path, "src/main/java/local/moonlit/MoonlitGameActivity.java");
            if (!File.Exists(activitySource)) throw new FileNotFoundException("Moonlit Activity was not exported.", activitySource);

            string manifestPath = Path.Combine(path, "src/main/AndroidManifest.xml");
            var manifest = new XmlDocument();
            manifest.Load(manifestPath);
            var names = new XmlNamespaceManager(manifest.NameTable);
            names.AddNamespace("android", AndroidNamespace);
            var activity = manifest.SelectSingleNode(
                "/manifest/application/activity[@android:name='" + UnityActivity + "']", names) as XmlElement;
            if (activity == null) throw new InvalidDataException("Moonlit requires the standard Unity Activity entry point.");

            activity.SetAttribute("name", AndroidNamespace, MoonlitActivity);
            activity.SetAttribute("supportsPictureInPicture", AndroidNamespace, "true");

            // Preserve launch shortcuts and test tooling that use the previous activity name.
            var alias = manifest.CreateElement("activity-alias");
            alias.SetAttribute("name", AndroidNamespace, PreviousActivity);
            alias.SetAttribute("targetActivity", AndroidNamespace, MoonlitActivity);
            alias.SetAttribute("exported", AndroidNamespace, "true");
            activity.ParentNode.AppendChild(alias);
            manifest.Save(manifestPath);
        }
    }
}
