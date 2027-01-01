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
        private float _extent;
        private int _phase;
        private int _survival;
        private bool _compact;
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

        internal static int SurvivalTier(int rounds) => rounds>=30 ? 3 : rounds>=20 ? 2 : rounds>=10 ? 1 : 0;

        internal void Survival(int tier,bool compact)
        {
            _survival=tier;
            _compact=compact;
            raycastTarget=false;
            SetVerticesDirty();
        }

        // This graphic sits behind the shoulder. No permanent text, extra sprite or animation
        // on each veteran, even if a whole formation returns with the same decoration.
        private void DrawSurvival(VertexHelper mesh)
        {
            bool silver=_survival==1;
            var metal=silver ? new Color32(172,218,244,255) : new Color32(255,185,56,255);
            var gleam=silver ? new Color32(235,252,255,255) : Light;
            var shade=silver ? new Color32(88,116,171,255) : new Color32(164,70,28,255);
            float size=rectTransform.rect.width;
            float x=_compact ? -Mathf.Clamp(size*.37f,20,34) : -Mathf.Clamp(size*.49f,31,53);
            float y=size*(_compact ? .57f : .64f);
            if (_survival==3)
            {
                // A pair of short stepped light fans. Leave the lower edge clear for feet and HP.
                for(int side=-1;side<=1;side+=2)
                {
                    float edge=side*Mathf.Clamp(size*.36f,20,37);
                    Block(mesh,edge,y-6,14,24,new Color32(255,166,33,42));
                    Block(mesh,edge+side*4,y-5,7,22,new Color32(255,219,63,84));
                    Block(mesh,edge+side*7,y-3,3,13,metal);
                    Block(mesh,edge+side*10,y+5,3,5,gleam);
                    Gem(mesh,edge+side*6,y+13,3,gleam);
                }
            }
            // Split tail, filled shield and a second bar distinguish the ranks without colour.
            Block(mesh,x,y,18,14,Night);
            Block(mesh,x,y-6,12,8,Night);
            Block(mesh,x,y-9,6,6,Night);
            Block(mesh,x,y,14,10,shade);
            Block(mesh,x,y-5,8,6,metal);
            Block(mesh,x,y-8,4,4,gleam);
            Block(mesh,x,y+1,12,7,metal);
            Block(mesh,x,y+3,10,3,gleam);
            if (!silver)
            {
                Block(mesh,x,y-2,12,3,Night);
                Block(mesh,x,y-4,8,2,gleam);
            }
            if (_survival==3)
            {
                Block(mesh,x,y+6,14,4,metal);
                Block(mesh,x-6,y+8,4,6,gleam);
                Block(mesh,x+6,y+8,4,6,gleam);
                Block(mesh,x,y+9,4,8,gleam);
            }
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
            if (_survival>0) { DrawSurvival(vh); return; }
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
