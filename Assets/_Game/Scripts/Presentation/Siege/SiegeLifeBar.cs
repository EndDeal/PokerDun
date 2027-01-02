using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // One graphic at the original foot anchor. Only the gold trail lags behind damage.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegeLifeBar : MaskableGraphic
    {
        private float _health, _trail, _from, _hitAt;
        private float _healUntil;
        internal bool Healing(float now) => now<_healUntil;

        internal void ShowHeal(float now)
        {
            _healUntil=now+.42f;
            SetVerticesDirty();
        }

        internal void Display(float health,float now,bool battle)
        {
            if (_healUntil>0 && (!battle || now>=_healUntil))
            {
                _healUntil=0;
                SetVerticesDirty();
            }
            if (health==_health && _health==_trail) return;
            if (!battle || health>_health) _trail=health;
            else if (health<_health)
            {
                _from=_trail;
                _hitAt=now;
            }
            else
            {
                float progress=Mathf.InverseLerp(.07f,.35f,now-_hitAt);
                float edge=progress>=1 ? health : Mathf.Lerp(_from,health,progress*progress);
                if (_trail==edge) return;
                _trail=edge;
            }
            _health=health;
            SetVerticesDirty();
        }

        private static void Strip(VertexHelper mesh,float x,float end,float h,Color32 bottom,Color32 top)
        {
            int i=mesh.currentVertCount;
            mesh.AddVert(new Vector2(x,-h),bottom,Vector2.zero);
            mesh.AddVert(new Vector2(x,h),top,Vector2.zero);
            mesh.AddVert(new Vector2(end,h),top,Vector2.zero);
            mesh.AddVert(new Vector2(end,-h),bottom,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);
            mesh.AddTriangle(i,i+2,i+3);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_healUntil>0)
            {
                // Draw next to the actual recipient, including simultaneous team heals.
                var edge=new Color32(17,28,42,255);
                var fill=new Color32(122,255,183,255);
                Strip(mesh,-38,-29,12,edge,edge);
                Strip(mesh,-45,-22,5,edge,edge);
                Strip(mesh,-36,-31,10,fill,fill);
                Strip(mesh,-43,-24,3,fill,fill);
            }
            Strip(mesh,-22,22,4,new Color32(18,10,28,255),new Color32(48,30,53,255));
            // Surviving the first lethal strike at one HP must still leave a visible pip.
            float end=Mathf.Max(2,40*_health)-20;
            if (40*_trail-20>end)
                Strip(mesh,end,40*_trail-20,2.5f,new Color32(248,138,53,255),new Color32(255,246,181,255));
            var low=Color.Lerp(color,new Color(.24f,.07f,.29f),.32f);
            var high=Color.Lerp(color,new Color(1,1,.89f),.34f);
            Strip(mesh,-20,end,2.5f,low,high);
        }
    }
}
