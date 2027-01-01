using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // A single non-interactive mesh behind the same emblem used in the battlefield rail.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeOfferSeal : MaskableGraphic
    {
        private int _pips;
        private Color32 _thread, _trim;

        internal static void Draw(RectTransform parent,int tier,Color thread,Color trim)
        {
            var seal=parent.gameObject.AddComponent<SiegeOfferSeal>();
            seal.raycastTarget=false;
            seal._pips=tier/2;
            seal._thread=thread;
            seal._trim=trim;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var shadow=new Color32(20,12,30,255);
            var lining=new Color32(50,29,55,255);
            var glint=new Color32(255,243,189,255);
            // Coordinates in the 76 x 108 pennant, from the upper left.
            void Bar(int x,int y,int width,int height,Color32 tint)
            {
                int left=x-38, top=54-y, right=left+width, bottom=top-height;
                int i=mesh.currentVertCount;
                mesh.AddVert(new Vector2(left,top),tint,Vector2.zero);
                mesh.AddVert(new Vector2(right,top),tint,Vector2.zero);
                mesh.AddVert(new Vector2(right,bottom),tint,Vector2.zero);
                mesh.AddVert(new Vector2(left,bottom),tint,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }

            Bar(2,0,72,88,shadow);
            Bar(6,4,64,80,_trim);
            Bar(10,6,56,74,lining);
            for (int step=0;step<4;step++)
            {
                int x=8+step*8, y=80+step*6;
                Bar(x-4,y,84-2*x,10,shadow);
                Bar(x,y,76-2*x,6,_trim);
                if (step<3) Bar(x+8,y,60-2*x,6,lining);
            }
            Bar(0,0,76,10,shadow);
            Bar(2,0,72,6,_trim);
            Bar(8,0,60,3,glint);
            Bar(10,62,56,3,_thread);
            for (int i=0;i<_pips;i++)
            {
                int x=38+(2*i-_pips+1)*8;
                Bar(x-6,72,12,6,_trim);
                Bar(x-3,69,6,12,_trim);
                Bar(x-3,72,6,3,glint);
            }
        }
    }
}
