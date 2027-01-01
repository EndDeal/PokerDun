using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeFlash
    {
        internal static float TravelSeconds(bool leap) => leap ? .22f : .16f;

        // Coordinates in the canvas plane. Both the sprite and the tail use this
        // curve. Reduce the arc near the HUD, even when its destination is uphill.
        internal static Vector2 Transit(Vector2 a,Vector2 b,float t,bool leap)
        {
            float height=leap ? Mathf.Clamp(248-Mathf.Max(a.y,b.y),22,112) : 8;
            var p=Vector2.LerpUnclamped(a,b,leap ? t : t*(2-t));
            p.y+=height*4*t*(1-t);
            return p;
        }

        private void TacticTrail(VertexHelper mesh,float t,Color ink)
        {
            var pearl=new Color(1,.97f,.85f,ink.a);
            var rim=new Color(.11f,.07f,.21f,.85f*ink.a);
            if (_kind=="protect")
            {
                var axis=(_b-_a).normalized;
                var normal=Vector2.Perpendicular(axis);
                Segment(mesh,_a,_b,10,Fade(ink,.22f));
                for (int i=0;i<5;i++)
                {
                    float u=Mathf.Repeat(.2f*i+t*.68f,1);
                    var p=Vector2.Lerp(_a,_b,u);
                    for (int side=-1;side<=1;side+=2)
                    {
                        var basePoint=p-axis*6+normal*(side*5);
                        Facet(mesh,basePoint,p+axis*3,6,rim,ink);
                        Facet(mesh,basePoint,p+axis*3,3,ink,pearl);
                    }
                }
                Halo(mesh,_b,20+24*t,.76f,6,ink);
                Glint(mesh,_a,14*(1-t),ink,pearl);
                Glint(mesh,_b,18*(1-t),ink,pearl);
                return;
            }
            bool leap=_kind=="leap";
            float phase=t*_duration/TravelSeconds(leap);
            for (int k=-1;k<=1;k++)
            {
                var offset=Vector2.up*(k*9);
                float head=Mathf.Clamp01(phase-.05f*Mathf.Abs(k));
                float tail=Mathf.Clamp01(phase-(k==0 ? .34f : .22f));
                var last=Transit(_a,_b,tail,leap)+offset;
                for (int i=1;i<=7;i++)
                {
                    var next=Transit(_a,_b,Mathf.Lerp(tail,head,i/7f),leap)+offset;
                    float width=(k==0 ? 9 : 5)*i/7f;
                    Segment(mesh,last,next,width+2,rim);
                    Segment(mesh,last,next,width,ink);
                    if (k==0) Segment(mesh,last,next,width*.4f,pearl);
                    last=next;
                }
            }
            if (phase>=.92f)
            {
                float beat=Mathf.Clamp01((phase-.92f)*3);
                Halo(mesh,_b+Vector2.down*10,18+24*beat,.32f,6,ink);
                Glint(mesh,_b,15,ink,pearl);
            }
        }
    }
}
