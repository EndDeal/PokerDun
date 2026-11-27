using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class DungeonSceneTests
    {
        private const string DungeonScenePath = "Assets/_Game/Scenes/Dungeon.unity";

        [Test]
        public void DungeonSceneHasRequiredStartupSettings()
        {
            var startupScene = EditorBuildSettings.scenes.FirstOrDefault(scene => scene.enabled);
            Assert.That(startupScene?.path, Is.EqualTo(DungeonScenePath));

            var dungeonScene = EditorSceneManager.OpenPreviewScene(DungeonScenePath);
            try
            {
                var roots = dungeonScene.GetRootGameObjects();
                var cameras = roots.SelectMany(root => root.GetComponentsInChildren<Camera>()).ToArray();
                Assert.That(cameras, Has.Length.EqualTo(1));
                Assert.That(cameras[0].orthographic, Is.True);

                var canvases = roots.SelectMany(root => root.GetComponentsInChildren<Canvas>()).ToArray();
                Assert.That(canvases, Has.Length.EqualTo(1));

                var canvas = canvases[0];
                Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));

                var scaler = canvas.GetComponent<CanvasScaler>();
                Assert.That(scaler, Is.Not.Null);
                Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(1920, 1080)));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(dungeonScene);
            }
        }
    }
}
