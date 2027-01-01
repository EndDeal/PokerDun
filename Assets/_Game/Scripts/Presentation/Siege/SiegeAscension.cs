using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // A single mesh below the units. No particle objects, materials or random stream.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeAscension : MaskableGraphic
    {
        private int _clan;
        private bool _royal;
        private float _time, _open;
        private Color32 _ink, _lit, _edge;
        private static readonly Color32 Outline=new(30,15,47,230), Star=new(255,250,196,255);
        private static readonly Color32 Gold=new(255,188,67,255);

        internal void Prepare(int clan,bool royal)
        {
            raycastTarget=false;
            _clan=clan;
            _royal=royal;
            (_ink,_edge,_lit)=clan switch
            {
                0=>(new Color32(107,28,56,235),new Color32(253,78,77,255),new Color32(255,192,95,255)),
                1=>(new Color32(22,58,89,235),new Color32(15,184,179,255),new Color32(154,255,211,255)),
                2=>(new Color32(93,34,51,235),new Color32(255,112,42,255),new Color32(255,221,116,255)),
                _=>(new Color32(58,20,107,235),new Color32(158,78,233,255),new Color32(255,150,233,255))
            };
        }

        internal void Sample(float seconds)
        {
            _time=seconds;
            _open=1-Mathf.Pow(1-Mathf.Clamp01(seconds/.40f),3);
            SetVerticesDirty();
        }

        private static void Quad(VertexHelper v,float x,float y,float w,float h,Color32 c)
        {
            int k=v.currentVertCount;
            v.AddVert(new Vector2(x,y),c,Vector2.zero);
            v.AddVert(new Vector2(x,y+h),c,Vector2.zero);
            v.AddVert(new Vector2(x+w,y+h),c,Vector2.zero);
            v.AddVert(new Vector2(x+w,y),c,Vector2.zero);
            v.AddTriangle(k,k+1,k+2);
            v.AddTriangle(k,k+2,k+3);
        }

        private static void Shine(VertexHelper v,float x,float y,float size,Color32 color)
        {
            Quad(v,x-size,y-2,size*2,4,color);
            Quad(v,x-2,y-size*1.5f,4,size*3,color);
            Quad(v,x-4,y-4,8,8,Star);
        }

        // The leading edge curls back in a different silhouette for each clan.
        // Draw each horizontal pixel step as a strip with a dark keyline and a lit bevel.
        private void Plume(VertexHelper v,int side,int layer)
        {
            float spread=(_royal ? 1 : .84f)*(_open*.86f+.14f);
            float lift=(.6f+.4f*_open);
            int count=(_royal ? 34 : 28)-layer*4;
            float dx=7*spread;
            for(int j=0;j<count;j++)
            {
                float t=j/(float)(count-1);
                float rise=Mathf.Sin(t*Mathf.PI);
                float baseY=39+(2-layer)*10;
                float y=baseY+(194-62*layer)*t;
                float w=4+rise*(33-3*layer);
                switch(_clan)
                {
                    case 0: // Wind-swept blades, with a forked spark at the tip.
                        y-=rise*(24+4*layer);
                        if (t>.48f && t<.62f) y-=15;
                        w*=.63f;
                        break;
                    case 1: // Plumes of ghost fire spiralling towards the portal.
                        y+=Mathf.Sin(t*6.28f+layer*.9f-_time*6)*rise*19;
                        w*=.9f+.23f*Mathf.Cos(t*11-_time*10);
                        break;
                    case 2: // Broken basalt spires, split by incandescent seams.
                        y-=rise*22;
                        if (t>.33f && t<.4f || t>.68f && t<.74f) continue;
                        w*=1.1f;
                        break;
                    default: // Hooked, scalloped bat wings.
                        y+=rise*52;
                        float hook=Mathf.Repeat(t*3,1);
                        w+=rise*32*(1-4*hook*(1-hook));
                        break;
                }
                float top=4*Mathf.Round((y*lift+_open*rise*Mathf.Sin(_time*10+layer)*4)/4);
                float low=top-4*Mathf.Max(2,Mathf.Round(w/4));
                float x=side*(38+j*dx);
                float width=side*(dx+.1f);
                Quad(v,x,low-4,width,top-low+8,Outline);
                Quad(v,x,low,width,top-low,_ink);
                Quad(v,x,top-8,width,8,_edge);
                Quad(v,x,top-3,width,4,_royal && layer==0 ? Gold : _lit);
                if (j>3 && j<count-3 && j%6!=0) Quad(v,x,low,width,3,_edge);
                if (j==count-1) Shine(v,x,top,layer==0 ? 10 : 6,_lit);
            }
        }

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            if (_time<=0) return;
            for(int side=-1;side<=1;side+=2)
            {
                int layers=_royal ? 3 : 2;
                for(int i=0;i<layers;i++) Plume(v,side,i);
                for(int i=0;i<7;i++)
                {
                    float t=Mathf.Repeat(_time*1.5f+i*.387f,1);
                    float x=side*(70+_open*(i*27+28*t));
                    float y=14+210*t;
                    float h=5+Mathf.Sin(t*Mathf.PI)*23;
                    Quad(v,x,y,4,h,i%2==0 ? _edge : _lit);
                    if (i%3==1) Shine(v,x,y+h,6,_royal ? Gold : _lit);
                }
            }
            if (!_royal) return;
            // Two halves of the crown's outer aureole, kept clear of the five suit stones.
            for(int i=0;i<70;i++)
            {
                float a=(i+_time*1.7f)*Mathf.PI*2/70;
                float x=Mathf.Cos(a)*170*_open;
                float y=126+Mathf.Sin(a)*119*_open;
                if (Mathf.Abs(x)<82) continue;
                if (i%7==0) Shine(v,x,y,9,Gold);
                else Quad(v,x-2,y-2,5,5,Gold);
            }
        }
    }
}
