using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // One non-interactive mesh below the army, shared by the preview and the impact.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeVeteranZone : MaskableGraphic
    {
        private SiegeScreen _screen;
        private bool _overhead;
        private int _wave, _state;
        private float _age;

        internal void Configure(SiegeScreen screen,int wave,int state,bool overhead = false)
        {
            _screen=screen;
            _overhead=overhead;
            _wave=wave;
            _state=state;
            _age=0;
            SetVerticesDirty();
        }

        internal void Advance(float age)
        {
            if (_age==age) return;
            _age=age;
            SetVerticesDirty();
        }

        private Vector2 Ground(double x,double y)
        {
            if (_overhead)
                return new Vector2(52f+1.98f*((float)x-44)-469,185-(61f+2.36f*((float)y-10)));
            var p=_screen.PreparationPoint((float)x,(float)y);
            return new Vector2(p.x-800,450-p.y);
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

        private static void Line(VertexHelper mesh,Vector2 a,Vector2 b,float width,Color32 tint)
        {
            var n=Vector2.Perpendicular(b-a).normalized*(width*.5f);
            Quad(mesh,a+n,b+n,b-n,a-n,tint);
        }

        private static readonly Color32 Shadow=new(41,12,39,218);
        private bool Missed => _state==SiegeEliteLane.Dodged && _age>=.20f;
        private Color32 Edge => Missed ? new Color32(71,223,201,244) : _state<0 ? new Color32(100,222,255,255) : new Color32(255,105,76,255);
        private Color32 Light => Missed ? new Color32(211,255,240,255) : _state<0 ? new Color32(227,255,255,255) : new Color32(255,232,157,255);
        private Color32 Wash => Missed ? new Color32(52,197,212,32) : _state<0 ? new Color32(68,189,255,68) : new Color32(224,29,57,92);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!_overhead && !_screen) return;
            if (_wave==20) Fan(mesh);
            if (_wave==40)
                for (int i=0;i<3;i++) Storm(mesh,i);
        }

        // Projection changes slope at the boundaries between the two adjustable ranks.
        private static readonly double[] Depths={ SiegeRun.FanOrigin,240,160,138,44 };
        private void Fan(VertexHelper mesh)
        {
            const double center=SiegeRun.EliteCenterY;
            Vector2 Rim(double x,int side) => Ground(x,center+side*SiegeRun.FanHalfWidth(x));
            for (int i=1;i<Depths.Length;i++)
            {
                double x=Depths[i-1], next=Depths[i];
                var a=Rim(x,-1); var b=Rim(next,-1);
                var c=Rim(next,1); var d=Rim(x,1);
                Quad(mesh,a,b,c,d,Wash);
                Line(mesh,a,b,7,Shadow); Line(mesh,c,d,7,Shadow);
                Line(mesh,a,b,3,Edge); Line(mesh,c,d,3,Edge);
                if (i==Depths.Length-1) Line(mesh,b,c,3,Edge);
            }
            if (_state<=0)
            {
                for (int x=63;x<=240;x+=31)
                {
                    var p=Ground(x,center);
                    var a=Ground(x+5,center-3); var b=Ground(x+5,center+3);
                    Line(mesh,a,p,4,Light); Line(mesh,p,b,4,Light);
                    if (_state<0) Line(mesh,a,b,4,Light);
                }
                return;
            }
            float blade=Mathf.Lerp((float)SiegeRun.FanOrigin,44,Mathf.Clamp01(_age*2.4f));
            for (int i=-2;i<=2;i++)
            {
                var tip=Ground(blade,center+i*.47*SiegeRun.FanHalfWidth(blade));
                float end=Mathf.Min((float)SiegeRun.FanOrigin,blade+40);
                var tail=Ground(end,center+i*.47*SiegeRun.FanHalfWidth(end));
                Line(mesh,tail,tip,12,Edge);
                Line(mesh,tail,tip,5,Light);
            }
        }

        private void Storm(VertexHelper mesh,int index)
        {
            var (x,y)=SiegeRun.StormCenter(index);
            const double radius=SiegeRun.StormRadius;
            var center=Ground(x,y);
            var prev=Ground(x+radius,y);
            const int steps=48;
            for (int i=1;i<=steps;i++)
            {
                float angle=2*Mathf.PI*i/steps;
                var next=Ground(x+radius*Mathf.Cos(angle),y+radius*Mathf.Sin(angle));
                var inner=Vector2.Lerp(center,prev,.84f);
                var innerNext=Vector2.Lerp(center,next,.84f);
                Quad(mesh,center,prev,next,center,Wash);
                Quad(mesh,inner,prev,next,innerNext,Wash);
                Line(mesh,prev,next,7,Shadow);
                Line(mesh,prev,next,3,i%12<3 ? Light : Edge);
                prev=next;
            }
            if (_state<0)
            {
                for (int i=-1;i<=1;i++)
                {
                    var axis=new Vector2(21*i,i==0 ? 24 : 12);
                    Line(mesh,center-axis,center+axis,4,Light);
                }
                return;
            }
            // A compact bolt in the warning grows into the strike at the same ground point.
            float height=_state==0 ? 32 : Mathf.Lerp(154,28,Mathf.Clamp01(_age*1.5f));
            var top=center+new Vector2(12,height);
            var elbow=center+new Vector2(-14,height*.16f);
            var knee=center+new Vector2(10,height*.24f);
            var tip=center+new Vector2(-8,_state==0 ? -23 : 0);
            for (int i=0;i<3;i++)
            {
                var tint=i==0 ? Shadow : i==1 ? Edge : Light;
                float width=i==0 ? 15 : i==1 ? 10 : 5;
                Line(mesh,top,elbow,width,tint);
                Line(mesh,elbow,knee,width,tint);
                Line(mesh,knee,tip,width,tint);
            }
        }
    }
}
