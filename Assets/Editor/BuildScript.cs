using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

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
            // Always on its side, whichever way round the phone is held.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            // Phones are ARM64. An x86_64 build is only for the emulator of device-check.yml.
            PlayerSettings.Android.targetArchitectures = Argument("-arch") == "x86_64" ? AndroidArchitecture.X86_64 : AndroidArchitecture.ARM64;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto; // whatever the image has
            PlayerSettings.Android.forceInternetPermission = true; // rooms with friends
            PlayerSettings.Android.renderOutsideSafeArea = true; // no black bar beside the camera hole
            // One flat canvas: gamma keeps the approved art's colours exactly.
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            // A flat 2D game gains nothing from Vulkan; OpenGL ES 3 runs on more phones.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3, GraphicsDeviceType.Vulkan });
            SetIcons(android);
            EditorUserBuildSettings.buildAppBundle = path.EndsWith(".aab");

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/MainScene.unity" },
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });
            Debug.Log($"Build {report.summary.result}: {report.summary.totalSize / 1048576} MB, {report.summary.totalErrors} errors");
            foreach (var step in report.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception) Debug.Log($"BUILD-ERROR [{step.name}] {m.content}");
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>Two-layer (adaptive) icons plus the flat ones older phones use.</summary>
        private static void SetIcons(NamedBuildTarget target)
        {
            Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icons/" + name + ".png");
            Texture2D flat = Load("icon_flat"), back = Load("icon_background"), front = Load("icon_foreground");
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(target))
            {
                var icons = PlayerSettings.GetPlatformIcons(target, kind);
                foreach (var icon in icons)
                    if (icon.maxLayerCount > 1) icon.SetTextures(back, front);
                    else icon.SetTexture(flat);
                PlayerSettings.SetPlatformIcons(target, kind, icons);
            }
        }

        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
