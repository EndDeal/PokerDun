using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // One non-interactive mesh below all unit sprites. Its boundary uses the simulation coordinates.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeDanger : MaskableGraphic
    {
        private bool _lance, _frozen;
        private float _x,_y,_radius,_source,_progress;
        private int _hit;

        private SiegeScreen _screen;
        private readonly List<Vector2> _marks=new();
        private bool _ambush;
        internal int MarkCount => _marks.Count;

        protected override void OnDisable()
        {
            _marks.Clear();
            base.OnDisable();
        }

        private Vector2 Ground(float x,float y)
        {
            var p=_screen.PreparationPoint(x,y);
            return new Vector2(p.x-800,450-p.y);
        }

        internal void Sync(SiegeRun run,SiegeScreen screen)
        {
            _screen=screen;
            bool frozen=run.FrostSecondsLeft>0;
            bool lance=run.BossTelegraph=="lance";
            if (!run.RearAmbush && !_ambush && _lance==lance && _progress==run.BossProgress && _hit==run.BossHit && _radius==run.BossRadius &&
                _x==run.BossTargetX && _y==run.BossTargetY && _frozen==frozen && _source==run.BossSourceX)
                return;
            _marks.Clear();
            _ambush=run.RearAmbush;
            if (_ambush) screen.CollectAmbushCenters(_marks);
            _lance=lance;
            _x=run.BossTargetX;
            _y=run.BossTargetY;
            _source=run.BossSourceX;
            _radius=run.BossRadius;
            _progress=run.BossProgress;
            _hit=run.BossHit;
            _frozen=frozen;
            SetVerticesDirty();
        }

        private static void Quad(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 color)
        {
            int i=mesh.currentVertCount;
            mesh.AddVert(a,color,Vector2.one*.5f);
            mesh.AddVert(b,color,Vector2.one*.5f);
            mesh.AddVert(c,color,Vector2.one*.5f);
            mesh.AddVert(d,color,Vector2.one*.5f);
            mesh.AddTriangle(i,i+1,i+2);
            mesh.AddTriangle(i,i+2,i+3);
        }

        private static void Line(VertexHelper mesh,Vector2 a,Vector2 b,float width,Color32 color)
        {
            Vector2 offset=Vector2.Perpendicular(b-a).normalized*(width*.5f);
            Quad(mesh,a+offset,b+offset,b-offset,a-offset,color);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_radius<=0) return;
            var edge=_frozen ? new Color32(113,230,255,255) : _lance ?
                new Color32(255,199,79,255) : new Color32(255,96,88,255);
            var hot=_frozen ? new Color32(210,253,255,255) : new Color32(255,242,185,255);
            var ink=new Color32(29,13,37,230);
            var wash=edge;
            wash.a=(byte)(40+_progress*49);
            var glow=edge;
            glow.a=(byte)(87+_progress*61);
            if (_ambush)
            {
                // Track displayed feet, including the spacing adjustment for crowded allies.
                foreach (var mark in _marks)
                {
                    var red=new Color32(255,88,68,255);
                    var prev=mark+Vector2.right*31;
                    for (int i=1;i<=24;i++)
                    {
                        float angle=i*Mathf.PI/12;
                        var next=mark+new Vector2(Mathf.Cos(angle)*31,Mathf.Sin(angle)*16);
                        Quad(mesh,mark,prev,next,mark,new Color32(243,45,43,95));
                        Line(mesh,prev,next,8,ink);
                        Line(mesh,prev,next,4,i<=_progress*24 ? hot : red);
                        prev=next;
                    }
                    for (int side=-1;side<=1;side+=2)
                    {
                        var tail=mark+Vector2.right*(side*(50-8*_progress));
                        var tip=mark+Vector2.right*(side*30);
                        Quad(mesh,tail+Vector2.up*9,tip,tail-Vector2.up*9,tail,edge);
                    }
                }
                return;
            }
            if (_lance)
            {
                Vector2 a=Ground(_x,_y-_radius), b=Ground(_source,_y-_radius);
                Vector2 c=Ground(_source,_y+_radius), d=Ground(_x,_y+_radius);
                Quad(mesh,a,b,c,d,wash);
                var inset=(d-a)*.14f;
                Quad(mesh,a,b,b+inset,a+inset,glow);
                Quad(mesh,c,d,d-inset,c-inset,glow);
                Line(mesh,a,b,9,ink); Line(mesh,c,d,9,ink);
                Line(mesh,a,b,4,edge); Line(mesh,c,d,4,edge);
                Line(mesh,a,d,4,edge); Line(mesh,b,c,4,edge);
                Line(mesh,b,Vector2.Lerp(b,a,_progress),4,hot);
                Line(mesh,c,Vector2.Lerp(c,d,_progress),4,hot);
                float half=Mathf.Min(6,_radius*.66f);
                for(float x=_source-26*_progress; x>_x+4; x-=26)
                {
                    if (x+6>_source) continue;
                    Vector2 p=Ground(x,_y);
                    var top=Ground(x+6,_y-half);
                    var bottom=Ground(x+6,_y+half);
                    var notch=Ground(x+3,_y);
                    Quad(mesh,p,top,notch,bottom,edge);
                    Line(mesh,top,p,3,hot);
                    Line(mesh,p,bottom,3,hot);
                }
                // The lance travels along the existing charge meter, never beyond its end.
                var head=Vector2.Lerp((b+c)*.5f,(a+d)*.5f,_progress);
                var shoulder=Vector2.MoveTowards(head,(b+c)*.5f,48);
                var wing=(d-a)*.36f;
                Quad(mesh,head,shoulder+wing,Vector2.Lerp(head,shoulder,.72f),shoulder-wing,hot);
                return;
            }

            Vector2 center=Ground(_x,_y);
            const int segments=48;
            Vector2 Ring(int n)
            {
                float angle=n*(2*Mathf.PI/segments);
                return Ground(_x+Mathf.Sin(angle)*_radius,_y-Mathf.Cos(angle)*_radius);
            }
            // One continuous fan with a darker middle keeps the target's feet visible.
            var uv=Vector2.one*.5f;
            var middle=wash;
            middle.a=(byte)(wash.a*.64f);
            mesh.AddVert(center,middle,uv);
            // Share the inner and outer vertices of the bright band between wedges.
            var from=Ring(0);
            mesh.AddVert(Vector2.Lerp(center,from,.81f),wash,uv);
            mesh.AddVert(from,glow,uv);
            int previous=1;
            for(int i=1;i<=segments;i++)
            {
                Vector2 to=Ring(i);
                int n=mesh.currentVertCount;
                mesh.AddVert(Vector2.Lerp(center,to,.81f),wash,uv);
                mesh.AddVert(to,glow,uv);
                mesh.AddTriangle(0,previous,n);
                mesh.AddTriangle(previous,previous+1,n+1);
                mesh.AddTriangle(previous,n+1,n);
                previous=n;
                bool finish=_hit==2;
                Line(mesh,from,to,finish ? 14 : 10,ink);
                Line(mesh,from,to,finish ? 8 : 5,i<=segments*_progress ? hot : edge);
                if (i%6==0)
                {
                    var shoulder=Vector2.Lerp(center,to,.84f);
                    var tangent=Vector2.Perpendicular((to-center).normalized)*6;
                    var tip=Vector2.Lerp(center,to,.62f+.11f*_progress);
                    Quad(mesh,to,shoulder+tangent,tip,shoulder-tangent,edge);
                    Line(mesh,shoulder,tip,3,hot);
                }
                from=to;
            }
            for(int i=0;i<(_hit==2 ? 2 : 1);i++)
            {
                var slash=new Vector2(1,(_hit+i)%2==0 ? 1 : -1).normalized;
                var p=Ground(_x+slash.x*_radius*.62f,_y-slash.y*_radius*.62f);
                var extent=p-center;
                Line(mesh,center-extent,p,10,ink);
                Line(mesh,center-extent,p,5,edge);
                Line(mesh,center-extent,Vector2.Lerp(center-extent,p,_progress),3,hot);
            }
        }
    }
}
