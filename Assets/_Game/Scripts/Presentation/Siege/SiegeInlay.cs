using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // Hand-set insets share the default UI material. All ornaments sit below the item or card.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeInlay : MaskableGraphic
    {
        internal enum Motif { Crown, Table, Summon, Relic, Gate, Ribbon, ActionFace, Eclipse }
        private Motif _motif;
        private Color32 _trim;
        private Color32 _shade;
        private float _pixel;
        private static readonly Color32 Honey=new(248,181,81,255), Light=new(255,245,186,255),
            Shade=new(114,67,68,255), Ink=new(28,17,44,255);

        internal static void Place(RectTransform parent,Motif motif,float x,float y,float w,float h,Color tint)
        {
            var rect=(RectTransform)new GameObject(motif.ToString()+"Inlay",typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            rect.sizeDelta=new Vector2(w,h);
            rect.anchoredPosition=new Vector2(x-parent.sizeDelta.x*.5f,parent.sizeDelta.y*.5f-y);
            var tile=rect.gameObject.AddComponent<SiegeInlay>();
            tile.raycastTarget=false;
            tile._motif=motif;
            tile.color=tint;
        }

        // Fill and bevel are one graphic. Both follow the actual width after safe-area layout.
        internal static void Ribbon(RectTransform rect,Color face,Color trim)
        {
            var tile=rect.gameObject.AddComponent<SiegeInlay>();
            tile.raycastTarget=false;
            tile._motif=Motif.Ribbon;
            tile.color=face;
            tile._trim=trim;
        }

        internal static void ActionFace(RectTransform button,Color face,Color trim,Color shadow)
        {
            var rect=(RectTransform)new GameObject("ActionFace",typeof(RectTransform)).transform;
            rect.SetParent(button,false);
            rect.anchorMin=Vector2.zero;
            rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            var image=button.GetComponent<Image>();
            var tile=rect.gameObject.AddComponent<SiegeInlay>();
            tile.raycastTarget=false;
            tile._motif=Motif.ActionFace;
            tile._pixel=1f/(image.pixelsPerUnit*image.pixelsPerUnitMultiplier);
            tile.color=face;
            tile._trim=trim;
            tile._shade=shadow;
        }

        private static void Bar(VertexHelper mesh,float x,float y,float w,float h,Color32 c)
        {
            int i=mesh.currentVertCount;
            float l=x-w/2,r=x+w/2,b=y-h/2,t=y+h/2;
            mesh.AddVert(new Vector2(l,b),c,Vector2.zero);
            mesh.AddVert(new Vector2(l,t),c,Vector2.zero);
            mesh.AddVert(new Vector2(r,t),c,Vector2.zero);
            mesh.AddVert(new Vector2(r,b),c,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);
            mesh.AddTriangle(i,i+2,i+3);
        }

        private static void Jewel(VertexHelper mesh,float x,float y,int n,Color32 c)
        {
            Bar(mesh,x,y,n*2,n,c);
            Bar(mesh,x,y,n,n*2,c);
            Bar(mesh,x,y,n*.65f,n*.65f,Light);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_motif==Motif.ActionFace)
            {
                // Button.png has a 12 px nine-slice. Follow the inner steps of its four jewels
                // in source pixels, including when a phone adds width to the action.
                var box=rectTransform.rect;
                float w=box.width, h=box.height;
                float u=Mathf.Min(_pixel,Mathf.Min(w,h)/24);
                Bar(mesh,0,0,w-8*u,h-18*u,color);
                for (int side=-1;side<=1;side+=2)
                {
                    float y=side*h/2, dy=side*u;
                    var bevel=side>0 ? _trim : _shade;
                    Bar(mesh,0,y-4.5f*dy,w-16*u,u,bevel);
                    Bar(mesh,0,y-5.5f*dy,w-18*u,u,bevel);
                    Bar(mesh,0,y-6.5f*dy,w-16*u,u,color);
                    Bar(mesh,0,y-7.5f*dy,w-14*u,u,color);
                    Bar(mesh,0,y-8.5f*dy,w-12*u,u,color);
                }
                return;
            }
            if (_motif==Motif.Gate)
            {
                // Cut stone above the skyline, two narrow standards and a raised stone sill.
                var stone=Color.Lerp(Ink,color,.16f);
                var seam=Color.Lerp(Ink,color,.43f);
                var cloth=Color.Lerp(Ink,color,.66f);
                for(int s=-1;s<=1;s+=2)
                {
                    for(int i=0;i<4;i++)
                    {
                        float x=s*(146-i*19), y=122+i*7;
                        Bar(mesh,x,y,34,14,Ink);
                        Bar(mesh,x,y+3,30,9,stone);
                        Bar(mesh,x,y-5,30,3,seam);
                    }
                    Bar(mesh,s*138,77,26,88,Ink);
                    Bar(mesh,s*138,78,20,80,cloth);
                    Bar(mesh,s*138,39,9,13,cloth);
                    Jewel(mesh,s*138,77,6,Light);
                    Bar(mesh,s*138,118,34,5,Honey);
                    Bar(mesh,s*147,-122,30,11,seam);
                }
                Bar(mesh,0,-139,324,16,Ink);
                Bar(mesh,0,-134,322,4,seam);
                Bar(mesh,0,-126,214,10,stone);
                Bar(mesh,0,-120,192,3,seam);
                Jewel(mesh,0,-137,6,color);
                return;
            }
            if (_motif==Motif.Ribbon)
            {
                var box=rectTransform.rect;
                float w=box.width, h=box.height;
                if (w<32 || h<24) return;
                // Stepped corners stay transparent even against a different panel colour.
                Bar(mesh,0,0,w,h-14,Ink);
                Bar(mesh,0,0,w-14,h,Ink);
                Bar(mesh,0,0,w-6,h-6,Ink);
                Bar(mesh,0,0,w-6,h-16,color);
                Bar(mesh,0,0,w-16,h-6,color);
                Bar(mesh,0,h/2-5,w-16,4,Color.Lerp(color,_trim,.5f));
                Bar(mesh,0,5-h/2,w-16,4,Color.Lerp(color,Ink,.48f));
                for(int s=-1;s<=1;s+=2)
                    Bar(mesh,s*(w/2-8),h/2-8,6,6,_trim);
                return;
            }
            if (_motif==Motif.Eclipse)
            {
                // A stepped corona behind the emperor. Its three high points belong
                // to the skyline, so the moving portrait never wears a second crown.
                for (int band=-6;band<=6;band++)
                {
                    float half=5*Mathf.Round(Mathf.Sqrt(44-band*band)*2);
                    Bar(mesh,0,band*10,half*2+10,10,Shade);
                    Bar(mesh,0,band*10,half*2,10,Honey);
                    if (Mathf.Abs(band)<6) Bar(mesh,0,band*10,half*2-14,10,Ink);
                }
                for (int side=-1;side<=1;side++)
                {
                    Bar(mesh,side*34,61,6,20,Honey);
                    Bar(mesh,side*77,0,14,4,Honey);
                }
                Bar(mesh,0,69,7,28,Honey);
                Jewel(mesh,0,77,6,Light);
                return;
            }
            if (_motif==Motif.Crown)
            {
                for(int sign=-1;sign<=1;sign+=2)
                {
                    // Serrated, gilded wings, with a small hanging ruby on either side.
                    for (int j=0;j<3;j++)
                    {
                        float span=124-j*31, x=sign*(68+span*.5f), y=6-j*11;
                        Bar(mesh,x,y-3,span,9,Shade);
                        Bar(mesh,x,y,span,5,Honey);
                        Bar(mesh,sign*(68+span),y+4,10,5,Light);
                    }
                    Jewel(mesh,sign*213,8,8,Honey);
                    Jewel(mesh,sign*86,-30,5,new Color32(241,81,105,255));
                }
                return;
            }
            if (_motif==Motif.Table)
            {
                for (int i=-2;i<=2;i++)
                {
                    float x=i*183;
                    Bar(mesh,x,-4,158,218,new Color32(24,15,39,255));
                    Bar(mesh,x,0,154,212,new Color32(48,33,68,255));
                    for(int a=-1;a<=1;a+=2)
                        for(int b=-1;b<=1;b+=2)
                        {
                            Bar(mesh,x+66*a,105*b,21,3,Shade);
                            Bar(mesh,x+76*a,95*b,3,21,Shade);
                        }
                    Jewel(mesh,x,0,9,new Color32(113,84,116,255));
                }
                for(int s=-1;s<=1;s+=2)
                {
                    Bar(mesh,s*212,134,408,3,Shade);
                    Jewel(mesh,s*435,134,6,Honey);
                }
                Jewel(mesh,0,134,8,Honey);
                return;
            }
            bool relic=_motif==Motif.Relic;
            float width=relic ? 118 : 106;
            var soft=color;
            soft.a=.55f;
            if (!relic)
            {
                Bar(mesh,0,-3,width,9,Ink);
                Bar(mesh,0,1,width-15,6,soft);
                Bar(mesh,0,4,width-39,3,color);
            }
            for (int s=-1;s<=1;s+=2)
            {
                float x=width*.5f*s;
                float y=relic ? 0 : 3;
                if (relic)
                {
                    Bar(mesh,x*1.6f,0,52,3,soft);
                    Bar(mesh,x*2.14f,0,7,7,soft);
                }
                Jewel(mesh,x,y,6,color);
                Bar(mesh,x*1.22f,y+15*s,4,4,color);
                Bar(mesh,x*1.1f,y+(relic ? 35 : 29),4,4,Light);
            }
        }
    }
}
