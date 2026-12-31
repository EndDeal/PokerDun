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

        internal static Vector2 Project(float x,float y) =>
            new Vector2(97+x*2.96f+y*.48f,376+y*2.98f-x*.19f);

        private static Vector2 Ground(float x,float y)
        {
            var p=Project(x,y);
            return new Vector2(p.x-800,450-p.y);
        }

        internal void Sync(SiegeRun run)
        {
            bool frozen=run.FrostSecondsLeft>0;
            if (_progress==run.BossProgress && _hit==run.BossHit && _radius==run.BossRadius &&
                _x==run.BossTargetX && _y==run.BossTargetY && _frozen==frozen && _source==run.BossSourceX)
                return;
            _lance=run.BossTelegraph=="lance";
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
            var hot=new Color32(255,243,200,255);
            var ink=new Color32(29,13,37,230);
            var wash=edge;
            wash.a=(byte)(46+_progress*50);
            if (_lance)
            {
                Vector2 a=Ground(_x,_y-_radius), b=Ground(_source,_y-_radius);
                Vector2 c=Ground(_source,_y+_radius), d=Ground(_x,_y+_radius);
                Quad(mesh,a,b,c,d,wash);
                Line(mesh,a,b,9,ink); Line(mesh,c,d,9,ink);
                Line(mesh,a,b,4,edge); Line(mesh,c,d,4,edge);
                Line(mesh,a,d,4,edge); Line(mesh,b,c,4,edge);
                Line(mesh,b,Vector2.Lerp(b,a,_progress),4,hot);
                Line(mesh,c,Vector2.Lerp(c,d,_progress),4,hot);
                for(float x=_source-26*_progress; x>_x+4; x-=26)
                {
                    if (x+6>_source) continue;
                    Vector2 p=Ground(x,_y);
                    Line(mesh,Ground(x+5,_y-5),p,5,edge);
                    Line(mesh,p,Ground(x+5,_y+5),5,edge);
                }
                return;
            }

            Vector2 center=Ground(_x,_y);
            const int segments=48;
            Vector2 Ring(int n)
            {
                float angle=n*(2*Mathf.PI/segments);
                return Ground(_x+Mathf.Sin(angle)*_radius,_y-Mathf.Cos(angle)*_radius);
            }
            var from=Ring(0);
            for(int i=1;i<=segments;i++)
            {
                Vector2 to=Ring(i);
                Quad(mesh,center,from,to,center,wash);
                Line(mesh,from,to,10,ink);
                Line(mesh,from,to,5,i<=segments*_progress ? hot : edge);
                if (i%6==0)
                {
                    var axis=(to-center).normalized;
                    Line(mesh,to-axis*10,to+axis*9,6,edge);
                }
                from=to;
            }
            for(int i=0;i<(_hit==2 ? 2 : 1);i++)
            {
                var slash=new Vector2(1,(_hit+i)%2==0 ? 1 : -1).normalized*(_hit==2 ? 62 : 37);
                Line(mesh,center-slash,center+slash,10,ink);
                Line(mesh,center-slash,center+slash,5,edge);
            }
        }
    }
}
