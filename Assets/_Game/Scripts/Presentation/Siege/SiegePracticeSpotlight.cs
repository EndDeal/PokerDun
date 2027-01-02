using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // Four strips around the actual button. No stencil, full-screen texture or input shield.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegePracticeSpotlight : MaskableGraphic
    {
        private RectTransform _button;
        private Rect _opening;
        private readonly Vector3[] _corners = new Vector3[4];

        internal void Follow(RectTransform button)
        {
            raycastTarget=false;
            _button=button;
            Align();
        }

        private void LateUpdate() => Align();

        internal void Align()
        {
            if (!_button || !_button.gameObject.activeInHierarchy)
            {
                if (_opening.width>0) { _opening=default; SetVerticesDirty(); }
                return;
            }
            _button.GetWorldCorners(_corners);
            Vector2 low=rectTransform.InverseTransformPoint(_corners[0]);
            Vector2 high=rectTransform.InverseTransformPoint(_corners[2]);
            var hole=Rect.MinMaxRect(Mathf.Round(low.x)-6,Mathf.Round(low.y)-6,
                Mathf.Round(high.x)+6,Mathf.Round(high.y)+6);
            if (hole==_opening) return;
            _opening=hole;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_opening.width<=0 || _opening.height<=0) return;
            var edge=Rect.MinMaxRect(_opening.xMin-16,_opening.yMin-16,_opening.xMax+16,_opening.yMax+16);
            var clear=color;
            clear.a=0;
            Band(rectTransform.rect,edge,color,color);
            Band(edge,_opening,color,clear);

            void Band(Rect outer,Rect inner,Color32 dark,Color32 light)
            {
                int p=mesh.currentVertCount;
                Ring(outer,dark);
                Ring(inner,light);
                for (int i=0;i<4;i++)
                {
                    int a=p+i,b=p+(i+1)%4;
                    mesh.AddTriangle(a,b,a+4);
                    mesh.AddTriangle(a+4,b,b+4);
                }
            }

            void Ring(Rect r,Color32 ink)
            {
                mesh.AddVert(new Vector2(r.xMin,r.yMin),ink,Vector2.zero);
                mesh.AddVert(new Vector2(r.xMin,r.yMax),ink,Vector2.zero);
                mesh.AddVert(new Vector2(r.xMax,r.yMax),ink,Vector2.zero);
                mesh.AddVert(new Vector2(r.xMax,r.yMin),ink,Vector2.zero);
            }
        }
    }
}
