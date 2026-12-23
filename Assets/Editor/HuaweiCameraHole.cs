#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;

namespace BankAlHazz.EditorTools
{
    /// <summary>
    /// Huawei phones before Android 11 leave a black bar beside the camera hole
    /// unless the manifest says that the game knows about it. See Device.CoverCameraHole.
    /// </summary>
    public class HuaweiCameraHole : IPostGenerateGradleAndroidProject
    {
        private const string Line = "<meta-data android:name=\"android.notch_support\" android:value=\"true\" />";
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            if (!File.Exists(file)) return;
            string text = File.ReadAllText(file);
            int end = text.LastIndexOf("</application>", System.StringComparison.Ordinal);
            if (end < 0 || text.Contains("android.notch_support")) return;
            File.WriteAllText(file, text.Insert(end, "  " + Line + "\n  "));
        }
    }
}
#endif
