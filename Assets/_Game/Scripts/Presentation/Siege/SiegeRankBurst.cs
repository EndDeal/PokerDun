using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // The entire fan is a single, non-interactive mesh behind the result panel.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeRankBurst : MaskableGraphic
    {
        private int _grade;
        private float _age;
        private Color _accent;
        private static readonly Color Sun=new Color32(255,205,91,255);
        private static readonly Color Core=new Color32(255,244,192,255);

        internal void Prepare(int grade, Color accent)
        {
            _grade=grade;
            _accent=accent;
            raycastTarget=false;
            Sample(0);
        }

        internal void Sample(float age)
        {
            if (age>1.85f && _age>1.85f) return;
            _age=age;
            SetVerticesDirty();
        }

        private static void Quad(VertexHelper v,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color inner,Color outer)
        {
            int n=v.currentVertCount;
            v.AddVert(a,inner,Vector2.zero);
            v.AddVert(b,inner,Vector2.zero);
            v.AddVert(c,outer,Vector2.zero);
            v.AddVert(d,outer,Vector2.zero);
            v.AddTriangle(n,n+1,n+2);
            v.AddTriangle(n,n+2,n+3);
        }

        private static Color Fade(Color c,float t)
        {
            c.a=Mathf.Clamp01(t);
            return c;
        }

        private static Vector2 Polar(float radians,float radius)
            => new Vector2(Mathf.Cos(radians)*radius,Mathf.Sin(radians)*radius*.61f);

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            if (_age<.27f || _age>1.85f) return;
            const float turn=2*Mathf.PI;
            int spokes=12+_grade*6;
            float t=Mathf.Clamp01((_age-.27f)/1.54f);
            float amount=Mathf.SmoothStep(0,1,t*13)*(1-t);
            for (int i=0;i<spokes;i++)
            {
                float a=i*turn/spokes+t*.11f;
                float r=310+_grade*46+Mathf.Sin(i*73.4f)*95+78*t;
                var c=i%3==0 ? Sun : _accent;
                float spread=(i%3==0 ? .038f : .016f)*(1-t*.55f);
                Quad(v,Polar(a-.01f,170),Polar(a+.01f,170),Polar(a+spread,r),Polar(a-spread,r),
                    Fade(c,amount*(.42f+.11f*_grade)),Fade(c,0));
                float z=(t-(i%5)*.031f)*1.21f;
                if (z<=0 || z>=1) continue;
                var pos=Polar(a,220+(r-194)*(1-(1-z)*(1-z)));
                float size=(i%4==0 ? 13 : 6)*Mathf.Sin(z*Mathf.PI)*(.65f+.08f*_grade);
                var h=Vector2.right*size;
                var up=Vector2.up*size;
                var color=Fade(i%2==0 ? Core : c,1-z*z);
                Quad(v,pos-up,pos-h*.24f,pos+up,pos+h*.24f,color,color);
                Quad(v,pos+h,pos-up*.24f,pos-h,pos+up*.24f,color,color);
            }
            int waves=_grade>=5 ? 3 : _grade>=3 ? 2 : 1;
            for (int n=0;n<waves;n++)
            {
                float w=(_age-.35f-.31f*n)/.68f;
                if (w<=0 || w>=1) continue;
                float radius=186+(244+_grade*41)*(1-(1-w)*(1-w));
                var color=Fade(n==0 ? Core : n==1 ? _accent : Sun,(1-w)*.92f);
                for(int i=0;i<56;i++)
                {
                    float a=i*turn/56, b=(i+1)*turn/56;
                    float width=(5+_grade)*(1-w);
                    Quad(v,Polar(a,radius-width),Polar(b,radius-width),Polar(b,radius),Polar(a,radius),color,color);
                }
            }
        }
    }
}
