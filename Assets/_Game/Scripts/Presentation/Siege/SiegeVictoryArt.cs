using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // One untextured mesh per moving layer, independent of simulation time and RNG.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeVictoryArt : MaskableGraphic
    {
        private enum Motif { Steps, Fireworks, Fracture }
        private Motif _motif;
        private Vector2 _from, _hit;
        private int _wave, _frame=-1;
        private float _time;
        private Color32 _tone;
        private static readonly Color32 Gold=new(255,193,77,255), Pearl=new(255,251,211,255);
        private static readonly Color32 Ink=new(24,12,40,255), Brass=new(190,110,49,255);

        internal void Steps() { raycastTarget=false; _motif=Motif.Steps; }
        internal void Celebrate() { raycastTarget=false; _motif=Motif.Fireworks; }
        internal void BreakCrown(int wave,Vector2 from,Vector2 to,Color32 tone)
        {
            raycastTarget=false;
            _wave=wave;
            _from=from;
            _hit=to;
            _tone=tone;
            _motif=Motif.Fracture;
        }

        internal void Sample(float time)
        {
            int frame=(int)(time*36);
            if (frame==_frame) return;
            _frame=frame;
            _time=time;
            SetVerticesDirty();
        }

        private static void Quad(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 tint)
        {
            int i=mesh.currentVertCount;
            mesh.AddVert(a,tint,Vector2.zero);
            mesh.AddVert(b,tint,Vector2.zero);
            mesh.AddVert(c,tint,Vector2.zero);
            mesh.AddVert(d,tint,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);
            mesh.AddTriangle(i,i+2,i+3);
        }

        private static void Block(VertexHelper mesh,float x,float y,float w,float h,Color32 color)
        {
            x=Mathf.Round(x);
            y=Mathf.Round(y);
            float a=w*.5f,b=h*.5f;
            Quad(mesh,new Vector2(x-a,y-b),new Vector2(x-a,y+b),new Vector2(x+a,y+b),new Vector2(x+a,y-b),color);
        }

        private static void Shard(VertexHelper mesh,Vector2 start,Vector2 end,float width,Color32 color)
        {
            var side=Vector2.Perpendicular((end-start).normalized)*(width*.5f);
            var mid=Vector2.LerpUnclamped(start,end,.33f);
            Quad(mesh,start,mid+side,end,mid-side,color);
        }

        private static Color32 Fade(Color32 tint,float strength)
        {
            tint.a=(byte)(tint.a*Mathf.Clamp01(strength));
            return tint;
        }

        private static void Star(VertexHelper mesh,Vector2 p,float size,Color32 ink)
        {
            Block(mesh,p.x,p.y,size*.36f,size*2,ink);
            Block(mesh,p.x,p.y,size*1.65f,size*.36f,ink);
            Block(mesh,p.x,p.y,size*.6f,size*.6f,new Color32(255,250,207,ink.a));
        }

        private static void DrawSteps(VertexHelper mesh)
        {
            // The far edge meets the open gate. The carpet widens towards the front ranks.
            Block(mesh,0,-480,3400,1060,Ink);
            for(int i=0;i<6;i++)
            {
                float top=54-i*62;
                float span=110+i*24;
                var stair=i%2==0 ? new Color32(61,44,80,255) : new Color32(53,41,76,255);
                Block(mesh,0,top-27,3400,54,stair);
                for (int j=-9;j<=9;j++)
                    Block(mesh,(123+i*9)*(j+(i%2)*.5f),top-27,3,54,new Color32(40,25,54,255));
                Block(mesh,0,top-1,3400,3,new Color32(119,90,126,255));
                Block(mesh,0,top-52,3400,4,new Color32(82,63,98,255));
                Block(mesh,0,top-27,span*2,54,new Color32(125,28,64,255));
                Block(mesh,0,top-58,span*2,8,new Color32(64,14,47,255));
                for (int side=-1;side<=1;side+=2)
                {
                    float x=side*span;
                    Block(mesh,x,top-31,7,62,Brass);
                    Block(mesh,x-side*11,top-27,4,54,Gold);
                    Block(mesh,x-side*28,top-29,5,6,Gold);
                }
            }
            Block(mesh,0,-324,3400,3,Brass);
            Block(mesh,0,-329,3400,2,new Color32(93,49,49,255));
            Block(mesh,0,-437,3400,2,Brass);
            for(int side=-1;side<=1;side+=2)
            {
                // Stepped gold feathers frame the title above the gate.
                for (int j=0;j<3;j++)
                {
                    float x=side*(384-j*10),y=341-j*13;
                    Block(mesh,x,y,126-j*32,8,Brass);
                    Block(mesh,x,y+3,125-j*32,4,Gold);
                }
                Star(mesh,new Vector2(side*308,327),13,Pearl);
            }
        }

        private void DrawFireworks(VertexHelper mesh)
        {
            for (int i=0;i<4;i++)
            {
                float t=Mathf.Repeat(_time*.62f+.16f+i*.27f,1);
                float spread=t*(2-t);
                var p=new Vector2((i%2==0 ? -1 : 1)*(i<2 ? 550 : 697),i<2 ? 275 : 162);
                var c=Fade(i switch { 0=>Gold, 1=>new Color32(119,244,235,255),
                    2=>new Color32(247,130,191,255), _=>Pearl },1-t*t);
                for (int j=0;j<14;j++)
                {
                    float angle=j*(Mathf.PI/7)+i*.2f;
                    var dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    var dot=p+dir*(spread*(j%2==0 ? 129 : 88))+Vector2.down*(72*t*t);
                    Block(mesh,dot.x,dot.y,7,7,c);
                    var tail=dot-dir*(7+14*spread);
                    Block(mesh,tail.x,tail.y,4,4,Fade(c,.68f));
                }
                if (t<.45f) Star(mesh,p,22*(1-t*2),c);
            }
            for(int i=0;i<58;i++)
            {
                float t=Mathf.Repeat(_time*(.22f+.025f*(i%4))+i*.618f,1);
                float x=(i*337%1780)-890+Mathf.Sin(10*t+i)*26;
                float y=463-765*t;
                if (Mathf.Abs(x)<456 && y>220) continue;
                var color=i%3==0 ? Pearl : i%3==1 ? Gold : new Color32(239,106,146,255);
                float w=3+6*Mathf.Abs(Mathf.Sin(t*12+i));
                Block(mesh,x,y,w,6,Fade(color,Mathf.Min(1,(y+302)/88)*.89f));
            }
        }

        private void DrawFracture(VertexHelper mesh)
        {
            float t=_time;
            if (t>=1) return;
            float spread=t*(2-t), k=1-t*t;
            var hot=Fade(Pearl,k);
            var tint=Fade(_tone,k);
            var edge=Fade(Ink,k);
            var hit=_hit;
            // A short line leads back to the precise source, even among identical units.
            if (t<.54f)
            {
                var head=Vector2.Lerp(_from,hit,Mathf.Min(1,t*8));
                var tail=Vector2.Lerp(_from,hit,Mathf.Max(0,t*2-.16f));
                Shard(mesh,tail,head,18,Fade(tint,.32f));
                Shard(mesh,tail,head,5,hot);
                Star(mesh,_from,19*(1-t),new Color32(111,249,204,hot.a));
            }
            float strike=Mathf.Max(0,1-t*2.25f);
            if (strike>0)
            {
                int blades=_wave switch { 20=>3, 30=>1, 50=>3, _=>2 };
                for (int i=0;i<blades;i++)
                {
                    float angle=_wave switch { 20=>.2f+i*.49f, 30=>1.28f, 40=>.94f+i*1.19f,
                        50=>.19f+i*Mathf.PI/3, _=>.6f+i*1.75f };
                    var beam=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(_wave==30 ? 147 : 110);
                    Shard(mesh,hit-beam,hit+beam,32*strike,tint);
                    Shard(mesh,hit-beam*.96f,hit+beam*.96f,15*strike,hot);
                }
            }
            int spokes=_wave==50 ? 18 : 10;
            for(int i=0;i<spokes;i++)
            {
                float angle=i*(2*Mathf.PI/spokes)+.15f;
                var dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                var p=hit+dir*(31+spread*(i%2==0 ? 107 : 76));
                p.y-=t*t*31;
                if (_wave==50)
                    Shard(mesh,p-dir*36,p+dir*9,10*k,tint);
                else if (_wave==30)
                    Shard(mesh,p-dir*16,p+dir*10,14*k,tint);
                else if (_wave==40)
                    Shard(mesh,p-dir*28+Vector2.right*10,p,8*k,tint);
                Block(mesh,p.x,p.y,7*k,7*k,i%2==0 ? hot : tint);
            }
            for (int side=-1;side<=1;side+=2)
            {
                var p=hit+new Vector2(side*(10+65*spread),56+97*t-149*t*t);
                Block(mesh,p.x,p.y,32,19,edge);
                Block(mesh,p.x,p.y+2,26,11,tint);
                Block(mesh,p.x,p.y-2,25,4,hot);
                for (int i=0;i<2;i++)
                {
                    float x=p.x+side*(i*18-9);
                    Block(mesh,x,p.y+10,10,17,edge);
                    Block(mesh,x,p.y+10,6,14,tint);
                }
                Star(mesh,p+new Vector2(side*9,19),6,hot);
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_motif==Motif.Steps) DrawSteps(mesh);
            else if (_motif==Motif.Fireworks) DrawFireworks(mesh);
            else DrawFracture(mesh);
        }
    }
}
