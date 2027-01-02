using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // One untextured graphic per piece of trim. Buttons and item sprites keep their own targets.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeHudInlay : MaskableGraphic
    {
        internal enum Part { Army, Round, Route, Purse, Gear, Foe, King, Merchant, Hint, Boundary, Landing, Link }
        private Part _part;
        private int _step, _totalSteps;
        private static readonly Color32 Brass=new(177,120,72,255);
        private static readonly Color32 Gold=new(255,209,125,255);
        private static readonly Color32 Plum=new(31,22,45,255);
        private static readonly Color32 Silk=new(108,46,70,255);

        internal static SiegeHudInlay Attach(RectTransform rect,Part part,int step=0,int totalSteps=11)
        {
            var art=rect.gameObject.AddComponent<SiegeHudInlay>();
            art.raycastTarget=false;
            art._part=part;
            art._step=step;
            art._totalSteps=totalSteps;
            return art;
        }

        internal void MarkLanding(bool valid,bool exposed)
        {
            int state=!valid ? 2 : exposed ? 1 : 0;
            if (_step==state) return;
            _step=state;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect=rectTransform.rect;
            float w=rect.width,h=rect.height;
            void Block(float x,float y,float width,float height,Color32 tint)
            {
                int n=mesh.currentVertCount;
                float left=rect.xMin+x,top=rect.yMax-y;
                mesh.AddVert(new Vector2(left,top),tint,Vector2.zero);
                mesh.AddVert(new Vector2(left+width,top),tint,Vector2.zero);
                mesh.AddVert(new Vector2(left+width,top-height),tint,Vector2.zero);
                mesh.AddVert(new Vector2(left,top-height),tint,Vector2.zero);
                mesh.AddTriangle(n,n+1,n+2);
                mesh.AddTriangle(n,n+2,n+3);
            }
            void Stud(float x,float y,Color32 tint)
            {
                Block(x-2,y-5,4,10,tint);
                Block(x-5,y-2,10,4,tint);
            }
            if (_part==Part.Link)
            {
                // Keep the rarity stripe along the lower edge visible.
                for (int i=0;i<4;i++)
                {
                    bool right=(i&1)!=0, lower=i>=2;
                    float x=right ? w-4 : 0, y=lower ? h-4 : 0;
                    float left=right ? w-14 : 0, top=lower ? h-14 : 0;
                    Block(left-1,y-1,16,6,Plum);
                    Block(x-1,top-1,6,16,Plum);
                    Block(left,y,14,4,color);
                    Block(x,top,4,14,color);
                }
                return;
            }
            if (_part==Part.Boundary)
            {
                Block(0,1,w,2,new Color32(253,206,131,186));
                Block(0,0,24,4,Gold);
                Block(w-24,0,24,4,Gold);
                return;
            }
            if (_part==Part.Landing)
            {
                // Brackets leave the centre of the footprint and the held sprite unobscured.
                var mark=_step==0 ? new Color32(255,232,153,255) :
                    _step==1 ? new Color32(255,175,82,255) : new Color32(255,111,95,255);
                for (int i=0;i<2;i++)
                {
                    float x=i==0 ? 0 : w-4;
                    float tab=i==0 ? 3 : w-11;
                    // Keep both tips readable against bright health bars and spell effects.
                    Block(x-2,h*.5f-6,8,12,Plum);
                    Block(tab-2,h*.5f-10,12,8,Plum);
                    Block(tab-2,h*.5f+2,12,8,Plum);
                    Block(x,h*.5f-5,4,10,mark);
                    Block(tab,h*.5f-8,8,4,mark);
                    Block(tab,h*.5f+4,8,4,mark);
                }
                return;
            }
            bool portrait=_part is Part.King or Part.Foe;
            bool king=_part==Part.King;
            var trim=king ? Gold : _part==Part.Foe ? new Color32(157,115,132,255) : Brass;
            var cloth=king ? new Color32(81,31,52,255) : Plum;
            // The tiny steps are drawn in the same units as the original interface art.
            void Plate(float inset,Color32 ink)
            {
                // Separate end caps keep each plate to one opaque fill across the centre.
                Block(8+inset,inset,w-16-2*inset,h-2*inset,ink);
                Block(4+inset,4+inset,4,h-8-2*inset,ink);
                Block(w-8-inset,4+inset,4,h-8-2*inset,ink);
                Block(inset,8+inset,4,h-16-2*inset,ink);
                Block(w-4-inset,8+inset,4,h-16-2*inset,ink);
            }
            Plate(0,trim);
            Plate(2,cloth);
            if (portrait)
            {
                Block(3,h-15,w-6,7,new Color32(18,13,30,255));
                if (king)
                {
                    Block(15,2,w-30,4,Silk);
                    Stud(w*.5f,3,Gold);
                }
                return;
            }
            if (_part==Part.Merchant)
            {
                // Each stitch beneath the speaker represents one lesson.
                Block(10,2,119,h-4,Silk);
                Block(15,2,4,h-4,new Color32(161,73,78,255));
                Block(122,2,4,h-4,new Color32(161,73,78,255));
                for (int i=0;i<_totalSteps;i++)
                {
                    float x=220+(i-(_totalSteps-1)*.5f)*(_totalSteps>9 ? 13 : 16);
                    if (i+1==_step) Stud(x,113,Gold);
                    else Block(x-4,111,8,4,i<_step ? Brass : new Color32(85,61,83,255));
                }
                Block(318,22,2,h-44,Brass);
                Stud(319,h*.5f,Gold);
                return;
            }
            if (_part==Part.Hint)
            {
                Block(10,2,108,h-4,Silk);
                Block(117,2,2,h-4,Brass);
                return;
            }
            if (_part==Part.Round)
            {
                Block(8,2,267,h-4,new Color32(64,34,59,255));
                Block(275,2,2,h-4,Brass);
                Stud(276,h*.5f,Gold);
            }
            if (_part is Part.Army or Part.Purse)
            {
                var thread=_part==Part.Army ? new Color32(104,209,171,255) : new Color32(118,196,238,255);
                Block(w*.5f-26,h-3,52,3,thread);
            }
            Block(8,0,20,2,Gold);
            Block(w-28,0,20,2,Gold);
            Block(8,h-2,20,2,Gold);
            Block(w-28,h-2,20,2,Gold);
        }
    }
}
