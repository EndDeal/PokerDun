using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // Original 12-pixel emblems on the same card stock as the hand. Each row is
    // emitted as colour runs so the small inventory slots need only one Graphic.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeSpecialIcon : MaskableGraphic
    {
        internal SiegePotion Item { get; set; }

        private static readonly string[] Glove =
        {
            ".....##.....","..##.#w###..","..#w##w#w##.","..#w#w#w#w#.",
            "###wwwwwwa#.","#ww#wwwwwa#.",".#wwwwwwaa#.","..#wwwwaa#..",
            "...#aaaaa#..","..########..","..#gggggg#..","..########.."
        };
        private static readonly string[] Copy =
        {
            ".#######....",".#wwwww#....",".#waaw#####.",".#waaw#www#.",
            ".#www##www#.",".#ww#ww#aw#.",".#ww#wa#aw#.",".####waaww#.",
            "....#wwwww#.","....#wwwww#.","....#######.","............"
        };
        private static readonly string[] Redraw =
        {
            "...####.....","..#wwww#....",".#waaaaw#...",".#aa##aa##..",
            "#aa######a#.","###wg##wg##.","..######a#..","..#aaaa##...",
            "...####...#.","..#aaaa####.",".#aaaa##gg#.",".##########."
        };
        private static readonly string[] Ink =
        {
            "....####....","....#gg#....","...######...","....#ww#....",
            "...#wwww#...","..#wwaaaa#..",".#wwaaaaaa#.",".#waaaaaaa#.",
            ".#aaagaaaa#.",".#aaaaaaad#.",".#dddddddd#.",".##########."
        };
        private static readonly string[] Stone =
        {
            ".........g..","........gwg.","...g.....g..","..gwg.####..",
            "...g.#wwwa#.","....#wwaaa#.","...#wwaaaad#","..#wwaaaadd#",
            ".#wwaaaadd#.","#wwaaaadd#..","#aaaaddd#...",".#######...."
        };
        private static readonly string[] Eye =
        {
            ".....##.....","..#..##..#..","...#....#...","....####....",
            "..##waaw##..",".#wwaw#aww#.","#wwwa##awww#",".#wwwaawww#.",
            "..##wwww##..","....####....",".....gg.....","............"
        };
        private static readonly string[] Joker =
        {
            "....###.....",".###aaa###..","#ga#aaa#ag#.","##a#gag#a##.",
            "..#ggggg#...","..#wwwww#...","..#w#w#w#...","..#wwwww#...",
            "...#aaa#....",".#########..","..g.#gg#.g..",".....##....."
        };

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var pixels = Item switch
            {
                SiegePotion.Glove => Glove, SiegePotion.Copy => Copy, SiegePotion.Redraw => Redraw,
                SiegePotion.RedInk or SiegePotion.BlackInk => Ink, SiegePotion.Stone => Stone,
                SiegePotion.Oracle => Eye, _ => Joker
            };
            Color32 accent = Item switch
            {
                SiegePotion.RedInk or SiegePotion.Joker => new Color32(203, 35, 75, 255),
                SiegePotion.BlackInk => new Color32(34, 28, 61, 255),
                SiegePotion.Copy => new Color32(31, 150, 131, 255),
                SiegePotion.Stone => new Color32(88, 126, 176, 255),
                SiegePotion.Redraw => new Color32(145, 65, 42, 255),
                _ => new Color32(128, 75, 186, 255)
            };
            Rect bounds = rectTransform.rect;
            float unit = bounds.width / 12;
            for (int y = 0; y < pixels.Length; y++)
            {
                string row = pixels[y];
                for (int x = 0; x < row.Length;)
                {
                    int start = x;
                    char value = row[x++];
                    while (x < row.Length && row[x] == value) x++;
                    if (value == '.') continue;
                    Color32 fill = value switch
                    {
                        'w' => new Color32(255, 253, 242, 255), 'g' => new Color32(255, 191, 40, 255),
                        'd' => new Color32(64, 49, 91, 255), 'a' => accent,
                        _ => new Color32(28, 16, 42, 255)
                    };
                    float l = bounds.xMin + start*unit, r = bounds.xMin + x*unit;
                    float t = bounds.yMax - y*unit;
                    int p = mesh.currentVertCount;
                    mesh.AddVert(new Vector2(l,t), fill, Vector2.zero);
                    mesh.AddVert(new Vector2(r,t), fill, Vector2.zero);
                    mesh.AddVert(new Vector2(r,t-unit), fill, Vector2.zero);
                    mesh.AddVert(new Vector2(l,t-unit), fill, Vector2.zero);
                    mesh.AddTriangle(p,p+1,p+2);
                    mesh.AddTriangle(p,p+2,p+3);
                }
            }
        }
    }
}
