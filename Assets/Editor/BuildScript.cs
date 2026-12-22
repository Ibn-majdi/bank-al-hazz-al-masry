using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BankAlHazz.EditorTools
{
    /// <summary>The CI entry point: BankAlHazz.EditorTools.BuildScript.Android</summary>
    public static class BuildScript
    {
        public static void Android()
        {
            string path = Argument("-customBuildPath") ?? "build/Android/bank-al-hazz.apk";
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "Ibn Majdi";
            PlayerSettings.productName = "بنك الحظ المصري";
            PlayerSettings.SetApplicationIdentifier(android, "com.ibnmajdi.bankalhazz");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto; // whatever the image has
            // One flat canvas: gamma keeps the approved art's colours exactly.
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Art/app_icon.png");
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            EditorUserBuildSettings.buildAppBundle = path.EndsWith(".aab");

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/MainScene.unity" },
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });
            Debug.Log($"Build {report.summary.result}: {report.summary.totalSize / 1048576} MB, {report.summary.totalErrors} errors");
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
