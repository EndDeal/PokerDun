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
            public Vector2 Point, Direction;
            public float Start, Duration, Scale, Side;
            public int Actor, Priority;
            public bool Critical, Heavy, Dense, Final, Compact;
        }

        private readonly Hit[] _hits=new Hit[12];
        private int _count;
        private float _now;

        internal void ClearHits()
        {
            _count=0;
            gameObject.SetActive(false);
        }

        internal void Burst(Vector2 point,float time,int actor,float side,bool heavy,bool critical,bool dense,bool final,
            Vector2 direction,bool compact,bool selected)
        {
            int index=_count, weakest=0;
            int priority=(selected ? 4 : 0)+(critical ? 3 : final ? 2 : heavy ? 1 : 0);
            for (int i=0;i<_count;i++)
            {
                if (_hits[i].Priority<_hits[weakest].Priority ||
                    _hits[i].Priority==_hits[weakest].Priority && _hits[i].Start<_hits[weakest].Start)
                    weakest=i;
                if (_hits[i].Actor!=actor && (_hits[i].Point-point).sqrMagnitude>25*25) continue;
                if (_hits[i].Priority>priority) return;
                index=i;
                break;
            }
            // Let contacts already on screen expire naturally when switching to 4x.
            if (index==_count && _count>=(compact ? 6 : _hits.Length))
            {
                if (_hits[weakest].Priority>=priority) return;
                index=weakest;
            }
            if (index==_count) _count++;
            _hits[index]=new Hit
            {
                Point=point, Direction=direction, Start=time, Side=side, Actor=actor, Priority=priority,
                Duration=heavy ? .24f : compact ? .13f : .18f, Compact=compact,
                Scale=(critical ? 1.36f : heavy ? 1.1f : .88f)*(compact && !selected ? .61f : dense ? .76f : 1),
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

        // Fallen allies leave a cool, rising wisp. Enemy armour breaks outwards in brass chips.
        // Both silhouettes stay above the footprint and share the same bounded contact mesh.
        private static void Finish(VertexHelper mesh,Hit hit,float age)
        {
            bool ally=hit.Side<0;
            float t=Mathf.Clamp01((age-.07f)/.30f);
            float spread=t*(2-t);
            float k=hit.Dense ? .68f : 1;
            byte alpha=(byte)(245*(1-t*t));
            var rim=ally ? new Color32(85,176,255,alpha) : new Color32(255,133,49,alpha);
            var light=ally ? new Color32(206,255,255,alpha) : new Color32(255,245,165,alpha);
            var origin=hit.Point+Vector2.up*(k*(ally ? 45 : 16)*spread);
            var axis=Vector2.up*(k*(1-t));
            var cross=Vector2.right*(k*(1-t));
            if (ally)
            {
                Shard(mesh,origin,axis*21,cross*10,rim);
                Shard(mesh,origin,axis*15,cross*5,light);
                Shard(mesh,origin,cross*15,axis*4,light);
            }
            else
            {
                for (int side=-1;side<=1;side+=2)
                {
                    var cut=(cross*side+axis*.68f);
                    var p=origin+Vector2.right*(side*k*(6+18*spread));
                    Shard(mesh,p,cut*14,Vector2.Perpendicular(cut)*5,rim);
                    Shard(mesh,p,cut*11,Vector2.Perpendicular(cut)*2,light);
                }
            }
            for (int j=0;j<(hit.Dense ? 4 : 7);j++)
            {
                float dx=((j+hit.Actor)%7-3)*(ally ? 6-4*t : 4+10*spread);
                float dy=(j%3)*6+(ally ? t*(18+j*3) : (105+j*5)*t-123*t*t);
                var p=hit.Point+new Vector2(Mathf.Round(dx*k),Mathf.Round(dy*k));
                var corner=(axis+cross)*(j%2==0 ? 5 : 3);
                Shard(mesh,p,corner,Vector2.Perpendicular(corner),j%2==0 ? light : rim);
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            for (int i=0;i<_count;i++)
            {
                var hit=_hits[i];
                if (hit.Final) Finish(mesh,hit,_now-hit.Start);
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
                    var axis=hit.Direction*flash;
                    var normal=Vector2.Perpendicular(axis);
                    float length=hit.Heavy ? 34 : 23;
                    if (hit.Heavy && !hit.Compact)
                    {
                        // The narrow tail points back to the striker. The white core
                        // lands at contact and the chips carry on in the same direction.
                        var tail=hit.Point-axis*29;
                        Shard(mesh,tail,axis*30,normal*5,edge);
                        Shard(mesh,tail,axis*26,normal*2,bright);
                    }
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
                    var center=hit.Point+(hit.Direction*16+Vector2.up*(14+9*travel))*hit.Scale;
                    var vertical=Vector2.up*size;
                    var horizontal=Vector2.right*size;
                    Shard(mesh,center,vertical*17,horizontal*5,tint);
                    Shard(mesh,center,horizontal*13,vertical*4,tint);
                    Shard(mesh,center,vertical*13,horizontal*3,bright);
                    Shard(mesh,center,horizontal*9,vertical*2,bright);
                }
                int fragments=hit.Compact ? (hit.Critical ? 3 : 1) : hit.Dense ? (hit.Critical ? 4 : 2) : hit.Critical ? 6 : 4;
                for (int j=0;j<fragments;j++)
                {
                    float angle=((j+.5f)/fragments-.5f)*2.6f+(hit.Actor%5-2)*.08f;
                    var dir=hit.Direction*Mathf.Cos(angle)+Vector2.Perpendicular(hit.Direction)*Mathf.Sin(angle);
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
