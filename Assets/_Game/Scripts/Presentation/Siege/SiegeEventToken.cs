using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // Draw the visitors in the same 24-pixel grid as the merchant's portrait.
    // Each uninterrupted ink run is one quad. No runtime textures or material instances.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeEventToken : MaskableGraphic
    {
        internal enum Shape { Goblin, Witch, Steward, Magician, Cup, Egg, Heart, Coin, Exit, Blades }

        private static readonly string[][] Patterns =
        {
            // A long-eared gambler with a red fez, a gold earring and a single tusk.
            new[]
            {
                ".........#####..........",
                ".......##ooooo##........",
                "......#orrRRRrrr#.......",
                "......#rRrRRRRrr#.......",
                ".....##rrooyyorr##......",
                "....#ooyyyywyyyyoo#.....",
                "##...#GGggggggGGG#...###",
                "#g###GgglllllggggG###lg#",
                "#glggllggggggllllggllg#.",
                ".#gOggGGGggggGGGGggOg#..",
                "..#Ogg#ww#ggg#ww#ggG#...",
                "...#GG#w##glg#w##gG#....",
                "..#y#GggggglggggggG#....",
                "..#o#GggggGOOGggggG#....",
                "...#.##g#wwwwww##G#.....",
                ".......#g#wgGGGGG#......",
                "......#r###gggg##r#.....",
                "....##Rr#rr####rr#r##...",
                "...#rRRo#YrooyorY#Rrr#..",
                "...#rRr#bb#oyyo#bb#rr#..",
                "..#rrro#Bbb#oo#bbb#orr#.",
                "..#rrro#bbb#yy#bbb#orr#.",
                "..#####################."
            },
            // A raven in a crooked purple hat, facing right.
            new[]
            {
                "........########........",
                ".......#VvvvvvvV#.......",
                "......#VvpvvV###V#......",
                "......#vppvV#...##......",
                ".....#vvppvvV#..........",
                ".....#vvpvvvVV#.........",
                "....#VVvvvVVVVV#........",
                "....#oooyyyyooyy#.......",
                "..##vvvooyyoppvvV###....",
                ".#pppppvvvvvvvvvvVVV##..",
                "##VVVvVVVVVVVVVVVVVVV#..",
                ".####BBBbb###BBB#####...",
                "....#bBBbb#yww#Bb#......",
                "...#bbbBbb#oyy#yyooo#...",
                "...#bBbbbbb###ooOOooo#..",
                "...#BbbBbBbbbb#######o#.",
                "....#BbBbbbbbbb#.....##.",
                "....#V#####BBb#.........",
                "...#vvvVV####VV#........",
                "..#vpvvvv#oyo#vv#.......",
                "..#vppvvv#ywy#Vvv#......",
                ".#vvvvvvV#oyo#VvvV#.....",
                ".##################....."
            },
            // The steward's skull sits above his red bow tie.
            new[]
            {
                "........########........",
                "......##wwwwwwww##......",
                ".....#wwwwwwwwwwww#.....",
                "....#wwwwwwwwwwwwww#....",
                "....#wwwwwwwwwwwwwa#....",
                "...#wwwwwwwwwwwwwwaa#...",
                "...#wwwwwwwwwwwwwwaa#...",
                "...#wwaaaaawwaaaaawa#...",
                "...#wa####awa####aaa#...",
                "...#wa#cc#awa#cc#aaa#...",
                "...#wa####awa####aa#....",
                "....#wwwwww##wwwaa#.....",
                "....##aaaww##wwaa##.....",
                "......#wwawawawa#.......",
                "......#aa#a#a#aa#.......",
                ".......#########........",
                ".....##w#rr##rr#w##.....",
                "....#bbaw#rRRr#waaB#....",
                "...#bbB#aw#rr#wa#BbB#...",
                "..#bbBB#Bww##wwB#Bbbb#..",
                "..#bBBB#BB#ww#BB#BByy#..",
                "..#BBBb#BBB##BBB#BBbb#..",
                "..####################.."
            },
            // The salamander-red mask and a floating card distinguish the magician.
            new[]
            {
                "......##########........",
                ".....#BBVVVVBBBB#.......",
                ".....#BvVBBBBBBB#.......",
                ".....#BvVBBBBBBB#.......",
                ".....#BvVBBBBBBB#.......",
                ".....#rRRrrrrrrr#.......",
                ".....#yyoywowyyy#.......",
                "..###bbbbbbbbbbb###.....",
                ".#VVVVVVVVVVVVVVVVV#....",
                "..#################.....",
                "....#Rwwwwwwwwwwwr#.....",
                "....#Rrwwwwwwwwwrr#.....",
                "....#wR###www###r#......",
                "....#aw#cc#w#cc#w#......",
                ".....#awwwwwwwwwa#..###.",
                "..###.#wwrrrrwwa#..#www#",
                "..#vr##waaWWaaa##r##wrw#",
                "...#vrr########rrv##wrw#",
                "....#VvrrryyrrrvV#.#www#",
                "...#Vvvv#owwo#vvvV#.###.",
                "..#vppvv#oyyo#vvvvV#....",
                "..#vvvvV##oo##VvvvV#....",
                "..##################...."
            },
            new[]
            {
                "....########....",
                "...#oyyyyyyo#...",
                "...#ywwwwwwy#...",
                "...#oyyyyyyo#...",
                "...#rRRrrrrr#...",
                "..#orRRrrrrro#..",
                "..#orRrryrrro#..",
                "..#orRrywyrrO#..",
                "..#orRrryrrrO#..",
                ".#orRRrrrrrrrO#.",
                ".#orRrrrrrrrrO#.",
                ".#orRrrrrrrrrO#.",
                ".#yyyyyyyyyyyy#.",
                "#oowwwwwwwyyyoo#",
                "#oooooooooooooo#",
                ".##############."
            },
            new[]
            {
                "......####......",
                ".....#ywwy#.....",
                "....#ywwwwy#....",
                "...#pypwpyyp#...",
                "...#vppppppv#...",
                "..#vvpwppppvv#..",
                "..#vppppcppvV#..",
                ".#vpwpvcccVvVV#.",
                ".#pvpppvcVvvVV#.",
                ".#vvpvvpvVvvVV#.",
                ".#VvvvvvvvvpvV#.",
                ".#VVvvVvvvvVVV#.",
                "..#VVVVvvvvVV#..",
                "...#VVVVVVVV#...",
                "....########...."
            },
            new[]
            {
                "..#####..#####..",
                ".#ywwww##wwwwy#.",
                "#yRRRRRwwRRRRRy#",
                "#wRwwRRRRRRRRrw#",
                "#wRwRRRRRRRRRrw#",
                "#wRRRRRRRRRRrrw#",
                ".#wRRRRRRRRrrw#.",
                "..#wRRRRRRrry#..",
                "...#wRRRRrry#...",
                "....#wRRrry#....",
                ".....#wrry#.....",
                "......#yy#......",
                ".......##......."
            },
            new[]
            {
                ".....######.....",
                "...##yyyyyy##...",
                "..#ywwwwwwyyo#..",
                ".#ywwooooooyyo#.",
                ".#ywooyyyyyooy#.",
                "#ywooyywwyyyooy#",
                "#ywoyywwwwyyyoO#",
                "#ywoywwwwwwyyoO#",
                "#ywoyywwwwyyyoO#",
                "#yyoyyywwyyyyoO#",
                "#oyooyyyyyyooOO#",
                ".#oyooooooyyoO#.",
                ".#oyyyyyyyyoOO#.",
                "..#oyyyyyyooO#..",
                "...##oooooo##...",
                ".....######....."
            },
            new[]
            {
                "...########.....",
                "..#aWWWWWWa#....",
                ".#aW#######W#...",
                ".#W#OOoooO#W#...",
                ".#W#OooOOO#W#...",
                ".#W#OooOOO####..",
                ".#W#OoO###..#y#.",
                ".#W#Oo#yww##oyy#",
                ".#W#Oo#yyyyyyoy#",
                ".#W#Oo#ooooooy#.",
                ".#W#OoO#####y#..",
                ".#W#OoOoOO#W#...",
                ".#W#OoooOO#W#...",
                "##aa######aa##..",
                "#WWWWWWWWWWWW#..",
                ".############..."
            },
            new[]
            {
                "###..........###",
                "#ww#........#ww#",
                "#waa#......#aaw#",
                ".#waa#....#aaw#.",
                "..#waa#..#aaw#..",
                "...#waa##aaw#...",
                "....#waaaww#....",
                ".....#waaw#.....",
                ".....#awwaa#....",
                "..##...#awaa#...",
                ".#yy#.#ao##yy#..",
                "..#yy#ao##oyy#..",
                "...#yyyo#ooyy#..",
                "..#O#yy#..#O#O#.",
                ".#O#.#y#..#y##O#",
                "#y#..........#y#"
            }
        };

        internal static RectTransform Put(RectTransform parent,Shape shape,float x,float y,float side)
        {
            var rect=(RectTransform)new GameObject("Event"+shape,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            rect.sizeDelta=new Vector2(side,side);
            rect.anchoredPosition=new Vector2(x-parent.sizeDelta.x*.5f,parent.sizeDelta.y*.5f-y);
            var token=rect.gameObject.AddComponent<SiegeEventToken>();
            token.raycastTarget=false;
            token._shape=shape;
            return rect;
        }

        private Shape _shape;
        private static Color32 Hue(char code) => code switch
        {
            'g'=>new(102,171,92,255), 'l'=>new(178,225,104,255), 'G'=>new(54,93,82,255),
            'R'=>new(249,94,78,255), 'r'=>new(158,43,67,255), 'c'=>new(101,244,245,255),
            'v'=>new(131,77,175,255), 'V'=>new(71,42,108,255), 'p'=>new(208,144,240,255),
            'w'=>new(255,249,221,255), 'W'=>new(207,198,212,255), 'a'=>new(149,142,178,255),
            'B'=>new(58,56,90,255), 'b'=>new(42,35,60,255), 'O'=>new(116,61,66,255),
            'y'=>new(255,210,96,255), 'o'=>new(205,130,56,255),
            _=>new(24,14,39,255)
        };

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            string[] pattern=Patterns[(int)_shape];
            Rect rect=rectTransform.rect;
            float pixel=rect.width/pattern[0].Length;
            float top=rect.center.y+pattern.Length*pixel*.5f;
            for (int row=0;row<pattern.Length;row++)
            {
                string line=pattern[row];
                for (int i=0;i<line.Length;)
                {
                    int start=i;
                    char ink=line[i++];
                    while (i<line.Length && line[i]==ink) i++;
                    if (ink=='.') continue;
                    int n=mesh.currentVertCount;
                    float x=rect.xMin+start*pixel,right=rect.xMin+i*pixel,y=top-row*pixel;
                    Color32 col=Hue(ink);
                    mesh.AddVert(new Vector2(x,y),col,Vector2.zero);
                    mesh.AddVert(new Vector2(right,y),col,Vector2.zero);
                    mesh.AddVert(new Vector2(right,y-pixel),col,Vector2.zero);
                    mesh.AddVert(new Vector2(x,y-pixel),col,Vector2.zero);
                    mesh.AddTriangle(n,n+1,n+2);
                    mesh.AddTriangle(n,n+2,n+3);
                }
            }
        }
    }
}
