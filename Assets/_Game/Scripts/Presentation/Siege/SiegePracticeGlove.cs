using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // Original pixel glove. A single static mesh, with its pivot on the fingertip.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SiegePracticeGlove : MaskableGraphic
    {
        private static readonly string[] Pixels={
            ".....###..........",
            "....#www#.........",
            "....#wwl#.........",
            "....#wwl#.........",
            "....#wwl#.........",
            "....#wwl####......",
            "....#wwl#ww###....",
            "....#wwwwww#ww##..",
            ".##.#wwwwwwwwwwl#.",
            "#ww##wwwwwwwwwwl#.",
            "#wwl#wwwwwwwwwwl#.",
            "#lwwwwwwwwwwwwwl#.",
            ".#lwwwwwwwwwwwll#.",
            "..#lwwwwwwwwwwl#..",
            "...#lwwwwwwwwll#..",
            "....#lllllllll#...",
            "....###########...",
            "...#yyyyyywyyo#...",
            "...#yooooooooy#...",
            "...###########....",
        };

        private RectTransform _target;
        private Vector2 _aim;

        internal void Follow(RectTransform target,float x,float y,float angle)
        {
            _target=target;
            _aim=new Vector2(x,y);
            rectTransform.pivot=new Vector2(6.5f/18,1);
            rectTransform.localRotation=Quaternion.Euler(0,0,angle);
            Align();
        }

        private void LateUpdate() => Align();

        internal void Align() => AlignAtLift(.5f-.5f*Mathf.Cos(Time.unscaledTime*6.5f));

        private void AlignAtLift(float lift)
        {
            if (!_target || !_target.gameObject.activeInHierarchy) return;
            // The button can be on a scaled dialog, stretched touch tray or fixed HUD.
            Vector2 at=Rect.NormalizedToPoint(_target.rect,_aim);
            var local=rectTransform.parent.InverseTransformPoint(_target.TransformPoint(at));
            var toward=rectTransform.localRotation*Vector3.up;
            rectTransform.localPosition=local-toward*(8*lift);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var bounds=rectTransform.rect;
            float dx=bounds.width/18,dy=bounds.height/Pixels.Length;
            for (int row=0;row<Pixels.Length;row++)
            {
                string line=Pixels[row];
                for (int col=0;col<line.Length;)
                {
                    int start=col;
                    char code=line[col++];
                    while (col<line.Length && line[col]==code) col++;
                    if (code=='.') continue;
                    Color32 ink=code switch
                    {
                        'w'=>new Color32(255,255,242,255),
                        'l'=>new Color32(182,175,219,255),
                        'y'=>new Color32(255,222,98,255),
                        'o'=>new Color32(240,131,49,255),
                        _=>new Color32(36,19,45,255)
                    };
                    float l=bounds.xMin+start*dx,r=bounds.xMin+col*dx,t=bounds.yMax-row*dy;
                    int p=mesh.currentVertCount;
                    mesh.AddVert(new Vector2(l,t),ink,Vector2.zero);
                    mesh.AddVert(new Vector2(r,t),ink,Vector2.zero);
                    mesh.AddVert(new Vector2(r,t-dy),ink,Vector2.zero);
                    mesh.AddVert(new Vector2(l,t-dy),ink,Vector2.zero);
                    mesh.AddTriangle(p,p+1,p+2);
                    mesh.AddTriangle(p,p+2,p+3);
                }
            }
        }
    }
}
