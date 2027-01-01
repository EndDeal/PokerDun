using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace PokerDungeon.Editor
{
    // Imported only by the isolated test project created by BuildSiege.ps1.
    public static class SiegeAndroid
    {
        private const string ScenePath = "Assets/_Game/Scenes/Siege.unity";
        private const string PackageId = "com.enddeal.pokerdun.preview";

        public static void Build()
        {
            if (!File.Exists("PokerDun.Android.preview") || !File.Exists(ScenePath) ||
                EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Run Tools/Android/BuildSiege.ps1 for an isolated Android build.");

            var android = NamedBuildTarget.Android;
            PlayerSettings.productName = "Poker Dungeon";
            PlayerSettings.SetApplicationIdentifier(android, PackageId);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // The generated manifest requires GLES 3.1. Use a matching device or host GPU for QA.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3, GraphicsDeviceType.Vulkan });
            PlayerSettings.Android.bundleVersionCode = 27;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.splitApplicationBinary = false;
            PlayerSettings.Android.buildApkPerCpuArchitecture = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            SetIcons(android);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                target = BuildTarget.Android,
                locationPathName = "Output/PokerDun.apk",
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Android build failed with " + report.summary.totalErrors + " errors.");
            Debug.Log("[SiegeAndroid] " + PackageId + " " + report.summary.totalSize + " bytes");
        }

        private static Texture2D LoadIcon(string name)
        {
            string asset = "Assets/_Game/Brand/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(asset);
            if (!importer) throw new FileNotFoundException(asset);
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
            if (!icon) throw new InvalidDataException(asset);
            return icon;
        }

        private static void SetIcons(NamedBuildTarget android)
        {
            var background = LoadIcon("PokerDun-Android-Background");
            var foreground = LoadIcon("PokerDun-Android-Foreground");
            var legacy = LoadIcon("PokerDun-Mobile-512");
            int layered = 0, flat = 0;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(android))
            {
                var icons = PlayerSettings.GetPlatformIcons(android, kind);
                foreach (var icon in icons)
                {
                    if (icon.maxLayerCount >= 2)
                    {
                        icon.SetTexture(background, 0);
                        icon.SetTexture(foreground, 1);
                        layered++;
                    }
                    else
                    {
                        icon.SetTexture(legacy, 0);
                        flat++;
                    }
                }
                PlayerSettings.SetPlatformIcons(android, kind, icons);
            }
            // A minimum of API 26 allows the editor to expose adaptive slots only.
            if (layered == 0) throw new InvalidOperationException("No adaptive icon slots available.");
            Debug.Log("[SiegeAndroid] Icons " + layered + " adaptive and " + flat + " flat.");
        }
    }
}
