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

        // A pointed facet with a hot leading edge. All effects share the graphic's UI material.
        private static void Facet(VertexHelper mesh,Vector2 root,Vector2 tip,float width,Color rim,Color core)
        {
            int n=mesh.currentVertCount;
            var shoulder=Vector2.Lerp(root,tip,.36f);
            var side=Vector2.Perpendicular((tip-root).normalized)*(.5f*width);
            mesh.AddVert(root,rim,Vector2.zero);
            mesh.AddVert(shoulder+side,rim,Vector2.zero);
            mesh.AddVert(tip,core,Vector2.zero);
            mesh.AddVert(shoulder-side,rim,Vector2.zero);
            mesh.AddTriangle(n,n+1,n+2);
            mesh.AddTriangle(n,n+2,n+3);
        }

        private static Color Fade(Color ink,float strength)
        {
            ink.a*=strength;
            return ink;
        }

        private static void Glint(VertexHelper mesh,Vector2 at,float size,Color ink,Color light)
        {
            var height=Vector2.up*size;
            var span=Vector2.right*(size*.76f);
            Facet(mesh,at-height,at+height,size*.6f,ink,light);
            Facet(mesh,at-span,at+span,size*.49f,ink,light);
            var core=Vector2.right*(size*.18f);
            Segment(mesh,at-core,at+core,size*.42f,light);
        }

        private static void Pixel(VertexHelper mesh,Vector2 at,float size,Color c)
        {
            var center=new Vector2(Mathf.Round(at.x),Mathf.Round(at.y));
            var half=Vector2.right*(size*.5f);
            Segment(mesh,center-half,center+half,size,c);
        }

        // Shared joins keep translucent rings continuous and leave room for the inner edge.
        private static void Halo(VertexHelper mesh,Vector2 at,float radius,float flatten,float width,Color ink)
        {
            const int steps=24;
            var arm=Vector2.right;
            for (int i=0;i<=steps;i++)
            {
                var direction=new Vector2(arm.x,arm.y*flatten);
                int n=mesh.currentVertCount;
                mesh.AddVert(at+direction*(radius+width*.5f),ink,Vector2.zero);
                mesh.AddVert(at+direction*(radius-width*.5f),ink,Vector2.zero);
                if (i>0)
                {
                    mesh.AddTriangle(n-2,n-1,n);
                    mesh.AddTriangle(n,n-1,n+1);
                }
                // Rotate by 15 degrees.
                arm=new Vector2(.9659258f*arm.x-.258819f*arm.y,.258819f*arm.x+.9659258f*arm.y);
            }
        }

        // Short wash of reflected light under the contact point. No screen-wide flash
        // or bloom dependency, and no extra object per strike.
        private static void LightPool(VertexHelper mesh,Vector2 center,Color tint,float radius,float depth)
        {
            int start=mesh.currentVertCount;
            mesh.AddVert(center,tint,Vector2.zero);
            tint.a=0;
            var direction=Vector2.right;
            for (int i=0;i<=16;i++)
            {
                mesh.AddVert(center+new Vector2(direction.x*radius,direction.y*depth),tint,Vector2.zero);
                if (i>0) mesh.AddTriangle(start,start+i+1,start+i);
                direction=new Vector2(.92388f*direction.x-.382683f*direction.y,
                    .382683f*direction.x+.92388f*direction.y);
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float t=Mathf.Clamp01(_time/_duration);
            Color tint=color;
            tint.a=1-t*t;
            if (_kind is "leap" or "charge" or "protect")
            {
                TacticTrail(mesh,t,tint);
                return;
            }
            if (IsSignature)
            {
                float radius=78+60*t;
                float flash=(1-t)*(1-t);
                LightPool(mesh,_b+Vector2.down*20,Fade(tint,.59f*flash),radius,radius*.64f);
                if (_kind!="chain" && (_b-_a).sqrMagnitude>3500)
                    LightPool(mesh,_a+Vector2.down*20,Fade(tint,.54f*flash),75,46);
                DrawSignature(mesh,t,tint);
                return;
            }
            if (_kind is "breath" or "cleave" or "area")
                LightPool(mesh,_b+Vector2.down*18,Fade(tint,.32f*(1-t)),86+54*t,48);
            var light=new Color(1,.97f,.8f,tint.a);
            float spread=t*(2-t);
            float decay=1-t;
            void Stroke(Vector2 p,Vector2 q,float width,Color c) => Segment(mesh,p,q,width,c);
            Vector2 Ray(float angle) => new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            if (_kind=="breath")
            {
                var start=Vector2.MoveTowards(_a,_b,25);
                var axis=(_b-_a).normalized;
                var normal=Vector2.Perpendicular(axis);
                var ember=new Color(1,.26f,.075f,tint.a);
                for (int j=-3;j<=3;j++)
                {
                    float pulse=Mathf.Sin(12*t+4*j);
                    var tip=_b+axis*(14+13*pulse+30*t)+normal*(j*(8+8*spread));
                    var root=Vector2.Lerp(start,tip,t*t*.88f);
                    var mid=Vector2.Lerp(root,tip,.55f)+normal*(pulse*6);
                    Facet(mesh,root,tip,23,Fade(ember,.58f),ember);
                    Facet(mesh,mid,tip,16,tint,light);
                    Pixel(mesh,tip+Vector2.up*(12+24*spread),6*decay,light);
                }
                Facet(mesh,Vector2.Lerp(start,_b,t*t),_b,20,tint,light);
                return;
            }
            if (_kind=="cleave")
            {
                float reach=Mathf.Min(1,.38f+2.8f*t);
                var edge=new Color(1,.36f,.12f,tint.a);
                Vector2 Arc(float u,float radius) => _b+new Vector2(-radius*Mathf.Sin(u*Mathf.PI),
                    89*Mathf.Cos(u*Mathf.PI));
                for (int i=0;i<15;i++)
                {
                    float a=reach*i/15, b=reach*(i+1)/15;
                    float radius=49+36*spread;
                    var p=Arc(a,radius);
                    var q=Arc(b,radius);
                    float width=2+Mathf.Sin((i+.5f)*Mathf.PI/15)*(15*decay+5);
                    Stroke(Arc(a,radius-15),Arc(b,radius-15),width*1.7f,Fade(edge,.38f));
                    Stroke(p,q,width+5,edge);
                    Stroke(p,q,width,tint);
                    Stroke(p,q,width*.43f,light);
                    if (i%3==1) Pixel(mesh,Arc(b,radius+8+28*spread),6*decay,light);
                }
                Glint(mesh,Arc(reach,49+36*spread),17*decay,tint,light);
                return;
            }
            if (_kind=="lance")
            {
                Vector2 p=Vector2.Lerp(_a,_b,Mathf.Clamp01(t*3.8f));
                var core=new Color(1,.98f,.8f,tint.a);
                var step=(_b-_a).normalized;
                var tail=Vector2.Lerp(_a,p,t*t);
                Stroke(tail,p,decay*32,Fade(tint,.32f));
                Stroke(tail,p,decay*13,tint);
                Stroke(tail,p,decay*6,core);
                Facet(mesh,p-step*82,p+step*12,28*decay,tint,core);
                for (int i=-1;i<=1;i+=2)
                {
                    var wing=p-step*58+Vector2.Perpendicular(step)*i*24;
                    Facet(mesh,wing,p,10,tint,core);
                    Facet(mesh,wing-step*54,wing,5,Fade(tint,.15f),tint);
                }
                Glint(mesh,p,20*decay,tint,core);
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
                    var tail=Vector2.Lerp(center-slice,tip,t*t*.55f);
                    Facet(mesh,tail,tip,53*decay,Fade(tint,.22f),tint);
                    Facet(mesh,tail,tip,26*decay,tint,light);
                    Stroke(tail,tip,5*decay,light);
                    var normal=Vector2.Perpendicular(direction);
                    for (int j=-2;j<=2;j++)
                        Pixel(mesh,center+direction*(j*31)+normal*((j%2==0 ? 1 : -1)*(11+27*spread)),6*decay,light);
                    Glint(mesh,tip,17*decay,tint,light);
                }
                if (final) Halo(mesh,_b,28+58*spread,1,6*decay,tint);
                return;
            }
            if (_kind=="potionLightning")
            {
                Vector2 last=_a;
                for(int k=1;k<=5;k++)
                {
                    Vector2 next=Vector2.Lerp(_a,_b,k*.2f);
                    if (k<5) next.x+=k%2==0 ? -13 : 11;
                    Stroke(last,next,12*decay+2,tint);
                    Stroke(last,next,5*decay,light);
                    if (k==2 || k==4) Facet(mesh,next,next+new Vector2(-16,-13),5,tint,light);
                    last=next;
                }
                Glint(mesh,_b,17*decay,tint,light);
                return;
            }
            if (_kind is "potionHeal" or "potionFrost" or "potionFire" or "potionAcid")
            {
                if (_kind=="potionHeal")
                {
                    var center=_b+Vector2.up*(14+35*t);
                    Stroke(center-Vector2.up*12,center+Vector2.up*12,8,tint);
                    Stroke(center-Vector2.right*12,center+Vector2.right*12,8,tint);
                    Pixel(mesh,center,6,light);
                    Pixel(mesh,center+new Vector2(-13,13*spread),5*decay,light);
                    Pixel(mesh,center+new Vector2(14,-13*spread),5*decay,light);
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
                    Facet(mesh,p,p+dir*(ice ? 29 : fire ? 37 : 10),fire ? 14 : 9,tint,light);
                    if (ice)
                        for(int j=-1;j<=1;j+=2)
                            Stroke(p+axis*23,p+axis*15+Vector2.Perpendicular(axis)*8*j,4,tint);
                }
                return;
            }
            if (_kind=="royalBolt")
            {
                // The staff leaves a blue diamond at the source. Each trailing mote follows
                // the same trajectory, so it never suggests a second target.
                var dir=(_b-_a).normalized;
                var normal=Vector2.Perpendicular(dir);
                var head=Vector2.Lerp(_a,_b,t*1.38f);
                // An inward red arrowhead identifies hostile fire even on a blue spell.
                var point=head+dir*13;
                for(int side=-1;side<=1;side+=2)
                {
                    var wing=head-dir*2+normal*(side*12);
                    Stroke(wing,point,10,Fade(new Color(.15f,.04f,.14f),tint.a));
                    Stroke(wing,point,6,new Color(1,.42f,.36f,tint.a));
                }
                var blue=new Color(.22f,.39f,1,tint.a);
                var tail=Vector2.Lerp(_a,_b,Mathf.Max(0,t*1.38f-.31f));
                LightPool(mesh,head,Fade(blue,.62f),39,32);
                Facet(mesh,tail,head+dir*9,14,Fade(blue,.08f),tint);
                Facet(mesh,Vector2.Lerp(tail,head,.52f),head+dir*9,6,tint,light);
                for(int side=-1;side<=1;side+=2)
                {
                    var p=_a+normal*(side*16*decay);
                    Stroke(_a-dir*13,p,3*decay,tint);
                    Stroke(p,_a+dir*13,3*decay,light);
                    Pixel(mesh,Vector2.Lerp(tail,head,side<0 ? .35f : .63f)+normal*side*9,5*decay,tint);
                }
                Glint(mesh,head,12,tint,light);
                return;
            }
            if (_kind=="royalBomb")
            {
                var red=new Color(1,.27f,.11f,tint.a);
                // This is a fading trail from the shot, not a second delayed impact.
                var prior=_a;
                for(int i=1;i<=12;i++)
                {
                    float u=i/12f;
                    var next=Vector2.Lerp(_a,_b,u)+Vector2.up*(u*(1-u)*152);
                    Stroke(prior,next,7,Fade(red,decay*.68f));
                    if (i%2==0) Stroke(Vector2.Lerp(prior,next,.15f),next,4,Fade(light,decay));
                    prior=next;
                }
                Glint(mesh,_a,27*decay,red,light);
                LightPool(mesh,_b,Fade(red,.75f*decay),92,64);
                Halo(mesh,_b+Vector2.down*11,13+42*spread,.44f,8*decay,red);
                Halo(mesh,_b+Vector2.down*11,10+40*spread,.44f,4*decay,light);
                for(int i=0;i<7;i++)
                {
                    var dir=Ray(.27f+i*.898f);
                    var tip=_b+dir*(18+40*spread)+Vector2.up*(44*t-52*t*t);
                    var tail=tip-dir*decay*(i%2==0 ? 34 : 23);
                    Facet(mesh,tail,tip,15*decay,red,tint);
                    Facet(mesh,tail,tip,7*decay,tint,light);
                    Pixel(mesh,tip+dir*8,6*decay,light);
                }
                return;
            }
            if (_kind=="bolt")
            {
                var tip=Vector2.Lerp(_a,_b,t+.35f);
                var tail=Vector2.Lerp(_a,_b,t);
                Facet(mesh,tail,tip,9,tint,light);
                Glint(mesh,tip,9*(1-t*t),tint,light);
                return;
            }
            if (_kind=="revive")
            {
                var p=_a+Vector2.up*(23*t);
                Halo(mesh,_a-Vector2.up*20,20+33*spread,.46f,7*decay,tint);
                Stroke(p-Vector2.up*23,p+Vector2.up*23,11,tint);
                Stroke(p-Vector2.right*23,p+Vector2.right*23,11,tint);
                Stroke(p-Vector2.up*18,p+Vector2.up*18,5,light);
                Stroke(p-Vector2.right*18,p+Vector2.right*18,5,light);
                for (int j=-1;j<=1;j+=2)
                    Glint(mesh,p+new Vector2(j*29,j*11+16*spread),10*decay,tint,light);
                return;
            }
            if (_kind=="combo")
            {
                for(int j=-1;j<2;j++)
                {
                    var p=_b+new Vector2(13*j,8*j);
                    var slash=new Vector2(20,-29);
                    var root=p-slash*decay;
                    Facet(mesh,root,p+slash,11,tint,light);
                    Stroke(root,p+slash,3,light);
                }
                return;
            }
            float flatten=_kind=="area" ? .46f : 1;
            float impactRadius=24+39*spread;
            Halo(mesh,_b,impactRadius,flatten,9*decay,tint);
            Halo(mesh,_b,impactRadius-5,flatten,3*decay,light);
            for(int i=0;i<6;i++)
            {
                var v=Ray(i*Mathf.PI/3+.17f);
                v.y*=flatten;
                Pixel(mesh,_b+v*(impactRadius+12*spread),5*decay,i%2==0 ? light : tint);
            }
        }
    }
}
