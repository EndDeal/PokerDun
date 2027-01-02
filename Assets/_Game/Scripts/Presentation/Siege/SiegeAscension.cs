using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // A single mesh under the actors. Pose and ground response use the same clock
    // even when a frame is missed or the player skips the hand preview.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeAscension : MaskableGraphic
    {
        private int _clan;
        private bool _royal;
        private float _age, _opacity;
        private static readonly Color32 Ink=new(30,16,46,238);
        private static readonly Color32 Ember=new(246,112,48,255), Sun=new(255,223,124,255);
        private static readonly Color32 Ice=new(176,255,244,255), Frost=new(56,205,226,247);

        internal void Prepare(int clan,bool royal)
        {
            raycastTarget=false;
            _clan=clan;
            _royal=royal;
        }

        // Return a displacement of the featured sprite only. The last two frames of
        // each Units strip are the original wind-up and strike. Idle resumes before travel.
        internal Vector2 Sample(float seconds,out int pose)
        {
            float impact=_clan switch { 0=>.27f, 1=>.41f, 2=>.32f, _=>.36f };
            _age=seconds-impact;
            _opacity=1-Mathf.SmoothStep(0,1,(seconds-.50f)/.23f);
            pose=_age<-.14f || _age>.13f ? -1 : _age<0 ? 2 : 3;
            SetVerticesDirty();
            switch (_clan)
            {
                case 0:
                    // A low spring forwards and a short braking step.
                    float leap=Mathf.Clamp01(1+_age/.19f);
                    float brake=Mathf.SmoothStep(0,1,_age/.18f);
                    return new Vector2(-55+84*leap-17*brake,92*leap*(1-leap));
                case 1:
                    // Float out of the floor. The staff and sparks crest together.
                    float drift=Mathf.SmoothStep(0,1,seconds/.46f);
                    return new Vector2(6*Mathf.Sin(drift*Mathf.PI),
                        -32+51*drift-16*Mathf.SmoothStep(0,1,_age/.34f));
                case 2:
                    // Accelerate into the stone. The recoil ends with the first bounce.
                    float fall=Mathf.Clamp01(seconds/impact);
                    float bounce=Mathf.Clamp01(_age/.14f);
                    return new Vector2(21,43*(1-fall*fall)+19*bounce*(1-bounce));
                default:
                    // Lift as the shadow opens, settle on the downward stroke.
                    float lift=Mathf.SmoothStep(0,1,seconds/.23f);
                    return new Vector2(_royal ? 13 : 4,20*lift*(1-Mathf.SmoothStep(0,1,(_age+.13f)/.18f)));
            }
        }

        private void Block(VertexHelper v,float x,float y,float w,float h,Color32 color)
        {
            color.a=(byte)(color.a*_opacity);
            float left=Mathf.Round(x), bottom=Mathf.Round(y);
            int k=v.currentVertCount;
            v.AddVert(new Vector2(left,bottom),color,Vector2.zero);
            v.AddVert(new Vector2(left,bottom+h),color,Vector2.zero);
            v.AddVert(new Vector2(left+w,bottom+h),color,Vector2.zero);
            v.AddVert(new Vector2(left+w,bottom),color,Vector2.zero);
            v.AddTriangle(k,k+1,k+2);
            v.AddTriangle(k,k+2,k+3);
        }

        private void Claws(VertexHelper v)
        {
            // One rake on the leading side. The three cuts land a frame apart.
            for (int i=0;i<3;i++)
            {
                float sweep=(_age+.055f-i*.029f)/.13f;
                for (int j=0;j<16;j++)
                {
                    float t=j/15f;
                    if (t>sweep || t<(sweep-1.62f)*.72f) continue;
                    float x=116+i*29-21*t-48*t*t;
                    float y=162-i*7-j*7;
                    float w=4+4*Mathf.Round(9*t*(1-t));
                    Block(v,x-3,y-2,w+6,9,Ink);
                    Block(v,x,y,w,7,new Color32(244,75,61,255));
                    Block(v,x+w-4,y,4,7,new Color32(255,235,167,255));
                }
            }
        }

        private void Wisps(VertexHelper v)
        {
            // Uneven spacing keeps the pale fire clear of the lich's own crown.
            for (int i=0;i<3;i++)
            {
                int side=i==1 ? 1 : -1;
                float u=Mathf.Clamp01((_age+.32f-i*.072f)/.57f);
                if (u<=0) continue;
                float phase=u*7+i*2;
                float x=side*(65+u*54+i*10+Mathf.Sin(phase)*14);
                float y=8+u*(i==2 ? 85 : 147);
                float size=(i==2 ? 3 : 4)*Mathf.Min(1,u*4);
                Block(v,x-6*size,y-4*size,12*size,10*size,new Color32(56,218,239,43));
                for(int j=0;j<9;j++)
                {
                    float w=j==0 ? 2 : j<4 ? 3 : 1+(8-j)*.4f;
                    float dx=Mathf.Sin(phase+j*.59f)*j*.33f;
                    float h=y+j*size;
                    Block(v,x+(dx-w-1)*size,h,2*(w+1)*size,size,new Color32(28,109,159,230));
                    Block(v,x+(dx-w)*size,h,2*w*size,size,Frost);
                    if(j<5) Block(v,x+(dx-1)*size,h,2*size,size,Ice);
                }
                Block(v,x+Mathf.Sin(phase)*11,y-13,5,5,Frost);
                Block(v,x-Mathf.Cos(phase)*9,y-22,4,4,Ice);
            }
        }

        // Broken stone follows the course of the bridge. Stagger the branch
        // points so the two fractures never mirror one another.
        private static readonly Vector2[] West={
            new(-6,0),new(-48,-14),new(-76,-9),new(-108,-25),new(-126,-23),new(-168,-37)
        };
        private static readonly Vector2[] East={
            new(4,1),new(32,-7),new(69,-5),new(91,-14),new(102,-25),new(131,-21),new(178,-31)
        };
        private static readonly Vector2[] WestFork={new(-76,-9),new(-89,8),new(-116,10),new(-138,21)};
        private static readonly Vector2[] EastFork={new(91,-14),new(117,1),new(139,2),new(162,13)};

        private void Crack(VertexHelper v,Vector2[] path,float end)
        {
            for (int i=1;i<path.Length;i++)
            {
                var a=path[i-1];
                var b=path[i];
                int count=Mathf.CeilToInt(Mathf.Abs(b.x-a.x)/5);
                for (int j=0;j<count;j++)
                {
                    var p=Vector2.Lerp(a,b,j/(float)count);
                    if (Mathf.Abs(p.x)>end) return;
                    float y=3*Mathf.Round(p.y/3);
                    bool hot=Mathf.Abs(p.x)<100;
                    Block(v,p.x-3,y-5,7,hot ? 10 : 7,Ink);
                    Block(v,p.x-2,y-2,5,hot ? 5 : 3,hot ? Sun : Ember);
                }
            }
        }

        private void Fracture(VertexHelper v)
        {
            if (_age<0) return;
            float end=180*Mathf.Clamp01(_age/.105f);
            Crack(v,West,end);
            Crack(v,East,end);
            Crack(v,WestFork,end);
            Crack(v,EastFork,end);
            for (int side=-1;side<=1;side+=2)
            {
                for (int i=0;i<4;i++)
                {
                    float t=Mathf.Clamp01(_age/(.24f+.038f*i+side*.018f));
                    float x=side*(59+t*(121-19*i));
                    float y=4*t*(1-t)*(27+18*i+side*8)-7;
                    float size=(i%2==0 ? 9 : 6)*(1-t*.54f);
                    Block(v,x-size,y,3*size,2*size,Ink);
                    Block(v,x-size,y+size,2*size,2*size,new Color32(120,73,75,255));
                    Block(v,x-size,y+2*size,2*size,size,Ember);
                }
            }
        }

        private void WingShadow(VertexHelper v)
        {
            // A single low, translucent silhouette, shortening as the wings fold.
            float spread=Mathf.SmoothStep(0,1,(_age+.32f)/.24f);
            float fold=Mathf.SmoothStep(0,1,(_age+.025f)/.34f);
            float span=spread*(1-.84f*fold);
            if (span<=0) return;
            for (int side=-1;side<=1;side+=2)
            {
                for (int i=0;i<32;i++)
                {
                    float t=i/31f;
                    float arch=Mathf.Sin(t*Mathf.PI);
                    float top=34+span*(t*105+arch*61)-fold*46*t;
                    float notch=Mathf.Repeat(t*3,1);
                    float depth=span*(21+arch*(107-258*notch*(1-notch)))*(1-t*t);
                    float x=Mathf.Round(21+i*6*span);
                    float width=Mathf.Round(21+(i+1)*6*span)-x;
                    if (width<1) continue;
                    float y=4*Mathf.Round(top/4);
                    float left=side<0 ? -x-width : x;
                    Block(v,left,y-depth,width,depth,new Color32(27,9,53,205));
                    Block(v,left,y,width,5,new Color32(138,78,187,210));
                }
            }
        }

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            if (_opacity<=0) return;
            switch (_clan)
            {
                case 0: Claws(v); break;
                case 1: Wisps(v); break;
                case 2: Fracture(v); break;
                default: WingShadow(v); break;
            }
        }
    }
}
