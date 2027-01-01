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
            public bool Critical, Heavy, Dense, Final;
        }

        private readonly Hit[] _hits=new Hit[12];
        private int _count;
        private float _now;

        internal void ClearHits()
        {
            _count=0;
            gameObject.SetActive(false);
        }

        internal void Burst(Vector2 point,float time,int actor,float side,bool heavy,bool critical,bool dense,bool final)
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
                Critical=critical, Heavy=heavy, Dense=dense, Final=final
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
                if (time-_hits[i].Start>=(_hits[i].Final ? .37f : _hits[i].Duration)) _hits[i]=_hits[--_count];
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
                if (hit.Final)
                {
                    // The unit has left the simulation. Let the last few pixels drift free.
                    float age=Mathf.Clamp01((_now-hit.Start)/.37f);
                    var dust=hit.Side<0 ? new Color32(147,218,255,255) : new Color32(255,185,90,255);
                    dust.a=(byte)(226*(1-age*age));
                    for (int j=0;j<(hit.Dense ? 4 : 7);j++)
                    {
                        float x=((j*13+hit.Actor)%7-3)*(4+age*7);
                        float y=-9+(j%3)*9+age*(19+7*j);
                        var corner=Vector2.one*(1-age)*(j%2==0 ? 5 : 3);
                        Shard(mesh,hit.Point+new Vector2(x,y),corner,Vector2.Perpendicular(corner),dust);
                    }
                }
                float t=Mathf.Clamp01((_now-hit.Start)/hit.Duration);
                if (t>=1) continue;
                float travel=t*(2-t);
                float flash=hit.Scale*Mathf.Max(0,1-t*1.93f);
                byte opacity=(byte)(255*(1-t*t));
                var bright=new Color32(255,251,222,opacity);
                var tint=hit.Side<0 ? new Color32(255,115,112,opacity) :
                    hit.Critical ? new Color32(255,153,48,opacity) : new Color32(255,212,100,opacity);
                var edge=hit.Side<0 ? new Color32(187,41,93,opacity) : new Color32(238,81,27,opacity);
                if (flash>0)
                {
                    // Two short cut directions so simultaneous hits do not form a repeating grid.
                    var axis=new Vector2(.81f*hit.Side,(hit.Actor&1)==0 ? .59f : -.59f)*flash;
                    var normal=Vector2.Perpendicular(axis);
                    float length=hit.Heavy ? 34 : 23;
                    Shard(mesh,hit.Point,axis*(length+3),normal*10,edge);
                    Shard(mesh,hit.Point,normal*21,axis*8,edge);
                    Shard(mesh,hit.Point,axis*length,normal*7,tint);
                    Shard(mesh,hit.Point,normal*19,axis*6,tint);
                    Shard(mesh,hit.Point,axis*(length-5),normal*4,bright);
                    Shard(mesh,hit.Point,normal*16,axis*3,bright);
                }
                if (hit.Critical && t>.17f)
                {
                    // A small afterglow appears beyond the contact as the first cut collapses.
                    float size=hit.Scale*Mathf.Max(0,1-Mathf.Abs(t-.42f)*3.75f);
                    var center=hit.Point+new Vector2(hit.Side*16,14+9*travel)*hit.Scale;
                    var vertical=Vector2.up*size;
                    var horizontal=Vector2.right*size;
                    Shard(mesh,center,vertical*17,horizontal*5,tint);
                    Shard(mesh,center,horizontal*13,vertical*4,tint);
                    Shard(mesh,center,vertical*13,horizontal*3,bright);
                    Shard(mesh,center,horizontal*9,vertical*2,bright);
                }
                int fragments=hit.Dense ? (hit.Critical ? 4 : 2) : hit.Critical ? 6 : 4;
                for (int j=0;j<fragments;j++)
                {
                    // Alternate the fan by target so adjacent hits do not look mirrored.
                    float angle=(j-1)*1.14f+(hit.Actor%5)*.17f;
                    var dir=new Vector2(Mathf.Cos(angle)*hit.Side,Mathf.Sin(angle));
                    var p=hit.Point+dir*(6+(32+j*2)*travel)*hit.Scale+Vector2.down*(14*t*t);
                    float size=hit.Scale*(1-t*t);
                    var across=Vector2.Perpendicular(dir);
                    if (hit.Heavy)
                    {
                        var trail=dir*(10*size);
                        Shard(mesh,p-trail,trail,across*(3*size),edge);
                    }
                    if (j%2==0)
                        Shard(mesh,p,dir*(8*size),across*(3*size),bright);
                    else
                    {
                        var pixel=new Vector2(Mathf.Round(p.x),Mathf.Round(p.y));
                        Shard(mesh,pixel,new Vector2(3,3)*size,new Vector2(-3,3)*size,tint);
                    }
                }
            }
        }
    }
}
