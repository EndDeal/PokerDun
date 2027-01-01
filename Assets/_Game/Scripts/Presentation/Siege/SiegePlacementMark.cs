using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // One non-interactive mesh per marker. A drag only changes the destination glyph on state changes.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegePlacementMark : MaskableGraphic
    {
        internal enum Shape { Origin, Check, Warning, Blocked, Selected, Plate }
        private Shape _shape;

        internal void Set(Shape shape, Color32 tint)
        {
            raycastTarget=false;
            if (_shape==shape && color==(Color)tint) return;
            _shape=shape;
            color=tint;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Color32 ink=new Color32(20,11,34,255), face=color;
            void Block(float x,float y,float w,float h,Color32 fill)
            {
                int i=mesh.currentVertCount;
                mesh.AddVert(new Vector2(x,y),fill,Vector2.zero);
                mesh.AddVert(new Vector2(x,y+h),fill,Vector2.zero);
                mesh.AddVert(new Vector2(x+w,y+h),fill,Vector2.zero);
                mesh.AddVert(new Vector2(x+w,y),fill,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }
            if (_shape==Shape.Selected)
            {
                // Side brackets leave the HP strip, insignia and coloured danger rim visible.
                for (int pad=2;pad>=0;pad-=2)
                for (int sign=-1;sign<=1;sign+=2)
                {
                    var fill=pad==0 ? face : ink;
                    Block(sign*23-1.5f-pad,-6-pad,3+2*pad,14+2*pad,fill);
                    Block(sign*20-4.5f-pad,5-pad,9+2*pad,3+2*pad,fill);
                }
                return;
            }
            if (_shape==Shape.Plate)
            {
                // Three stepped silhouettes in one mesh, sharing the icon's palette.
                void Frame(int w,int h,Color32 fill)
                {
                    Block(-w+8,-h,2*w-16,2*h,fill);
                    for (int sign=-1;sign<=1;sign+=2)
                    {
                        Block(sign*(w-6)-2,4-h,4,2*h-8,fill);
                        Block(sign*(w-2)-2,8-h,4,2*h-16,fill);
                    }
                }
                Frame(112,30,ink);
                Frame(109,27,face);
                Frame(106,24,new Color32(35,23,49,255));
                Block(-60,-16,3,32,new Color32(88,68,102,255));
                Block(-60,13,3,3,face);
                Block(-60,-16,3,3,face);
                return;
            }
            if (_shape==Shape.Origin)
            {
                // Hollow footprint with a split chevron. Keep the actual foot visible.
                for (int pad=3;pad>=0;pad-=3)
                {
                    var fill=pad==0 ? face : ink;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        Block(-16-pad,sign*11-2-pad,32+2*pad,4+2*pad,fill);
                        Block(sign*26-2-pad,-5-pad,4+2*pad,10+2*pad,fill);
                        for (int row=-1;row<=1;row+=2)
                        {
                            Block(sign*19-5-pad,row*8-2-pad,10+2*pad,4+2*pad,fill);
                            Block(sign*24-2-pad,row*5-2-pad,4+2*pad,4+2*pad,fill);
                        }
                        for(int i=0;i<3;i++)
                            Block(sign*(i*4+2)-4-pad,21+i*4-pad,8+2*pad,7+2*pad,fill);
                    }
                }
                Block(-8,-13,16,4,new Color32(224,255,255,255));
                Block(-4,21,8,4,new Color32(224,255,255,255));
                return;
            }

            if (_shape==Shape.Warning)
            {
                for (int i=0;i<8;i++) Block(-4-i*2,14-i*4,8+i*4,4,face);
                Block(-3,-4,6,13,ink);
                Block(-3,-12,6,5,ink);
            }
            else if (_shape==Shape.Blocked)
            {
                for(int i=-3;i<=3;i++)
                {
                    Block(i*4-4,i*4-4,8,8,face);
                    Block(i*4-4,-i*4-4,8,8,face);
                }
            }
            else
            {
                for(int i=0;i<3;i++) Block(-18+i*4,-5-i*4,8,8,face);
                for(int i=1;i<=5;i++) Block(-10+i*4,-13+i*4,8,8,face);
            }
        }
    }
}
