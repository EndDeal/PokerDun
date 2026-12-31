using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed partial class SiegeFlash : MaskableGraphic
    {
        private string _kind;
        private Vector2 _a, _b;
        private float _time, _duration;

        internal void Play(string kind,Vector2 from,Vector2 to,Color tint,float duration)
        {
            _kind=kind;
            _a=new Vector2(from.x-800,450-from.y);
            _b=new Vector2(to.x-800,450-to.y);
            color=tint;
            _time=0;
            _duration=duration;
            gameObject.SetActive(true);
            SetVerticesDirty();
        }

        private void Update()
        {
            _time+=Time.unscaledDeltaTime;
            if (_time>=_duration) gameObject.SetActive(false);
            else SetVerticesDirty();
        }

        private static void Segment(VertexHelper mesh,Vector2 p,Vector2 q,float width,Color c)
        {
            int n=mesh.currentVertCount;
            var offset=Vector2.Perpendicular((q-p).normalized)*width*.5f;
            mesh.AddVert(p+offset,c,Vector2.zero);
            mesh.AddVert(q+offset,c,Vector2.zero);
            mesh.AddVert(q-offset,c,Vector2.zero);
            mesh.AddVert(p-offset,c,Vector2.zero);
            mesh.AddTriangle(n,n+1,n+2);
            mesh.AddTriangle(n,n+2,n+3);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float t=Mathf.Clamp01(_time/_duration);
            Color tint=color;
            tint.a=1-t*t;
            if (IsSignature) { DrawSignature(mesh,t,tint); return; }
            void Stroke(Vector2 p,Vector2 q,float width,Color c) => Segment(mesh,p,q,width,c);
            Vector2 Ray(float angle) => new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            // Keep the signature arc and fire trail on the reused flash mesh, above the fight.
            // The old trail used 40-45 child Images for each attack.
            if (_kind=="cleave" || _kind=="breath")
            {
                float opacity=Mathf.Clamp01(1.35f*(1-_time/.34f));
                Color Trail(byte r,byte g,byte b,byte a=255) => new Color(r/255f,g/255f,b/255f,a/255f*opacity);
                if (_kind=="breath")
                {
                    var origin=_a+new Vector2(30,5);
                    for(int j=0;j<10;j++)
                    {
                        var p=Vector2.Lerp(origin,_b,j/10f);
                        var q=Vector2.Lerp(origin,_b,(j+1)/10f);
                        float width=6+2*j;
                        Stroke(p,q,width*1.85f,Trail(250,72,25,192));
                        Stroke(p,q,width*1.18f,Trail(255,150,38));
                        Stroke(p,q,width*.45f,Trail(255,244,173));
                        var spark=q+new Vector2(-10,(j%2==0 ? 1 : -1)*width*1.4f);
                        Stroke(spark-Vector2.right*3.5f,spark+Vector2.right*3.5f,7,Trail(255,198,68));
                    }
                }
                else
                {
                    Vector2 Arc(int n) => _b+new Vector2(-71*Mathf.Sin(.2f*n),90*Mathf.Cos(.2f*n));
                    for(int j=0;j<15;j++)
                    {
                        var p=Arc(j);
                        var q=Arc(j+1);
                        float width=2+Mathf.Sin(.21f*j)*10;
                        Stroke(p,q,width+8,Trail(252,112,51,147));
                        Stroke(p,q,width,Trail(255,230,133));
                        Stroke(p,q,width*.38f,Trail(255,255,255));
                    }
                }
            }
            if (_kind=="lance")
            {
                Vector2 p=Vector2.Lerp(_a,_b,Mathf.Clamp01(t*3.8f));
                var core=new Color(1,.98f,.8f,tint.a);
                Stroke(_a,p,(1-t)*28,tint);
                Stroke(_a,p,(1-t)*10,core);
                var step=(_b-_a).normalized;
                for (int i=-1;i<=1;i+=2)
                    Stroke(p,p-step*58+Vector2.Perpendicular(step)*i*24,7,core);
                return;
            }
            if (_kind is "sun1" or "sun2" or "sun3")
            {
                bool final=_kind=="sun3";
                for(int i=0;i<(final ? 2 : 1);i++)
                {
                    var direction=new Vector2(1,_kind=="sun2" || i==1 ? -1 : 1).normalized;
                    var center=_b-Vector2.down*19;
                    var slice=direction*(final ? 141 : 95);
                    var tip=Vector2.Lerp(center-slice,center+slice,Mathf.Clamp01(t*4));
                    Stroke(center-slice,tip,32*(1-t),tint);
                    Stroke(center-slice,tip,10*(1-t),new Color(1,.98f,.83f,tint.a));
                }
                return;
            }
            if (_kind=="potionLightning")
            {
                Vector2 last=_a;
                for(int k=1;k<=5;k++)
                {
                    Vector2 next=Vector2.Lerp(_a,_b,k*.2f);
                    if (k<5) next.x+=k%2==0 ? -13 : 11;
                    Stroke(last,next,11,tint);
                    Stroke(last,next,4,new Color(1,1,.87f,tint.a));
                    last=next;
                }
                return;
            }
            if (_kind is "potionHeal" or "potionFrost" or "potionFire" or "potionAcid")
            {
                if (_kind=="potionHeal")
                {
                    var center=_b+Vector2.up*(14+35*t);
                    Stroke(center-Vector2.up*12,center+Vector2.up*12,8,tint);
                    Stroke(center-Vector2.right*12,center+Vector2.right*12,8,tint);
                    return;
                }
                bool ice=_kind=="potionFrost";
                bool fire=_kind=="potionFire";
                int count=ice ? 6 : 10;
                for(int i=0;i<count;i++)
                {
                    var axis=Ray(i*Mathf.PI*2/count);
                    var p=_b+axis*(ice ? 5 : 12+28*t);
                    var dir=ice ? axis : fire ? (axis+Vector2.up*.6f) : Vector2.up;
                    Stroke(p,p+dir*(ice ? 29 : fire ? 37 : 7),fire ? 10 : 6,tint);
                    if (ice)
                        for(int j=-1;j<=1;j+=2)
                            Stroke(p+axis*23,p+axis*15+Vector2.Perpendicular(axis)*8*j,4,tint);
                }
                return;
            }
            if (_kind=="bolt")
            {
                Stroke(Vector2.Lerp(_a,_b,t),Vector2.Lerp(_a,_b,t+.35f),5,tint);
                return;
            }
            if (_kind=="breath")
            {
                for(int j=-3;j<=3;j++)
                {
                    var end=_b+new Vector2(24*t,j*(9+t*6));
                    var ember=tint;
                    ember.a*=.75f;
                    ember.g+=.17f*(3-Mathf.Abs(j));
                    Stroke(Vector2.Lerp(_a,end,t*t),Vector2.Lerp(_a,end,.4f+t),10,ember);
                }
                return;
            }
            if (_kind=="revive")
            {
                var p=_a+Vector2.up*(23*t);
                Stroke(p-Vector2.up*23,p+Vector2.up*23,10,tint);
                Stroke(p-Vector2.right*23,p+Vector2.right*23,10,tint);
                return;
            }
            if (_kind=="combo")
            {
                for(int j=-1;j<2;j++)
                {
                    var p=_b+new Vector2(13*j,8*j);
                    var slash=new Vector2(20,-29);
                    Stroke(p-slash*(1-t),p+slash,5,tint);
                }
                return;
            }
            bool king=_kind=="cleave";
            float radius=(king ? 72 : 35)*(1+t*.65f);
            for(int i=0;i<16;i++)
            {
                float angle=king ? 1.6f : 0;
                float step=(king ? 3.14f : Mathf.PI*2)/16;
                var v=Ray(angle+step*i)*radius;
                var w=Ray(angle+step*(i+1))*radius;
                if (_kind=="area") { v.y*=.46f; w.y*=.46f; }
                Stroke(_b+v,_b+w,(king ? 13 : 6)*(1-t*.8f),tint);
            }
        }
    }
}
