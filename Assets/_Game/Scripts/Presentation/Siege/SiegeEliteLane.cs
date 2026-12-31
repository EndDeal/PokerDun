using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // A rectangular region in game coordinates is a parallelogram on the castle floor.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeEliteLane : MaskableGraphic
    {
        private Vector2 _a,_b,_c,_d;
        private int _state;
        private float _age;

        internal void Configure(Vector2 a,Vector2 b,Vector2 c,Vector2 d,int state)
        {
            Vector2 mid=(a+c)*.5f;
            rectTransform.anchoredPosition=new Vector2(mid.x-800,450-mid.y);
            rectTransform.sizeDelta=Vector2.Max(Vector2.Max(a,b),Vector2.Max(c,d))-
                Vector2.Min(Vector2.Min(a,b),Vector2.Min(c,d));
            Vector2 Local(Vector2 p) => new(p.x-mid.x,mid.y-p.y);
            _a=Local(a);
            _b=Local(b);
            _c=Local(c);
            _d=Local(d);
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
            Vector2 n=Vector2.Perpendicular(b-a).normalized*(width*.5f);
            Quad(mesh,a+n,b+n,b-n,a-n,tint);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            bool ice=_state<0, warning=_state==0;
            var edge=ice ? new Color32(97,223,255,255) : new Color32(255,92,79,255);
            var light=ice ? new Color32(228,255,255,255) : new Color32(255,230,157,255);
            var shadow=new Color32(42,13,37,214);
            var fill=ice ? new Color32(68,189,255,78) : new Color32(211,38,55,102);
            Quad(mesh,_a,_b,_c,_d,fill);
            Line(mesh,_a,_b,7,shadow);
            Line(mesh,_d,_c,7,shadow);
            Line(mesh,_a,_b,3,edge);
            Line(mesh,_d,_c,3,edge);
            Line(mesh,_a,_d,3,edge);
            Line(mesh,_b,_c,3,edge);
            Vector2 start=(_a+_d)*.5f, end=(_b+_c)*.5f;
            Vector2 tangent=(end-start).normalized, across=(_d-_a).normalized;
            if (warning || ice)
            {
                int n=Mathf.Max(1,Mathf.RoundToInt((end-start).magnitude/48));
                for (int j=0;j<n;j++)
                {
                    Vector2 p=Vector2.Lerp(start,end,(j+.5f)/n);
                    if (ice)
                    {
                        // Frozen attacks fragment in place without a travelling blade.
                        Vector2 arm=(tangent+across)*(5+8*_age);
                        Vector2 cross=Vector2.Perpendicular(arm);
                        Line(mesh,p-arm,p+arm,3,light);
                        Line(mesh,p-cross,p+cross,3,light);
                    }
                    else
                    {
                        Vector2 tip=p+tangent*5, tail=p-tangent*5;
                        Line(mesh,tail-across*10,tip,4,light);
                        Line(mesh,tip,tail+across*10,4,light);
                    }
                }
                return;
            }
            // Warm core with a short trailing edge. Both arms of the cross fire together.
            float reach=Mathf.Clamp01(.15f+_age*2.5f);
            Vector2 blade=Vector2.Lerp(start,end,reach);
            Vector2 tailPoint=Vector2.Lerp(start,end,Mathf.Clamp01((_age-.34f)*1.7f));
            Line(mesh,tailPoint,blade,22,edge);
            Line(mesh,tailPoint,blade,12,light);
            Line(mesh,tailPoint,blade,5,new Color32(255,255,240,255));
        }
    }
}
