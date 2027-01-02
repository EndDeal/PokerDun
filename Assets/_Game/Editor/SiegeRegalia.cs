using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PokerDungeon.Editor
{
    // Equipment is baked into the imported animation, leaving the source sheets and their
    // GUIDs intact. No per-unit texture, layer, material, or extra draw is needed at runtime.
    internal sealed class SiegeRegalia : AssetPostprocessor
    {
        private const string Root = "Assets/_Game/Resources/SiegeArt/";
        public override uint GetVersion() => 4;

        private void OnPostprocessTexture(Texture2D texture)
        {
            if (!assetPath.StartsWith(Root+"Units/",StringComparison.Ordinal) &&
                !assetPath.StartsWith(Root+"Idle/",StringComparison.Ordinal)) return;
            string key=Path.GetFileNameWithoutExtension(assetPath);
            if (key.Length!=2 || "hcds".IndexOf(key[0])<0 || key[1]<'5' || key[1]>'9') return;
            if (texture.height!=64 || texture.width%64!=0) throw new InvalidDataException(assetPath);
            bool idle=assetPath.StartsWith(Root+"Idle/",StringComparison.Ordinal);
            var pixels=texture.GetPixels32();
            for (int frame=0;frame<texture.width/64;frame++)
                new Pose(pixels,texture.width,frame,idle).Equip(key);
            texture.SetPixels32(pixels);
        }

        // Coordinates in one 64 px cell, top to bottom. The back layer only paints
        // transparent pixels of the source. Foreground armour follows the four combat poses.
        private sealed class Pose
        {
            private readonly Color32[] _pixels;
            private readonly bool[] _body=new bool[64*64];
            private readonly int _width,_start,_action,_beat,_lift;
            private int _top=63,_foot;
            private readonly bool _idle;
            private bool _front;
            private const int Ink=0x171227, Gold=0xf9b342, Sun=0xffed8d, White=0xfffbe1;
            private const int Gem=0x54f9c2, Ice=0x73e8ff, Star=0xf8deff, Fire=0xff6636;
            private const int Violet=0xac78ff, Rose=0xff4087, Rust=0xad4636;

            public Pose(Color32[] pixels,int width,int frame,bool idle)
            {
                _pixels=pixels;
                _width=width;
                _start=frame*64;
                _idle=idle;
                _action=idle ? 0 : frame;
                _beat=frame%4;
                _lift=_beat==1 ? 1 : _beat==3 ? -1 : 0;
                for (int y=0;y<64;y++)
                for (int x=0;x<64;x++)
                {
                    if (_pixels[Index(x,y)].a==0) continue;
                    _body[y*64+x]=true;
                    _top=Math.Min(_top,y);
                    _foot=Math.Max(_foot,y);
                }
            }

            private int Index(int x,int y) => (63-y)*_width+_start+x;
            private int At(int still,int walk,int windup,int strike) =>
                _action switch { 1=>walk,2=>windup,3=>strike,_=>still };

            private void Dot(int x,int y,int color)
            {
                if (x<1 || x>62 || y<1 || y>61 || (!_front && _body[y*64+x])) return;
                _pixels[Index(x,y)]=new Color32((byte)(color>>16),(byte)(color>>8),(byte)color,255);
            }

            private void Line(int x,int y,int endX,int endY,int color,int r=0)
            {
                int dx=endX-x,dy=endY-y,steps=Math.Max(1,Math.Max(Math.Abs(dx),Math.Abs(dy)));
                for (int i=0;i<=steps;i++)
                {
                    int px=x+(int)Math.Round((float)i*dx/steps);
                    int py=y+(int)Math.Round((float)i*dy/steps);
                    for (int j=-r;j<=r;j++) for (int k=-r;k<=r;k++) Dot(px+k,py+j,color);
                }
            }

            private void Tri(int ax,int ay,int bx,int by,int cx,int cy,int color)
            {
                int minY=Math.Min(ay,Math.Min(by,cy)),maxY=Math.Max(ay,Math.Max(by,cy));
                int minX=Math.Min(ax,Math.Min(bx,cx)),maxX=Math.Max(ax,Math.Max(bx,cx));
                for (int y=minY;y<=maxY;y++)
                for (int x=minX;x<=maxX;x++)
                {
                    int a=(x-ax)*(by-ay)-(y-ay)*(bx-ax);
                    int b=(x-bx)*(cy-by)-(y-by)*(cx-bx);
                    int c=(x-cx)*(ay-cy)-(y-cy)*(ax-cx);
                    if ((a>=0 && b>=0 && c>=0) || (a<=0 && b<=0 && c<=0)) Dot(x,y,color);
                }
            }

            private void Spark(int x,int y,int color)
            {
                Line(x-2,y,x+2,y,color);
                Line(x,y-3,x,y+3,color);
                Line(x,y-1,x,y+1,White);
            }

            private void Crystal(int x,int y,int radius,int height,int shade,int light)
            {
                Tri(x-radius-1,y,x,y-height-2,x,y+height+2,Ink);
                Tri(x+radius+1,y,x,y-height-2,x,y+height+2,Ink);
                Tri(x-radius,y,x,y-height,x,y+height,shade);
                Tri(x+radius,y,x,y-height,x,y+height,light);
                Tri(x-radius,y,x,y-height,x+1,y-1,light);
                Line(x,y-height+1,x-1,y-1,White);
            }

            private void Spike(int x,int y,int tipX,int tipY,int w,int shade,int light)
            {
                Tri(x-w-1,y+2,x+w+1,y+2,tipX,tipY,Ink);
                Tri(x-w,y,x+w,y,tipX,tipY+2,shade);
                Tri(x,y,x+w,y,tipX,tipY+2,light);
                Line(x+w-1,y-2,tipX,tipY+2,light);
                Dot(tipX,tipY+2,White);
            }

            private void Cape(int x,int y,int shade,int trim)
            {
                int tip=Math.Max(2,x-22);
                Tri(x-6,y,x+8,y+13,tip,54+_lift,Ink);
                Tri(x+6,y+2,tip,56+_lift,x+3,58,Ink);
                Tri(x-5,y+2,x+6,y+11,tip+1,52+_lift,shade);
                Tri(x+3,y+7,tip+1,54+_lift,x+2,56,shade);
                Line(tip+1,53+_lift,x,55,trim);
                Line(x-3,y+7,tip+4,48+_lift,trim);
                Tri(x-1,y+9,x-5,56,x+2,51,Ink);
            }

            private void Mantle(int x,int y,int shade,int edge)
            {
                _front=true;
                Tri(x-9,y+4,x-4,y-6,x+7,y-2,Ink);
                Tri(x-9,y+4,x+7,y-2,x+4,y+7,Ink);
                Tri(x-7,y+3,x-3,y-4,x+5,y-1,shade);
                Tri(x-7,y+3,x+5,y-1,x+3,y+5,shade);
                Line(x-7,y+2,x-3,y-4,edge);
                Line(x-3,y-4,x+5,y-1,edge);
                Crystal(x,y,2,3,shade,edge);
                _front=false;
            }

            private void EquipDragon(bool fire)
            {
                int color=fire ? Gold : Gem, baseColor=fire ? Rust : 0x38749c;
                if (fire) Flame(8,46,26,1,Rust,Fire);
                else
                {
                    Arc(28,30,25,0x398593);
                    Crystal(11,15-_lift,3,5,0x30736d,Gem);
                }
                int x=At(41,43,40,48),y=At(17,15,25,26)+_lift;
                Spike(x,y,x-8,y-14,4,baseColor,color);
                Spike(x+4,y,x+3,y-11,3,baseColor,color);
                for (int j=0;j<3;j++)
                {
                    int xx=4+j*6, yy=42+_lift+4*(j%2)+At(0,3,5,5);
                    Spike(xx,yy,xx-3,yy-11,3,baseColor,color);
                }
                Spark(56,8-_lift,color);
                Crystal(55,39+_lift,2,5,baseColor,color);
            }

            public void Equip(string key)
            {
                switch (key)
                {
                    case "c5": Executioner(); break;
                    case "c6": Lich(false); break;
                    case "c7": EquipDragon(false); break;
                    case "c8": DeathKnight(); break;
                    case "c9": Lich(true); break;
                    case "h5": case "h6": case "h7": case "h8": case "h9": Beast(key[1]); break;
                    case "s7": EquipDragon(true); break;
                    case "s5": FireBat(); break;
                    case "s6": case "s8": case "s9": Demon(key[1]); break;
                    default: Giant(key[1]); break;
                }
            }

            private void Executioner()
            {
                int x=At(32,34,30,40), y=_top;
                Cape(x-4,y+18,0x55356f,0xa77adb);
                // A crescent blade and the iron cowl surround the original skull.
                int gripX=At(48,50,43,53), bladeY=At(7,5,4,11);
                Line(gripX-7,55,gripX,bladeY,Ink,2);
                Line(gripX-7,55,gripX,bladeY,0x506187,1);
                Line(gripX-6,54,gripX+1,bladeY,0x96b9d3);
                Tri(gripX-10,bladeY,gripX+7,bladeY+2,61,bladeY+21,Ink);
                Tri(gripX-9,bladeY+1,gripX+6,bladeY+3,60,bladeY+18,0x328278);
                Tri(gripX+2,bladeY+3,gripX+6,bladeY+3,60,bladeY+18,Gem);
                Line(gripX-9,bladeY+1,gripX+4,bladeY+3,White);
                Crystal(gripX,bladeY+4,2,4,0x535da2,Gem);
                _front=true;
                Spike(x-9,y+10,x-17,y-8,5,0x324362,0x92e8cb);
                Tri(x-13,y+11,x-8,y-4,x+8,y+1,Ink);
                Tri(x-12,y+9,x-7,y-2,x+6,y+1,0x3c4d79);
                Line(x-10,y+5,x+7,y+3,Ink,2);
                Line(x-10,y+4,x+7,y+2,Gold);
                Crystal(x-5,y+3,2,3,0x4e56a7,Gem);
                Line(x+3,y+12,x+6,y+11,Gem);
                Tri(x-12,y+21,x-11,y+9,x-6,y+21,0x39294b);
                Line(x-13,y+20,x-9,y+16,Gold);
                _front=false;
                Mantle(x-8,y+24,0x414871,Gem);
            }

            private void DeathKnight()
            {
                int x=At(30,31,26,36),y=_top+11;
                Cape(x-5,y+4,0x223c8a,Ice);
                for (int i=0;i<3;i++)
                {
                    Spike(x-12+i*6,y+9-i*2,x-25+i*6,y-9-i*3,4,0x4754a1,Ice);
                    Crystal(48+i*5,10+i*5+_lift,2,5,0x435fa5,Ice);
                }
                _front=true;
                Spike(x-5,y-3,x-11,y-22,5,0x31477e,Ice);
                Spike(x+4,y-3,x+5,y-20,4,0x4262b4,Ice);
                Line(x-9,y-4,x+7,y-5,Ink,1);
                Line(x-9,y-4,x+7,y-5,Ice);
                Crystal(x-1,y-5,2,4,0x854ddd,Star);
                _front=false;
                Mantle(x-6,y+10,0x2e4a84,Ice);
            }

            private void Lich(bool sovereign)
            {
                int x=sovereign ? 32 : 22;
                int hue=sovereign ? Gem : Violet;
                Cape(x-2,26,sovereign ? 0x20475c : 0x4d296b,hue);
                int radius=sovereign ? 22 : 15;
                for (int i=0;i<96;i++)
                {
                    double angle=i*Math.PI/48;
                    int px=x+(int)Math.Round(Math.Cos(angle)*radius);
                    int py=27+(int)Math.Round(Math.Sin(angle)*radius);
                    Dot(px,py,sovereign ? Gold : 0x9a72b9);
                    if (i%24==0) Crystal(px,py,2,4,0x695090,hue);
                }
                if (sovereign)
                {
                    for (int side=-1;side<=1;side+=2)
                    for (int i=0;i<3;i++)
                    {
                        int dx=(14+i*5)*side;
                        Spike(x+dx,44+i*4,x+dx+side*5,25+i*4+_lift,4,0x247c7b,Gem);
                    }
                    Spark(9,9+_lift,Sun);
                    Spark(56,9-_lift,Sun);
                }
                else
                {
                    Crystal(47,23+_lift*2,4,8,0x633696,Violet);
                    Spark(55,13-_lift,Violet);
                }
                Mantle(x-4,32+At(0,0,-4,2),0x3c3258,sovereign ? Gold : Violet);
            }

            private void Beast(char rank)
            {
                bool ancient=rank=='9',storm=rank=='8',hell=rank=='7';
                int x=rank switch
                {
                    '5'=>At(31,32,29,43), '6'=>At(26,26,22,33), '7'=>At(26,25,22,28),
                    '8'=>At(30,31,26,29), _=>At(29,30,28,33)
                };
                int y=rank switch { '5'=>_top+12, '6'=>_top+21,'7'=>_top+10,'8'=>_top+13,_=>_top+19 };
                int shade=ancient ? 0xad7d67 : storm ? 0x4053bf : hell ? 0xc23326 : 0x94334d;
                int edge=ancient ? Sun : storm ? Ice : hell ? Fire : Gold;
                if (ancient) Arc(32,28,24,0xd6a266);
                if (rank=='6') Cape(x,y-2,0x882a39,Gold);
                if (hell)
                {
                    Flame(11,y,25,-1,0xb82032,Fire);
                    Flame(20,y,30,1,0xdf3132,Fire);
                }
                int count=ancient ? 4 : storm ? 5 : rank=='6' || hell ? 0 : 3;
                for (int i=0;i<count;i++)
                {
                    int xx=x-i*5,yy=y+i;
                    Spike(xx,yy,xx-10-i,Math.Max(2,yy-22+i*2+_lift*(i%2)),5,shade,edge);
                }
                if (storm)
                {
                    int light=Ice;
                    int bend=18+_lift*3;
                    Line(2,bend+3,13,bend+8,edge,1);
                    Line(13,bend+8,9,bend+11,edge,1);
                    Line(9,bend+11,22,y+4,edge,1);
                    Line(2,bend+3,13,bend+8,White);
                    Line(9,bend+11,22,y+4,White);
                    Line(46,21,51,10+_lift,Ice,1);
                    Line(51,10+_lift,45,12+_lift,Ice,1);
                    Line(45,12+_lift,53,3,Ice);
                    Spark(41,17+_lift,light);
                    Spark(9,11-_lift,light);
                }
                if (ancient)
                {
                    Spike(x+5,y-9,x-3,2,4,shade,Sun);
                    Spike(x+10,y-11,x+9,1,3,shade,Sun);
                    Spark(51,9-_lift,Sun);
                    Crystal(11,11+_lift,3,6,0xd27939,Sun);
                }
                Mantle(x,y+2,shade,edge);
            }

            private void Flame(int x,int y,int height,int side,int outside,int inside)
            {
                // A bent tongue of fire. The upper and lower parts move in opposite directions.
                for (int j=0;j<height;j++)
                {
                    float t=j/(float)height;
                    int cx=x+side*(int)Math.Round((5+_lift)*Math.Sin(5.8*t)-3*t);
                    int half=Math.Max(0,(int)(height*.29f*Math.Sin(Math.PI*Math.Pow(t,.65f))));
                    for (int dx=-half;dx<=half;dx++)
                    {
                        int col=Math.Abs(dx)>=half-1 ? outside : inside;
                        if (j>2 && j<height*.55f && Math.Abs(dx)<half*.42f) col=Sun;
                        Dot(cx+dx,y-j,col);
                    }
                }
            }

            private void Arc(int x,int y,int r,int color)
            {
                int px=x+r,py=y;
                for (int i=1;i<=96;i++)
                {
                    double a=i*Math.PI/48;
                    int dx=x+(int)Math.Round(Math.Cos(a)*r),dy=y+(int)Math.Round(Math.Sin(a)*r);
                    Line(px,py,dx,dy,color);
                    px=dx;
                    py=dy;
                }
            }

            // The side view already has a complete wing. Follow its leading edge in
            // each pose instead of adding a second pair anchored to the lowest pixel.
            private void FireBat()
            {
                const int ember=0xa92329;
                // Replace a thin strip of the membrane with a glowing seam. The face,
                // feet and attack spark stay untouched. All four beats share one root.
                _front=true;
                void Trail(int x,int y,int ex,int ey)
                {
                    Line(x,y,ex,ey,ember,2);
                    Line(x,y,ex,ey,Fire,1);
                    Line(x,y,(x+ex)/2,(y+ey)/2,Gold);
                    Dot(ex,ey,Gold);
                }

                if (_idle && (_beat==1 || _beat==3))
                {
                    Trail(20,39,10,41);
                    Trail(15,38,4,34);
                    Line(5,35,14,38,Gold);
                    Line(10,37,16,39,Sun);
                    Dot(3,41,Fire);
                }
                else if (_idle ? _beat==2 : _action==1)
                {
                    Trail(19,46,12,54);
                    Trail(19,48,16,58);
                    Line(18,44,17,54,Gold);
                    Line(17,54,16,57,Sun);
                    Dot(11,49,Fire);
                }
                else if (!_idle && _action==3)
                {
                    Trail(29,45,16,41);
                    Trail(27,47,20,49);
                    Line(20,43,28,45,Gold);
                    Line(17,42,21,43,Sun);
                    Dot(13,45,Fire);
                }
                else
                {
                    int x=_idle ? 17 : 15, y=_action==2 ? 8 : 14;
                    Trail(x+4,y+16,x-4,y+7);
                    Trail(x+3,y+13,x+2,y);
                    Line(x+2,y+2,x+3,y+12,Gold);
                    Line(x+3,y+7,x+4,y+12,Sun);
                    Dot(x-6,y+13,Fire);
                }
                _front=false;
            }

            private void Demon(char rank)
            {
                bool lord=rank=='9',knight=rank=='8';
                int x=lord ? At(28,28,25,23) : knight ? At(27,29,24,27) : At(25,26,24,18);
                int y=lord ? At(27,27,22,39) : knight ? At(29,29,23,29) : At(31,31,26,30);
                int dark=knight ? 0x532880 : 0x932340;
                int edge=knight ? Violet : lord ? Gold : Fire;
                if (!lord) Cape(x-3,y,dark,edge);
                if (rank=='6') Flame(x+10,y-7,20,1,0x8f2041,Fire);
                for (int i=0;i<(lord ? 3 : knight ? 3 : 1);i++)
                {
                    int xx=x-6-i*3;
                    Spike(xx,y+i*4,Math.Max(2,xx-9),Math.Max(2,y-23+i*6-_lift),5,dark,edge);
                }
                Spike(x+4,y-5,x+1,y-26,4,dark,edge);
                if (lord)
                {
                    Arc(30,30,26,0xc45036);
                    Flame(12,52,23,-1,0xab243d,Fire);
                    Flame(50,53,18,1,0xab243d,Fire);
                    for (int i=0;i<3;i++)
                        Crystal(45+7*i,10+i*8+_lift,3,6,dark,Fire);
                    Spark(55,5-_lift,Sun);
                }
                else if (knight)
                {
                    Crystal(49,19+_lift,4,8,0x962c77,Rose);
                    Spark(55,8-_lift,Violet);
                }
                else Spark(46,11+_lift,Fire);
                Mantle(x-2,y+3,dark,edge);
            }

            private void Giant(char rank)
            {
                int x=rank switch { '5'=>At(16,14,17,16),'6'=>At(22,24,23,20),'7'=>At(20,18,15,41),
                    '8'=>At(22,22,24,19),_=>At(20,21,20,20) };
                int y=rank switch { '5'=>At(34,34,38,34),'6'=>At(37,36,30,41),
                    '7'=>At(33,33,31,33),'8'=>At(32,32,24,38),_=>At(35,35,38,35) };
                switch (rank)
                {
                    case '5':
                        Crystal(43,20+_lift,4,8,0x473080,Violet);
                        Crystal(51,33-_lift,3,6,0x362363,0xe781ff);
                        _front=true;
                        Spike(x-2,y-4,x-7,y-23,6,0x282042,0x75469d);
                        Spike(x-5,y+3,x-12,y-10,4,0x372558,0x984deb);
                        _front=false;
                        Mantle(x,y,0x322352,Violet);
                        break;
                    case '6':
                        // The guardian carries a pointed shield on the leading arm.
                        int sx=At(39,38,40,44),sy=y+3;
                        _front=true;
                        Tri(sx-9,sy-10,sx+9,sy-10,sx,sy+17,Ink);
                        Tri(sx-10,sy-12,sx+10,sy-12,sx,sy+12,Ink);
                        Tri(sx-8,sy-10,sx+8,sy-10,sx,sy+13,0x316c69);
                        Line(sx-9,sy-11,sx+9,sy-11,Gold);
                        Line(sx-8,sy-9,sx,sy+13,Sun);
                        Line(sx+8,sy-9,sx,sy+13,Gold);
                        Crystal(sx,sy-3,4,6,0x238281,Gem);
                        _front=false;
                        Spark(sx+8,sy-14+_lift,Gem);
                        Cape(x+2,y-6,0x336366,Gold);
                        break;
                    case '7':
                        // Snow-tipped peaks on the shoulder, kept away from the striking fist.
                        _front=true;
                        for (int j=0;j<3;j++)
                        {
                            int xx=x-8+j*6,yy=y-5-(j==1 ? 6 : 0);
                            Spike(xx,yy+6,xx-3,yy-14,6,0x56434a,0xac7861);
                            Tri(xx-3,yy-14,xx-4,yy-8,xx,yy-7,White);
                        }
                        _front=false;
                        Mantle(x,y,0x66535b,0xffca96);
                        Crystal(x<30 ? 49 : 17,22+_lift,5,8,0x744952,0xee9c69);
                        break;
                    case '8':
                        for (int i=0;i<3;i++)
                            Flame(13+i*9,32+i%2*4,24+i*3,i%2==0 ? 1 : -1,0xb32132,Fire);
                        Flame(46,44+_lift,22,1,Rust,Fire);
                        Spark(53,18-_lift,Gold);
                        Spark(9,9+_lift,Fire);
                        Mantle(x,y,0x541f33,Gold);
                        break;
                    default:
                        Arc(29,31,25,0xe99243);
                        Arc(29,31,22,0xa75f39);
                        for (int i=0;i<4;i++)
                        {
                            int xx=i<2 ? 10 : 48,yy=i%2==0 ? 15 : 46;
                            Crystal(xx,yy+_lift,4,7,0xcc652e,Sun);
                        }
                        Crystal(54,31-_lift,6,10,0xb2412e,Gold);
                        Spark(46,7-_lift,Sun);
                        Spark(5,33+_lift,White);
                        Mantle(x,y,0x8b4628,Sun);
                        break;
                }
            }
        }
    }
}
