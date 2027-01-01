using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // One non-interactive mesh per marker. A drag only changes the destination glyph on state changes.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegePlacementMark : MaskableGraphic
    {
        internal enum Shape { Origin, Check, Warning, Blocked, Selected }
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
            if (_shape==Shape.Origin)
            {
                // Short corners point to the actual foot, even when the sprites share a key.
                for (int pad=3;pad>=0;pad-=3)
                {
                    var fill=pad==0 ? face : ink;
                    for(int x=-1;x<=1;x+=2)
                    for(int y=-1;y<=1;y+=2)
                    {
                        Block(x*15-6-pad,y*11-2-pad,12+2*pad,4+2*pad,fill);
                        Block(x*19-2-pad,y*8-5-pad,4+2*pad,10+2*pad,fill);
                    }
                    for(int i=0;i<3;i++)
                        Block(-3-i*4-pad,24+i*4-pad,6+i*8+2*pad,4+2*pad,fill);
                }
                return;
            }

            if (_shape==Shape.Warning)
            {
                Block(-3,-4,6,18,face);
                Block(-3,-14,6,6,face);
            }
            else if (_shape==Shape.Blocked)
            {
                for(int i=-3;i<=3;i++)
                {
                    Block(i*3-3,i*3-3,6,6,face);
                    Block(i*3-3,-i*3-3,6,6,face);
                }
            }
            else
            {
                for(int i=0;i<3;i++) Block(-14+i*4,-1-i*4,6,6,face);
                for(int i=1;i<=5;i++) Block(-6+i*3,-9+i*3,6,6,face);
            }
        }
    }
}
