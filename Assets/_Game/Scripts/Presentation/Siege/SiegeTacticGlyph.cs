using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // Static ranges live on the bridge. Only the tiny foreground marks pulse on a held press.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeTacticGlyph : MaskableGraphic
    {
        private static readonly Color32 Dark=new(24,12,37,238), Light=new(255,251,214,255);
        private static readonly Color32 Hostile=new(255,87,116,255), Heal=new(91,255,183,255);
        private static readonly Color32 Ward=new(103,222,255,255), Gold=new(255,211,111,255);
        private SiegeScreen _screen;
        private SiegeTacticGlyph _ground;
        private string _key;
        private Vector2 _origin, _finish, _aim, _aimWorld, _start, _end;
        private Vector2[] _spots;
        private float _radius, _phase, _bottom;
        private int _count, _frame;
        private Color32 _tint;

        internal void ShowRange(SiegeScreen screen,SiegeTactic plan,float bottom)
        {
            _screen=screen;
            _bottom=450-bottom;
            _key=plan.Key;
            _origin=new Vector2(plan.X,plan.Y);
            _finish=new Vector2(plan.EndX,plan.EndY);
            _start=Project(_origin);
            _end=Project(_finish);
            _aimWorld=new Vector2(plan.AimX,plan.AimY);
            _aim=Project(_aimWorld);
            _radius=plan.Radius;
            _count=plan.Count;
            // PreviewTactic reuses its scratch plan. Snapshot the projected feet immediately,
            // including the updated positions of members in the same group drag.
            if (_spots==null || _spots.Length<_count)
                _spots=new Vector2[Mathf.NextPowerOfTwo(Mathf.Max(128,_count))];
            for (int i=0;i<_count;i++)
                _spots[i]=Project(new Vector2(plan.TargetX(i),plan.TargetY(i)));
            _tint=_key switch
            {
                "h7"=>new Color32(255,137,106,255), "h8"=>new Color32(106,201,255,255),
                "h9"=>Gold, "c7"=>new Color32(128,255,241,255),
                "c8"=>new Color32(255,101,166,255), "d7"=>Ward, "c9" or "d9"=>Heal,
                "d8"=>new Color32(255,133,48,255), "s7"=>new Color32(255,162,50,255),
                "s8"=>new Color32(191,158,255,255), _=>new Color32(245,129,255,255)
            };
            SetVerticesDirty();
        }

        internal void ShowTargets(SiegeTacticGlyph ground)
        {
            _ground=ground;
            SetVerticesDirty();
        }

        internal void Advance(float time)
        {
            int frame=(int)(time*20);
            if (_frame==frame || _ground._count>12) return;
            _frame=frame;
            _phase=frame%24/24f;
            SetVerticesDirty();
        }

        private Vector2 Project(Vector2 p)
        {
            var v=_screen.PreparationPoint(p.x,p.y);
            return new Vector2(v.x-800,450-v.y);
        }

        private static Color32 Fade(Color32 c,byte alpha) { c.a=alpha; return c; }

        private static void Quad(VertexHelper m,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 ink)
        {
            int i=m.currentVertCount;
            m.AddVert(a,ink,Vector2.zero);
            m.AddVert(b,ink,Vector2.zero);
            m.AddVert(c,ink,Vector2.zero);
            m.AddVert(d,ink,Vector2.zero);
            m.AddTriangle(i,i+1,i+2);
            m.AddTriangle(i,i+2,i+3);
        }

        private static void Line(VertexHelper m,Vector2 a,Vector2 b,float width,Color32 color)
        {
            var side=Vector2.Perpendicular((b-a).normalized)*(width*.5f);
            Quad(m,a+side,b+side,b-side,a-side,color);
        }

        private void Trim(VertexHelper m,Vector2 a,Vector2 b)
        {
            Line(m,a,b,10,Fade(_tint,54));
            Line(m,a,b,7,Dark);
            Line(m,a,b,3.8f,_tint);
        }

        private static void Diamond(VertexHelper m,Vector2 p,float w,float h,Color32 ink)
        {
            var x=Vector2.right*w;
            var y=Vector2.up*h;
            Quad(m,p+y,p+x,p-y,p-x,ink);
        }

        private void Gem(VertexHelper m,Vector2 p,float r)
        {
            Diamond(m,p,r+4,r+5,Dark);
            Diamond(m,p,r+1,r+2,_tint);
            Diamond(m,p,r*.48f,r*.70f,Light);
        }

        private static void Chevron(VertexHelper m,Vector2 p,Vector2 dir,float size,Color32 ink)
        {
            var wing=Vector2.Perpendicular(dir)*size;
            var tail=p-dir*size;
            Quad(m,p,tail-wing,tail-dir*size*.60f,tail+wing,Dark);
            Quad(m,p-dir*2,tail-wing*.85f,tail+dir*size*.27f,tail+wing*.85f,ink);
        }

        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();
            if (_ground) { _ground.MarkTargets(m,_phase); return; }
            if (!_screen) return;
            switch (_key)
            {
                case "c7": case "h9": Sector(m); break;
                case "s7": FlameOutline(m); break;
                case "d7": Circle(m,_origin,_radius); break;
                case "d8":
                    Thread(m,_start,_aim,45);
                    Circle(m,_aimWorld,_radius);
                    break;
                case "h8":
                    Lightning(m,_start,_spots[0]);
                    if (_count>1)
                    {
                        // The second bolt would disappear behind adjacent front-line bars.
                        // Bow the connection away from the feet while keeping both endpoints.
                        var a=_spots[0];
                        var b=_spots[1];
                        var middle=(a+b)*.5f;
                        var normal=Vector2.Perpendicular((b-a).normalized);
                        if (normal.y>0) normal=-normal;
                        var bend=middle+normal*50;
                        if (bend.y<_bottom+17) bend=middle-normal*50;
                        Lightning(m,a,bend);
                        Lightning(m,bend,b);
                        Gem(m,bend,8);
                    }
                    break;
                case "c8": case "h7":
                    Thread(m,_start,_end,_key=="h7" ? 113 : 0);
                    Landing(m);
                    break;
                case "d9": Bloom(m); break;
                case "c9": case "s8": case "s9":
                    if (_count>0) Thread(m,_start,_spots[0],_key=="c9" ? 47 : 0);
                    break;
            }
        }

        // Keep the enemy's filled red fan visible through an allied flame. The rim
        // bends exactly at the formation's changes of depth, even on a group drag.
        private void FlameOutline(VertexHelper m)
        {
            Vector2 Edge(float t,int sign) => Project(Vector2.LerpUnclamped(_origin,_finish,t)+
                Vector2.up*(sign*_radius*t));
            var a=_start;
            var b=_start;
            void Segment(float t)
            {
                var c=Edge(t,-1);
                var d=Edge(t,1);
                Trim(m,a,c);
                Trim(m,b,d);
                a=c;
                b=d;
            }
            void Bend(float x)
            {
                if (x>_origin.x && x<_finish.x) Segment((x-_origin.x)/(_finish.x-_origin.x));
            }
            Bend(138);
            Bend(160);
            Bend(240);
            Segment(1);
            Trim(m,a,b);
            for (int sign=-1;sign<=1;sign+=2)
            {
                for (int i=1;i<=3;i++)
                {
                    float t=i*.25f;
                    var tip=Edge(t,sign);
                    Chevron(m,tip,(tip-Edge(t-.03f,sign)).normalized,13,Gold);
                }
                Gem(m,Edge(1,sign),7);
            }
        }

        // The simulation measures width on the y axis. Project each side across the
        // front/back rank transitions instead of scaling a screen-space triangle.
        private void Sector(VertexHelper m)
        {
            bool beam=_key=="c7";
            Vector2 Edge(float t,float side) => Project(Vector2.LerpUnclamped(_origin,_finish,t)+
                Vector2.up*(side*_radius*(beam ? 1 : t)));
            var a=Edge(0,-1);
            var b=Edge(0,1);
            if (beam) Trim(m,a,b);
            for (int i=1;i<=24;i++)
            {
                float t=i/24f;
                var c=Edge(t,-1);
                var d=Edge(t,1);
                Quad(m,a,c,d,b,Fade(_tint,(byte)(27+i)));
                Trim(m,a,c);
                Trim(m,b,d);
                for (int side=-1;side<=1;side+=2)
                    Line(m,Edge(t-1/24f,side*.86f),Edge(t,side*.86f),2,Fade(_tint,173));
                if (i%6==0)
                {
                    Gem(m,c,i==24 ? 9 : 5);
                    Gem(m,d,i==24 ? 9 : 5);
                }
                a=c;
                b=d;
            }
            Trim(m,a,b);
            for (int i=1;i<=3;i++)
            {
                float t=i*.24f;
                var p=Edge(t,0);
                if (beam)
                {
                    // Six ice needles across the centre of each seal.
                    for (int ray=0;ray<3;ray++)
                    {
                        var v=Polar(ray*Mathf.PI/3)*14;
                        Line(m,p-v,p+v,3,Light);
                    }
                    Gem(m,p,5);
                }
                else
                {
                    var last=Edge(t,-.83f);
                    for (int j=1;j<=10;j++)
                    {
                        float k=j*.2f-1;
                        var next=Edge(t+.055f*(1-k*k),k*.83f);
                        Line(m,last,next,7,Fade(_tint,130));
                        Line(m,last,next,3,Light);
                        last=next;
                    }
                }
            }
        }

        private static Vector2 Polar(float angle)=>new(Mathf.Cos(angle),Mathf.Sin(angle));

        private void Circle(VertexHelper m,Vector2 center,float radius)
        {
            var core=Project(center);
            var a=Project(center+Vector2.right*radius);
            var b=Project(center+Vector2.right*(radius*.89f));
            for (int i=1;i<=48;i++)
            {
                var offset=Polar(i*Mathf.PI/24)*radius;
                var c=Project(center+offset);
                var d=Project(center+offset*.89f);
                Quad(m,core,a,c,core,Fade(_tint,31));
                Quad(m,b,a,c,d,Fade(_tint,37));
                Trim(m,a,c);
                Line(m,b,d,2.6f,Fade(_tint,208));
                if (i%6==0)
                {
                    Gem(m,c,i%12==0 ? 9 : 6);
                    if (_key=="d8")
                    {
                        var v=(core-d).normalized;
                        var wing=Vector2.Perpendicular(v)*7;
                        Quad(m,d-wing,d+v*32,d+wing,d+v*6,Gold);
                    }
                }
                else if (i%3==0) Line(m,d,c,3,_tint);
                a=c;
                b=d;
            }
        }

        private Vector2 Path(float t,Vector2 end,float height)
        {
            var pos=Vector2.LerpUnclamped(_start,end,t);
            // Keep the apex clear of the HUD when jumping into the most distant row.
            float lift=Mathf.Min(height,Mathf.Max(0,302-Mathf.Max(_start.y,end.y)));
            return pos+Vector2.up*(4*lift*t*(1-t));
        }

        private void Thread(VertexHelper m,Vector2 from,Vector2 to,float lift)
        {
            if ((from-to).sqrMagnitude<36) return;
            bool dash=_key=="c8";
            int segments=Mathf.Clamp(Mathf.CeilToInt((to-from).magnitude/24),5,44);
            var normal=Vector2.Perpendicular((to-from).normalized);
            if (dash)
            {
                var rim=normal*11;
                Quad(m,from+rim,to+rim,to-rim,from-rim,Fade(_tint,46));
                Trim(m,from+rim,to+rim);
                Trim(m,from-rim,to-rim);
            }
            var a=from;
            for (int i=1;i<=segments;i++)
            {
                var b=Path(i/(float)segments,to,lift);
                if (dash)
                {
                    if (i%3==0) Chevron(m,b,(b-a).normalized,12,Light);
                }
                else
                {
                    Trim(m,a,Vector2.Lerp(a,b,.74f));
                    if (i%5==0 && i<segments-1) Gem(m,b,5);
                }
                a=b;
            }
        }

        private void Lightning(VertexHelper m,Vector2 from,Vector2 to)
        {
            float distance=(to-from).magnitude;
            int n=Mathf.Clamp(Mathf.CeilToInt(distance/32),3,28);
            var wing=Vector2.Perpendicular((to-from).normalized);
            if (distance<100) wing*=.48f;
            var a=from;
            for (int i=1;i<=n;i++)
            {
                var b=Vector2.Lerp(from,to,i/(float)n);
                if (i<n) b+=wing*((i%2==0 ? 1 : -1)*(i%3==0 ? 15 : 8));
                Line(m,a,b,15,Fade(_tint,50));
                Line(m,a,b,8,_tint);
                Line(m,a,b,3,Light);
                if (i%4==2 && i<n) Gem(m,b,5);
                a=b;
            }
        }

        private void Landing(VertexHelper m)
        {
            var a=_end+Vector2.right*32;
            for (int i=1;i<=24;i++)
            {
                var v=Polar(i*Mathf.PI/12);
                var b=_end+new Vector2(v.x*32,v.y*13);
                Quad(m,a,b,_end,_end,Fade(_tint,100));
                Trim(m,a,b);
                if (i%6==0) Gem(m,b,5);
                a=b;
            }
            for (int i=0;i<3;i++)
                Chevron(m,_end+new Vector2(-43,-10+i*13),Vector2.right,7,Light);
        }

        private void Bloom(VertexHelper m)
        {
            // Local burst, not a boundary. Every living ally receives its own cross.
            for (int i=0;i<12;i++)
            {
                var v=Polar(i*Mathf.PI/6);
                var p=_start+v*39;
                var side=Vector2.Perpendicular(v)*9;
                var tip=p+v*(i%2==0 ? 56 : 29);
                Quad(m,p,p+side+v*13,tip,p-side+v*13,Fade(Heal,155));
                Line(m,p,tip,3,Light);
                if (i%2==0) Gem(m,tip,6);
            }
        }

        private void MarkTargets(VertexHelper m,float phase)
        {
            bool dense=_count>12;
            float pulse=dense ? 0 : Mathf.Cos(phase*Mathf.PI*2)*3;
            if (_key=="c9" && _count==0)
            {
                // A hollow seal means ready, without marking a full-health ally for healing.
                var p=_start+Vector2.right*44;
                Diamond(m,p,17,19,Dark);
                Diamond(m,p,14,16,Heal);
                Diamond(m,p,11,13,Dark);
                Cross(m,p,7,Fade(Heal,156));
                return;
            }
            for (int i=0;i<_count;i++)
            {
                var foot=_spots[i];
                if (_key is "d7" or "d9" or "c9")
                {
                    var p=foot+Vector2.down*(dense ? 17 : 26);
                    // Keep the lowest row's seals above the preparation tray.
                    if (p.y<_bottom+16) p=foot+new Vector2(32,4);
                    if (_key=="d7") Shield(m,p,dense ? .66f : 1);
                    else
                    {
                        Diamond(m,p,dense ? 8 : 17,dense ? 8 : 17,Dark);
                        Cross(m,p,dense ? 5.5f : 11,Heal);
                    }
                    continue;
                }
                var badge=foot+Vector2.down*(25+pulse);
                // Flame already carries direction arrows on its rim. Keep an adjacent
                // fighter's face clear by marking only the ground below each target.
                if (_key!="s7")
                {
                    for (int sign=-1;sign<=1;sign+=2)
                    {
                        var v=Vector2.right*sign;
                        var tip=foot+v*(23+pulse*.6f);
                        Chevron(m,tip,-v,12,Hostile);
                    }
                }
                if (_key is "s8" or "s9")
                {
                    var up=_key=="s8" ? Vector2.up : Vector2.down;
                    badge+=Vector2.down*8;
                    Diamond(m,badge,23,22,Dark);
                    Diamond(m,badge,20,19,Hostile);
                    Diamond(m,badge,16,15,Dark);
                    var wing=Vector2.right*10;
                    Quad(m,badge+up*11,badge+wing-up,badge-wing-up,badge+up*11,Light);
                    Line(m,badge+up,badge-up*10,7,Light);
                }
                else
                {
                    Diamond(m,badge,15,15,Dark);
                    Diamond(m,badge,12,12,_key=="s7" ? Gold : Hostile);
                    Diamond(m,badge,6,6,i==0 ? Light : Dark);
                }
            }
            if (dense) return;
            if (_key is "h7" or "c8" or "c9" or "s8" or "s9" or "d8")
            {
                var dest=_key is "h7" or "c8" ? _end : _aim;
                if ((dest-_start).sqrMagnitude<10000) return;
                float lift=_key switch { "h7"=>113,"c9"=>47,"d8"=>45,_=>0 };
                for (int i=0;i<2;i++)
                {
                    float t=.1f+.8f*((phase+.5f*i)%1);
                    var p=Path(t,dest,lift);
                    Diamond(m,p,10,10,Fade(_tint,150));
                    Diamond(m,p,5,6,Light);
                }
            }
        }

        private static void Shield(VertexHelper m,Vector2 p,float scale)
        {
            var x=Vector2.right*scale;
            var y=Vector2.up*scale;
            Quad(m,p-x*15+y*12,p+x*15+y*12,p+x*12-y*7,p-x*12-y*7,Dark);
            Quad(m,p-x*12-y*7,p+x*12-y*7,p-y*16,p-y*16,Dark);
            Quad(m,p-x*11+y*8,p+x*11+y*8,p+x*8-y*5,p-x*8-y*5,Ward);
            Quad(m,p-x*8-y*5,p+x*8-y*5,p-y*11,p-y*11,Ward);
            Line(m,p+y*6,p-y*6,4*scale,Dark);
        }

        private static void Cross(VertexHelper m,Vector2 p,float size,Color32 tone)
        {
            var x=Vector2.right*size;
            var y=Vector2.up*size;
            Line(m,p-x,p+x,size*.73f,tone);
            Line(m,p-y,p+y,size*.73f,tone);
            Diamond(m,p,size*.42f,size*.42f,Light);
        }
    }
}
