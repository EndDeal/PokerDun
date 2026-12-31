#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeRankArtTests
    {
        private const int Side = 64;
        private const string Clans = "hcds";
        private static readonly string[] IdleLengths = { "8888886886", "4444446646", "4466466666", "8848848686" };
        private static readonly MethodInfo Strip = typeof(SiegeScreen).GetMethod("Strip",
            BindingFlags.NonPublic | BindingFlags.Instance);
        private static bool Touch => System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
        private GameObject _host;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ImportedUnitAndIdleFramesPreserveSilhouettesAndEquipOnlyUpperRanks()
        {
            if (!UnityEngine.Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Requires an Editor PlayMode batch with a graphics device and the original source PNGs.");

            _host = new GameObject("Rank art test");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            var screen = _host.AddComponent<SiegeScreen>();
            typeof(SiegeScreen).GetField("_desktop", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(screen, !Touch);
            yield return null;

            var first = new[] { new Grid(10, 4), new Grid(10, 4) };
            var original = new Grid(12, 10);
            var equipped = new Grid(12, 10);
            var report = new StringBuilder("sheet,frame,visibleBefore,addedOpaque,lostAlpha,changedAlpha,changedColor\n");
            var errors = new List<string>();
            int lower = 0, upper = 0;
            for (int mode = 0; mode < 2; mode++)
            for (int clan = 0; clan < 4; clan++)
            for (int rank = 0; rank < 10; rank++)
            {
                string key = (mode == 0 ? "Units/" : "Idle/") + Clans[clan] + rank;
                int frames = mode == 0 ? 4 : IdleLengths[clan][rank] - '0';
                var sprites = (Sprite[])Strip.Invoke(screen, new object[] { key });
                Assert.That(sprites.Length, Is.EqualTo(frames), key);
                var sheet = Resources.Load<Texture2D>("SiegeArt/" + key);
                Assert.That(sheet.width, Is.EqualTo(frames * Side), key);
                Assert.That(sheet.height, Is.EqualTo(Side), key);
                var before = SourcePixels(key, sheet.width);
                var after = ImportedPixels(sheet);
                first[mode].Place(after, sheet.width, 0, rank, clan);
                for (int frame = 0; frame < frames; frame++)
                {
                    string label = key + " frame " + frame;
                    Assert.That(sprites[frame].texture, Is.EqualTo(sheet), label);
                    Assert.That(sprites[frame].rect, Is.EqualTo(new Rect(frame * Side, 0, Side, Side)), label);
                    int visible = 0, added = 0, lost = 0, alpha = 0, color = 0;
                    for (int y = 0; y < Side; y++)
                    for (int x = 0; x < Side; x++)
                    {
                        int index = y * sheet.width + frame * Side + x;
                        Color32 a = before[index], b = after[index];
                        if (a.a > 0) visible++;
                        if (a.a == 0 && b.a == 255) added++;
                        if (b.a < a.a) lost++;
                        if (a.a != b.a) alpha++;
                        // The importer can dilate RGB into fully transparent texels.
                        if (a.a > 0 && (a.r != b.r || a.g != b.g || a.b != b.b)) color++;
                    }
                    report.AppendLine($"{key},{frame},{visible},{added},{lost},{alpha},{color}");
                    if (visible == 0 || lost != 0 || (rank < 5 ? alpha != 0 || color != 0 : added == 0))
                        errors.Add($"{label}: source={visible}, added={added}, lost={lost}, alpha={alpha}, rgb={color}");
                    if (rank < 5) { lower++; continue; }
                    upper++;
                    if (mode == 1 && frame != 0 && frame != frames / 2) continue;
                    // Left and right blocks show h/c above d/s. Each row is one rank from 5 to 9.
                    int column = clan % 2 * 6 + (mode == 0 ? frame : frame == 0 ? 4 : 5);
                    int row = clan / 2 * 5 + rank - 5;
                    original.Place(before, sheet.width, frame, column, row);
                    equipped.Place(after, sheet.width, frame, column, row);
                }
                if (rank == 9) yield return null;
            }
            string folder = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "../Logs"));
            Directory.CreateDirectory(folder);
            string prefix = Path.Combine(folder, (Touch ? "Touch" : "PC") + "-RankArt-");
            first[0].Save(prefix + "Units.png");
            first[1].Save(prefix + "Idle.png");
            original.Save(prefix + "Original.png");
            equipped.Save(prefix + "Equipped.png");
            File.WriteAllText(prefix + "Frames.csv", report.ToString());
            TestContext.WriteLine($"Rank art: {lower} lower and {upper} upper frames. Reports at {prefix}*");
            Assert.That(lower + upper, Is.EqualTo(404));
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        private static Color32[] SourcePixels(string key, int width)
        {
            string path = Path.Combine(UnityEngine.Application.dataPath, "_Game/Resources/SiegeArt", key + ".png");
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(source.LoadImage(File.ReadAllBytes(path)), Is.True, path);
                Assert.That(source.width, Is.EqualTo(width), path);
                Assert.That(source.height, Is.EqualTo(Side), path);
                return source.GetPixels32();
            }
            finally { Object.Destroy(source); }
        }

        private static Color32[] ImportedPixels(Texture2D sheet)
        {
            // Read raw texels from the GPU. Avoid the gamma conversion of a shader blit.
            Assert.That(SystemInfo.supportsAsyncGPUReadback, Is.True, "GPU readback unavailable");
            Assert.That(sheet.format, Is.EqualTo(TextureFormat.RGBA32), sheet.name);
            var request = AsyncGPUReadback.Request(sheet, 0);
            request.WaitForCompletion();
            Assert.That(request.hasError, Is.False, sheet.name);
            var pixels = request.GetData<Color32>().ToArray();
            Assert.That(pixels.Length, Is.EqualTo(sheet.width * Side), sheet.name);
            return pixels;
        }

        private sealed class Grid
        {
            private const int Scale = 2;
            private const int Cell = Side * Scale;
            private readonly int _width, _height;
            private readonly Color32[] _pixels;

            public Grid(int columns, int rows)
            {
                _width = columns * Cell;
                _height = rows * Cell;
                _pixels = new Color32[_width * _height];
            }

            public void Place(Color32[] sheet, int width, int frame, int column, int row)
            {
                var bg = (column + row) % 2 == 0 ? new Color32(42, 37, 58, 255) : new Color32(53, 46, 70, 255);
                for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    var p = sheet[(y / Scale) * width + frame * Side + x / Scale];
                    int i = (_height - (row + 1) * Cell + y) * _width + column * Cell + x;
                    _pixels[i] = new Color32(Blend(p.r, bg.r, p.a), Blend(p.g, bg.g, p.a), Blend(p.b, bg.b, p.a), 255);
                }
            }

            private static byte Blend(int art, int bg, int alpha) =>
                (byte)((art * alpha + bg * (255 - alpha) + 127) / 255);

            public void Save(string path)
            {
                var grid = new Texture2D(_width, _height, TextureFormat.RGBA32, false);
                try
                {
                    grid.SetPixels32(_pixels);
                    grid.Apply(false);
                    File.WriteAllBytes(path, grid.EncodeToPNG());
                }
                finally { Object.Destroy(grid); }
            }
        }
    }
}
#endif
