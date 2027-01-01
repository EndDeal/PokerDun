using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // A single untextured mesh for the stepped enamel plaque or the critical hit accents.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeCombatTrim : MaskableGraphic
    {
        private bool _plaque;
        private int _direction;
        private bool _danger;
        private float _gripSpan;
        private float _extent;
        private int _phase;
        private static readonly Color32 Night=new(23,11,35,255), Light=new(255,250,206,255);

        internal void Plaque(Color tint)
        {
            _plaque=true;
            color=tint;
            raycastTarget=false;
        }

        internal void Team(bool ally)
        {
            _direction=ally ? 1 : -1;
            color=ally ? new Color32(119,255,210,255) : new Color32(255,125,114,255);
            raycastTarget=false;
        }

        internal void RiskMarker(float gripSpan)
        {
            _danger=true;
            raycastTarget=false;
            _gripSpan=gripSpan;
            // The pivot is the actual drag start. Allow room below it for the feet.
            rectTransform.sizeDelta=gripSpan>0 ? new Vector2(24,gripSpan+16) : new Vector2(54,28);
            rectTransform.pivot=gripSpan>0 ? new Vector2(.5f,1-8/(gripSpan+16)) : new Vector2(.5f,.5f);
            SetVerticesDirty();
        }

        internal void SetExtent(float edge)
        {
            _extent=Mathf.Ceil(edge)+4;
            SetVerticesDirty();
        }

        internal void SetPhase(float t)
        {
            int frame=Mathf.Min(8,(int)(t*16));
            if (frame==_phase) return;
            _phase=frame;
            SetVerticesDirty();
        }

        private static void Block(VertexHelper vh,float x,float y,float w,float h,Color32 tint)
        {
            int i=vh.currentVertCount;
            float l=x-w/2, r=x+w/2, t=y+h/2, b=y-h/2;
            vh.AddVert(new Vector2(l,b),tint,Vector2.zero);
            vh.AddVert(new Vector2(l,t),tint,Vector2.zero);
            vh.AddVert(new Vector2(r,t),tint,Vector2.zero);
            vh.AddVert(new Vector2(r,b),tint,Vector2.zero);
            vh.AddTriangle(i,i+1,i+2);
            vh.AddTriangle(i,i+2,i+3);
        }

        private static void Gem(VertexHelper mesh,float x,float y,float radius,Color32 tint)
        {
            Block(mesh,x,y,radius*2,radius,tint);
            Block(mesh,x,y,radius,radius*2,tint);
            Block(mesh,x,y,radius*.8f,radius*.8f,Light);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_direction!=0)
            {
                // The notched pennant points into battle even without the team colour.
                float w=rectTransform.rect.width,h=rectTransform.rect.height;
                for(int i=-2;i<=2;i++)
                {
                    float dx=_direction*(4-4*Mathf.Abs(i));
                    Block(vh,dx,i*h/5,w-8,h/5+1,color);
                }
                return;
            }
            if (_danger)
            {
                if (_gripSpan>0)
                {
                    // Same twelve quads as the sword warning. The upper pair brackets
                    // the lower body without hiding it. The small V stays under its feet.
                    for (int side=-1;side<=1;side+=2)
                    {
                        Block(vh,side*8,0,8,12,Night);
                        Block(vh,side*8,0,4,8,Light);
                        Block(vh,side*8,2-_gripSpan,8,9,Night);
                        Block(vh,side*8,2-_gripSpan,5,5,Light);
                        Block(vh,side*3,-2-_gripSpan,8,9,Night);
                        Block(vh,side*3,-2-_gripSpan,5,5,Light);
                    }
                    return;
                }
                for(int side=-1;side<=1;side+=2)
                for(int i=0;i<3;i++)
                {
                    float x=side*(20-5*i),y=6-5*i;
                    Block(vh,x,y,13,14,Night);
                    Block(vh,x,y,8,8,Light);
                }
                return;
            }
            if (_plaque)
            {
                float w=rectTransform.rect.width;
                Color32 enamel=Color.Lerp(Night,color,.14f);
                Color32 rim=Color.Lerp(Night,color,.57f);
                // Folded ends, stepped corners, a fine glint on the top metal edge.
                Block(vh,0,-2,w-28,58,Night);
                Block(vh,0,-2,w-16,46,Night);
                Block(vh,0,1,w-32,50,enamel);
                Block(vh,0,-7,w-30,26,Night);
                Block(vh,0,25,w-44,3,rim);
                Block(vh,0,-24,w-42,3,rim);
                Block(vh,0,25,w*.4f,3,color);
                for(int side=-1;side<=1;side+=2)
                {
                    float end=side*(w/2-14);
                    Block(vh,end,0,22,18,Night);
                    Block(vh,end,0,30,8,Night);
                    Block(vh,end,0,4,36,rim);
                    Block(vh,end,0,26,4,color);
                    Block(vh,end,0,16,14,Night);
                    Gem(vh,end,0,8,color);
                    Block(vh,end-side*8,20,8,5,color);
                    Block(vh,end-side*8,-20,8,5,rim);
                }
                return;
            }
            float k=1-_phase/8f;
            if (k<=0) return;
            var amber=new Color32(255,164,42,255);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*(_extent+4+_phase);
                float y=side*(7+_phase);
                Block(vh,x,y,14*k+3,7*k+2,Night);
                Gem(vh,x,y,7*k,amber);
                Block(vh,x+side*7,y-side*11,10*k,4*k,amber);
                Block(vh,x+side*14,y+side*9,4*k,4*k,Light);
            }
        }
    }
}
