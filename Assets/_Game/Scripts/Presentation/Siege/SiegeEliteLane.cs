using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // A rectangular region in game coordinates is a parallelogram on the castle floor.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeEliteLane : MaskableGraphic
    {
        internal const int Dodged=2;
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
            var edge=ice ? new Color32(97,223,255,255) : new Color32(255,104,75,255);
            var light=ice ? new Color32(228,255,255,255) : new Color32(255,230,157,255);
            bool missed=_state==Dodged && _age>=.20f;
            if (missed)
            {
                edge=new Color32(71,223,201,244);
                light=new Color32(211,255,240,255);
            }
            var shadow=new Color32(42,13,37,214);
            var fill=ice ? new Color32(68,189,255,68) : new Color32(224,29,57,90);
            if (missed) fill=new Color32(52,197,212,32);
            Quad(mesh,_a,_b,_c,_d,fill);
            // Inset the brighter bevel into the dangerous side of the exact projected boundary.
            var bevel=edge;
            bevel.a=69;
            var inset=(_d-_a)*.13f;
            Quad(mesh,_a,_b,_b+inset,_a+inset,bevel);
            Quad(mesh,_c,_d,_d-inset,_c-inset,bevel);
            Line(mesh,_a,_b,7,shadow);
            Line(mesh,_d,_c,7,shadow);
            Line(mesh,_a,_b,3,edge);
            Line(mesh,_d,_c,3,edge);
            Line(mesh,_a,_d,3,edge);
            Line(mesh,_b,_c,3,edge);
            Vector2 start=(_a+_d)*.5f, end=(_b+_c)*.5f;
            Vector2 tangent=(end-start).normalized, across=(_d-_a).normalized;
            var cap=tangent*16;
            Line(mesh,_a,_a+cap,4,light);
            Line(mesh,_b,_b-cap,4,light);
            Line(mesh,_d,_d+cap,4,light);
            Line(mesh,_c,_c-cap,4,light);
            if (warning || ice)
            {
                int n=Mathf.Clamp(Mathf.RoundToInt((end-start).magnitude/62),1,20);
                light.a=217;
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
                        Vector2 tip=p+tangent*8, tail=p-tangent*4;
                        Quad(mesh,tail-across*10,tip,tip-tangent*7,tail-across*5-tangent*4,light);
                        Quad(mesh,tip,tail+across*10,tail+across*5-tangent*4,tip-tangent*7,light);
                        var dot=tail-tangent*10;
                        Quad(mesh,dot+across*4,dot+tangent*4,dot-across*4,dot-tangent*4,edge);
                    }
                }
                return;
            }
            // Warm core with a short trailing edge. Both arms of the cross fire together.
            float reach=Mathf.Clamp01(.15f+_age*2.5f);
            Vector2 blade=Vector2.Lerp(start,end,reach);
            Vector2 tailPoint=Vector2.Lerp(start,end,Mathf.Clamp01((_age-.34f)*1.7f));
            var white=new Color32(255,255,240,255);
            var gold=new Color32(255,174,59,255);
            var span=blade-tailPoint;
            float length=span.magnitude;
            if (length<1) return;
            var shoulder=blade-tangent*Mathf.Min(52,length*.61f);
            var wing=(_d-_a)*(.41f*(1-Mathf.SmoothStep(0,1,(_age-.48f)*2)));
            Quad(mesh,tailPoint,shoulder+wing,blade,shoulder-wing,bevel);
            Line(mesh,tailPoint,shoulder,18,edge);
            Line(mesh,tailPoint,shoulder,10,light);
            Line(mesh,tailPoint,shoulder,4,white);
            for (int side=-1;side<=1;side+=2)
            {
                var fin=shoulder+wing*side;
                Quad(mesh,blade,fin,shoulder+wing*(.39f*side),shoulder,gold);
                Line(mesh,fin,blade,4,light);
                for (int i=1;i<=6;i++)
                {
                    float u=Mathf.Repeat(_age*1.82f+i*.157f+(side+1)*.04f,1);
                    var p=blade-span*u+wing*(side*(.36f+.14f*(i%4)));
                    var along=tangent*Mathf.Min(length*.05f,6+9*(1-u));
                    Quad(mesh,p-along,p+across*2,p+along,p-across*2,i%2==0 ? light : gold);
                }
            }
            Quad(mesh,blade,shoulder+wing*.38f,shoulder-tangent*5,shoulder-wing*.38f,white);
        }
    }
}
