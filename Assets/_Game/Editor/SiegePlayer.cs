using System;
using System.IO;
using PokerDungeon.Presentation.Siege;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PokerDungeon.Editor
{
    public static class SiegePlayer
    {
        private const string ScenePath = "Assets/_Game/Scenes/Siege.unity";

        public static void CreateScene()
        {
            const string dir = "Assets/_Game/Resources/SiegeArt";
            foreach (string file in Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\','/'));
                if (importer.textureType == TextureImporterType.Default &&
                    importer.textureCompression == TextureImporterCompression.Uncompressed &&
                    importer.filterMode == FilterMode.Point && !importer.mipmapEnabled) continue;
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
            if (File.Exists(ScenePath)) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.orthographic = true;
            camera.transform.position = new Vector3(0,0,-10);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.035f,.024f,.060f);
            new GameObject("Siege", typeof(SiegeScreen));
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException(ScenePath);
            Debug.Log("[Siege] Scene created");
        }

        [MenuItem("PokerDungeon/Build Siege for Windows")]
        public static void Build()
        {
            CreateScene();
            string path = "Builds/Siege-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "/PokerDun.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Scope window resizing to Siege. The other projects keep the original setting.
            bool resizable = PlayerSettings.resizableWindow;
            var platform=NamedBuildTarget.Standalone;
            var icons=PlayerSettings.GetIcons(platform,IconKind.Application);
            var sizes=PlayerSettings.GetIconSizes(platform,IconKind.Application);
            var brand=new Texture2D[sizes.Length];
            for(int i=0;i<sizes.Length;i++)
            {
                string suffix=sizes[i] is 16 or 32 ? "-"+sizes[i] : "";
                brand[i]=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Brand/PokerDun"+suffix+".png");
                if (!brand[i]) throw new InvalidOperationException("Missing application icon "+sizes[i]);
            }
            if(brand.Length==0) throw new InvalidOperationException("Missing Windows icon slots");
            BuildReport report;
            try
            {
                PlayerSettings.resizableWindow = true;
                PlayerSettings.SetIcons(platform,brand,IconKind.Application);
                Debug.Log("[Siege] Icon sizes "+string.Join(",",sizes));
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    target = BuildTarget.StandaloneWindows64,
                    locationPathName = path,
                    options = BuildOptions.None
                });
            }
            finally
            {
                PlayerSettings.resizableWindow = resizable;
                PlayerSettings.SetIcons(platform,icons,IconKind.Application);
            }
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Siege build failed");
            Debug.Log("[Siege] " + path);
        }
    }
}
