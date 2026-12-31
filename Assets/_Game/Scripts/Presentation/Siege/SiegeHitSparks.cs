using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // Every contact shares one mesh. No particle objects, textures or combat RNG.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeHitSparks : MaskableGraphic
    {
        private struct Hit
        {
            public Vector2 Point;
            public float Start, Duration, Scale, Side;
            public int Actor;
            public bool Critical, Dense;
        }

        private readonly Hit[] _hits=new Hit[12];
        private int _count;
        private float _now;

        internal void ClearHits()
        {
            _count=0;
            gameObject.SetActive(false);
        }

        internal void Burst(Vector2 point,float time,int actor,float side,bool heavy,bool critical,bool dense)
        {
            int index=_count;
            for (int i=0;i<_count;i++)
            {
                if (_hits[i].Actor!=actor && (_hits[i].Point-point).sqrMagnitude>25*25) continue;
                if (_hits[i].Critical && !critical) return;
                index=i;
                break;
            }
            if (index==_hits.Length)
            {
                if (!critical) return;
                for (int i=0;i<_count;i++)
                    if (!_hits[i].Critical) { index=i; break; }
                if (index==_hits.Length) return;
            }
            if (index==_count) _count++;
            _hits[index]=new Hit
            {
                Point=point, Start=time, Duration=heavy ? .24f : .18f, Side=side, Actor=actor,
                Scale=(critical ? 1.36f : heavy ? 1.1f : .88f)*(dense ? .76f : 1),
                Critical=critical, Dense=dense
            };
            _now=time;
            gameObject.SetActive(true);
            SetVerticesDirty();
        }

        internal void Advance(float time)
        {
            if (time==_now) return;
            _now=time;
            for (int i=_count-1;i>=0;i--)
                if (time-_hits[i].Start>=_hits[i].Duration) _hits[i]=_hits[--_count];
            if (_count==0) gameObject.SetActive(false);
            else SetVerticesDirty();
        }

        private static void Shard(VertexHelper mesh,Vector2 center,Vector2 axis,Vector2 cross,Color32 color)
        {
            int first=mesh.currentVertCount;
            mesh.AddVert(center-axis,color,Vector2.zero);
            mesh.AddVert(center+cross,color,Vector2.zero);
            mesh.AddVert(center+axis,color,Vector2.zero);
            mesh.AddVert(center-cross,color,Vector2.zero);
            mesh.AddTriangle(first,first+1,first+2);
            mesh.AddTriangle(first,first+2,first+3);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            for (int i=0;i<_count;i++)
            {
                var hit=_hits[i];
                float t=Mathf.Clamp01((_now-hit.Start)/hit.Duration);
                float flash=hit.Scale*Mathf.Max(0,1-t*2.25f);
                byte opacity=(byte)(255*(1-t*t));
                var bright=new Color32(255,251,222,opacity);
                var tint=hit.Side<0 ? new Color32(255,115,112,opacity) :
                    hit.Critical ? new Color32(255,153,48,opacity) : new Color32(255,212,100,opacity);
                if (flash>0)
                {
                    var axis=new Vector2(.81f*hit.Side,.59f)*flash;
                    var normal=Vector2.Perpendicular(axis);
                    Shard(mesh,hit.Point,axis*22,normal*6,tint);
                    Shard(mesh,hit.Point,normal*17,axis*5,tint);
                    Shard(mesh,hit.Point,axis*18,normal*3,bright);
                    Shard(mesh,hit.Point,normal*14,axis*3,bright);
                }
                int fragments=hit.Critical ? 6 : hit.Dense ? 2 : 4;
                for (int j=0;j<fragments;j++)
                {
                    // Alternate the fan by target so adjacent hits do not look mirrored.
                    float angle=(j-1)*1.14f+(hit.Actor%5)*.17f;
                    var dir=new Vector2(Mathf.Cos(angle)*hit.Side,Mathf.Sin(angle));
                    var p=hit.Point+dir*(6+(32+j*2)*t)*hit.Scale+Vector2.down*(10*t*t);
                    float size=hit.Scale*(1-t);
                    Shard(mesh,p,dir*(6*size),Vector2.Perpendicular(dir)*(3*size),j%2==0 ? bright : tint);
                }
            }
        }
    }
}
