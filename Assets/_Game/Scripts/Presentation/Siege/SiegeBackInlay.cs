using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // Keep the border and weave of the original 80 x 112 back. The inset,
    // chapter-shaped bezel and corner stitches share one non-interactive graphic.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeBackInlay : MaskableGraphic
    {
        private int _chapter;
        private Color32 _accent, _cloth;

        internal void Configure(int id,Color accent,Color cloth)
        {
            raycastTarget=false;
            _chapter=id/4;
            _accent=accent;
            _cloth=cloth;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float sx=rectTransform.rect.width/80, sy=rectTransform.rect.height/112;
            var shadow=new Color32(20,10,33,255);
            var gold=new Color32(255,225,145,255);
            var field=(Color32)Color.Lerp(shadow,_cloth,.34f);
            void Tile(float x,float y,float w,float h,Color32 tint)
            {
                int i=mesh.currentVertCount;
                float l=(x-w*.5f)*sx,r=(x+w*.5f)*sx,b=(y-h*.5f)*sy,t=(y+h*.5f)*sy;
                mesh.AddVert(new Vector2(l,b),tint,Vector2.zero);
                mesh.AddVert(new Vector2(l,t),tint,Vector2.zero);
                mesh.AddVert(new Vector2(r,t),tint,Vector2.zero);
                mesh.AddVert(new Vector2(r,b),tint,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }
            var veil=_cloth;
            veil.a=148;
            Tile(0,0,66,98,veil);
            // Diamond for discoveries, shield for clans, eight-point seal for battles.
            for(int y=-33;y<=33;y+=2)
            {
                int d=Mathf.Abs(y);
                int edge=_chapter switch
                {
                    0 => 32-d*7/8,
                    1 => y>21 ? 29-(y-21)*2 : y>=-7 ? 29 : 36+y,
                    _ => d<9 ? 32-d : d<23 ? 23 : 23-(d-23)*2
                };
                Tile(0,y,2*edge,2,shadow);
                if (edge>2) Tile(0,y,2*(edge-1),2,y>0 ? gold : _accent);
                if (edge>4) Tile(0,y,2*(edge-3),2,_cloth);
                if (edge>6 && d<29) Tile(0,y,2*(edge-5),2,field);
            }
            for(int side=-1;side<=1;side+=2)
            {
                Tile(0,side*41,10,4,_accent);
                Tile(0,side*41,4,10,_accent);
                Tile(0,side*41,4,4,gold);
                for(int end=-1;end<=1;end+=2)
                {
                    Tile(side*23,end*47,12,2,_accent);
                    Tile(side*31,end*39,2,12,_accent);
                    Tile(side*25,end*40,4,4,gold);
                    Tile(side*21,end*36,4,4,_accent);
                }
            }
        }
    }
}
