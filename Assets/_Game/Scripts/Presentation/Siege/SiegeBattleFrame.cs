using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // One mesh follows the selected fighter, above the army but below skill text.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeBattleFrame : MaskableGraphic
    {
        internal void Fit(float side,float height,bool ally)
        {
            rectTransform.sizeDelta=new Vector2(Mathf.Round(side*.96f)+8,Mathf.Round(height)+5);
            color=ally ? new Color32(108,255,218,255) : new Color32(255,107,114,255);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var half=rectTransform.sizeDelta*.5f;
            var dark=new Color32(25,11,35,255);
            for (int rim=2;rim>=0;rim-=2)
            {
                Color32 ink=rim>0 ? dark : color;
                for (int x=-1;x<=1;x+=2)
                for (int y=-1;y<=1;y+=2)
                {
                    float dx=half.x*x, dy=(half.y-4)*y;
                    Block(mesh,dx-6*x,dy,16+rim*2,4+rim*2,ink);
                    Block(mesh,dx,dy-6*y,4+rim*2,16+rim*2,ink);
                }
                for (int i=0;i<3;i++)
                    Block(mesh,0,half.y+4+4*i,5+i*7+rim*2,4+rim*2,ink);
            }
        }

        private static void Block(VertexHelper m,float x,float y,float w,float h,Color32 ink)
        {
            int i=m.currentVertCount;
            float l=x-w*.5f,b=y-h*.5f;
            m.AddVert(new Vector2(l,b),ink,Vector2.zero);
            m.AddVert(new Vector2(l,b+h),ink,Vector2.zero);
            m.AddVert(new Vector2(l+w,b+h),ink,Vector2.zero);
            m.AddVert(new Vector2(l+w,b),ink,Vector2.zero);
            m.AddTriangle(i,i+1,i+2);
            m.AddTriangle(i,i+2,i+3);
        }
    }
}
