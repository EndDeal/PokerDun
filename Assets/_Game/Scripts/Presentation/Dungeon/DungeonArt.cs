using System.Collections.Generic;
using PokerDungeon.Domain.Combat;
using UnityEngine;

namespace PokerDungeon.Presentation.Dungeon
{
    internal sealed class DungeonArt
    {
        private readonly List<Sprite> _sprites = new List<Sprite>();
        private readonly List<Texture2D> _textures = new List<Texture2D>();
        private readonly Sprite[] _rooms;

        public DungeonArt()
        {
            _rooms = new[]
            {
                Make(new[] { "........", "...##...", "...##...", "..####..", ".######.", "########", "........", "........" }, new Color32(178, 186, 173, 255)),
                Make(new[] { "...##...", "..#.#...", "..###...", ".##+##..", ".#+.+#..", ".#+.+#..", "..+++...", "...#...." }, new Color32(228, 110, 61, 255)),
                Make(new[] { "#......#", ".#.##.#.", "..####..", "##+##+##", "..####..", ".#.##.#.", "#......#", "........" }, new Color32(156, 202, 117, 255)),
                Make(new[] { "..####..", ".######.", ".#+##+#.", ".######.", "..####..", ".#.#..#.", "##.##.##", "........" }, new Color32(178, 131, 216, 255)),
                Make(new[] { "..####..", "..#..#..", ".#####+.", ".#..#+#.", ".#..#+#.", ".####+#.", "...####.", "........" }, new Color32(133, 193, 222, 255)),
                Make(new[] { "#..#..#.", ".#.++#..", "..#++#.#", "#++##++.", ".++##++#", "#..++#..", "..#..#.#", ".#...#.." }, new Color32(239, 129, 55, 255))
            };
            Hero = Make(new[] { "..####..", ".######.", ".#+##+#.", "..####..", ".######.", "##.##.##", "..####..", "..#..#.." },
                new Color32(75, 61, 47, 255));
            Core = Make(new[] { "...##...", "..#++#..", ".#++++#.", "##++++##", ".##++##.", "..####..", "...##...", "........" },
                new Color32(198, 147, 74, 255));
        }

        public Sprite Hero { get; }
        public Sprite Core { get; }
        public Sprite Room(RoomEffectKind kind) => _rooms[(int)kind];

        private Sprite Make(string[] rows, Color32 shade)
        {
            var texture = new Texture2D(rows[0].Length, rows.Length, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "PokerDungeon pixel art"
            };
            var pixels = new Color32[texture.width * texture.height];
            for (var y = 0; y < rows.Length; y++)
            for (var x = 0; x < rows[y].Length; x++)
                pixels[(rows.Length - y - 1) * texture.width + x] = rows[y][x] == '+'
                    ? new Color32(242, 225, 174, 255) : rows[y][x] == '#' ? shade : new Color32(0, 0, 0, 0);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            _textures.Add(texture);
            _sprites.Add(sprite);
            return sprite;
        }

        public void Destroy()
        {
            foreach (var sprite in _sprites) Object.Destroy(sprite);
            foreach (var texture in _textures) Object.Destroy(texture);
        }
    }
}
