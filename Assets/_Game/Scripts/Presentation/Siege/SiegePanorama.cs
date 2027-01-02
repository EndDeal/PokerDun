using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    // The gate, moon and summoning seal keep their original proportions. Only the
    // two stretches of open wall take up extra space on a wide phone.
    public sealed class SiegePanorama : BaseMeshEffect
    {
        private static readonly float[] Columns = { 0, 196, 640, 1092, 1600 };

        internal static float Map(float x, float width)
        {
            float extra = (width - 1600) * .5f;
            return x + extra * (Mathf.InverseLerp(196,640,x) + Mathf.InverseLerp(1092,1600,x));
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount!=4) return;
            Rect r=graphic.rectTransform.rect;
            if (r.width<=1600.01f) return;
            var v=UIVertex.simpleVert;
            mesh.PopulateUIVertex(ref v,0);
            mesh.Clear();
            for (int i=0;i<Columns.Length;i++)
            {
                float x=r.xMin+Map(Columns[i],r.width);
                float u=Columns[i]/1600;
                v.position=new Vector3(x,r.yMin);
                v.uv0=new Vector2(u,0);
                mesh.AddVert(v);
                v.position=new Vector3(x,r.yMax);
                v.uv0=new Vector2(u,1);
                mesh.AddVert(v);
                if (i==0) continue;
                int n=2*i;
                mesh.AddTriangle(n-2,n-1,n+1);
                mesh.AddTriangle(n-2,n+1,n);
            }
        }
    }

    public sealed partial class SiegeScreen
    {
        private RectTransform _ground, _sky, _night, _brick, _titleArt, _modalDim, _resultDim;
        private RectTransform _touchBar, _touchRule, _touchBase, _touchFight, _touchSkip, _touchGuide, _touchCards;
        private readonly RectTransform[] _touchTiles=new RectTransform[5];
        private readonly RectTransform[] _touchInspect=new RectTransform[5];
        private readonly List<(RectTransform art,float x)> _fortArt=new();
        private Vector2 _viewCenter;
        private Vector2 _viewSize=new(1600,900);
        private Vector2 _overlayCenter;
        private Vector2 _overlaySize=new(1600,900);

        // Art extends under cutouts. The logical 1600x900 play area, its hit tests and
        // the button anchors continue to use the device safe rectangle.
        private void MeasureLandscape(Vector2 screenSize,Rect safe,float fit)
        {
            // Desktop keeps the original court, but the HUD can extend into both margins.
            _overlaySize=screenSize/fit;
            _overlayCenter=(screenSize*.5f-safe.center)/fit;
            _viewSize=_desktop ? new Vector2(1600,900) : _overlaySize;
            _viewCenter=_desktop ? Vector2.zero : _overlayCenter;
        }

        private void CoverView(RectTransform rect)
        {
            if (!rect) return;
            rect.sizeDelta=_overlaySize;
            rect.anchoredPosition=_overlayCenter;
        }

        private void WideBand(RectTransform band,float y,float height,float scale=1)
        {
            if (!band) return;
            band.anchoredPosition=new Vector2(_viewCenter.x/scale,y);
            band.sizeDelta=new Vector2(_viewSize.x/scale,height);
        }

        private float BottomInset => Mathf.Max(0,(_viewSize.y-900)*.5f-_viewCenter.y);

        // Translate the whole illustrated bridge, including its gate and animated props.
        // The small sky and brick extensions take up the difference above and below.
        private float CourtLift => _desktop ? 32 : 100;

        private void LayoutLandscape()
        {
            if (!_court) return;
            _ground.sizeDelta=_viewSize;
            _ground.anchoredPosition=_viewCenter;
            CoverView(_modalDim);
            CoverView(_resultDim);
            if (_saleConfirm)
            {
                CoverView(_saleConfirm);
                if (_salePanel)
                {
                    _salePanel.anchoredPosition=-_overlayCenter;
                    _salePanel.localScale=Vector3.one*_uiScale;
                }
            }
            if (_titleArt)
            {
                _titleArt.anchoredPosition=_viewCenter;
                _titleArt.localScale=Vector3.one*Mathf.Max(_viewSize.x/1600,_viewSize.y/900);
            }
            float top=Mathf.Max(0,(_viewSize.y-900)*.5f+_viewCenter.y);
            float lift=CourtLift;
            float skyHeight=110-lift+top, brickHeight=90+lift+BottomInset;
            WideBand(_sky,450+top-skyHeight*.5f,skyHeight);
            WideBand(_night,450+top-skyHeight*.5f,skyHeight);
            WideBand(_court.rectTransform,-10+lift,700);
            WideBand(_brick,-450-BottomInset+brickHeight*.5f,brickHeight);
            WideBand(_castle,lift,900);
            foreach (var (art,x) in _fortArt)
                if (art) art.anchoredPosition=new Vector2(FortX(x),art.anchoredPosition.y);
        }

        private float FortX(float x) => SiegePanorama.Map(x,_viewSize.x)-_viewSize.x*.5f;

        private static void SetSpan(RectTransform box,float x,float width)
        {
            box.anchoredPosition=new Vector2(x,box.anchoredPosition.y);
            box.sizeDelta=new Vector2(width,box.sizeDelta.y);
        }

        private void LayoutTouchTray()
        {
            if (!_touchFight || !_touchFight.parent.gameObject.activeInHierarchy) return;
            float inset=BottomInset/HandScale;
            WideBand(_touchBar,0,110,HandScale);
            WideBand(_touchRule,54,2,HandScale);
            WideBand(_touchBase,-359-inset*.5f,182+inset,HandScale);
            if (_resultShade) WideBand(_resultShade,-359-inset*.5f,182+inset,HandScale);

            // Distribute the additional width among the six touch targets. Text,
            // suit symbols and card faces keep their original pixel aspect ratio.
            float add=Mathf.Min(120,_sideRoom*.55f);
            for (int i=0;i<5;i++)
            {
                float x=137+250*i-800+(i-2.5f)*add;
                SetSpan(_touchTiles[i],x,240+add);
                SetSpan(_focusTiles[i],x,246+add);
                SetSpan(_touchInspect[i],0,240+add);
                _bars[i].parent.localScale=new Vector3(1+add/201,1,1);
            }
            SetSpan(_touchFight,618+add*2.5f,272+add);
            if (_touchSkip) SetSpan(_touchSkip,618+add*2.5f,272+add);
            SetSpan(_touchGuide,548+add*2.25f,130+add*.5f);
            SetSpan(_resetArmy,688+add*2.75f,130+add*.5f);
            _touchCards.anchoredPosition=Vector2.left*(add*3);
        }
    }
}
