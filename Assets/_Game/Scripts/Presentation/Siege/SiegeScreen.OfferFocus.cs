using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private readonly RectTransform[] _choices=new RectTransform[3];
        private readonly Image[] _choiceShades=new Image[3];
        private readonly float[] _choiceWeight=new float[3];
        private int _hoveredChoice=-1;
        private float _choiceScale;
        private Vector2? _salePointer;

        // A stationary pointer over the old confirm button will enter the new card below it.
        private void CloseSaleFocus()
        {
            _hoveredChoice=-1;
            if (_desktop && Mouse.current!=null)
                _salePointer=Mouse.current.position.ReadValue();
        }

        private void ResetChoiceFocus()
        {
            _hoveredChoice=-1;
            _salePointer=null;
            for (int i=0;i<_choices.Length;i++)
            {
                _choices[i]=null;
                _choiceShades[i]=null;
                _choiceWeight[i]=0;
            }
        }

        private void AddChoiceFocus(RectTransform card,int slot)
        {
            if (!_desktop || _run.BoughtRelic) return;
            _choiceScale=card.localScale.x;
            _choices[slot]=card;
            // The shade follows the silhouette of the frame and never intercepts tags or clicks.
            var shade=Pic(card,"RelicFrame",203,251,406,502,"#00000000").GetComponent<Image>();
            shade.name="OfferDim";
            _choiceShades[slot]=shade;
            card.GetComponent<SiegeButton>().Hover=over=>
            {
                if (_choices[slot]!=card) return;
                if (over) _hoveredChoice=slot;
                else if (_hoveredChoice==slot) _hoveredChoice=-1;
            };
        }

        private void AnimateChoiceFocus()
        {
            if (!_choices[0]) return;
            if (_saleConfirm || _turnSlot>=0) _hoveredChoice=-1;
            if (_salePointer.HasValue &&
                (Mouse.current==null || (Mouse.current.position.ReadValue()-_salePointer.Value).sqrMagnitude>=9))
                _salePointer=null;
            int focus=_salePointer.HasValue ? -1 : _hoveredChoice;
            for (int i=0;i<_choices.Length;i++)
            {
                float target=focus<0 ? 0 : focus==i ? 1 : -1;
                float from=_choiceWeight[i];
                if (from==target) continue;
                float value=Mathf.MoveTowards(from,target,Time.unscaledDeltaTime*(from*target<0 ? 20 : 12));
                _choiceWeight[i]=value;
                float weight=Mathf.SmoothStep(0,1,Mathf.Abs(value));
                float scale=value>0 ? 1+.05f*weight : 1-.04f*weight;
                _choices[i].localScale=Vector3.one*(_choiceScale*scale);
                _choiceShades[i].color=new Color(0,0,0,value<0 ? .36f*weight : 0);
            }
        }

        private bool LastMarket => _run.Wave==_data.Layouts.Length;

        // The two prices share a single visit. Keep the same pixel arrows at both tap targets.
        private void RerollArrows(RectTransform button,int x,int y,string tint)
        {
            var icon=Node(button,"RerollArrows",x,y,40,40);
            for (int side=-1;side<=1;side+=2)
            {
                Pic(icon,null,20-side*2,20-side*10,24,5,tint);
                Pic(icon,null,20-side*14,20-side*5,5,9,tint);
                Pic(icon,null,20+side*10,20-side*10,5,17,tint);
                Pic(icon,null,20+side*14,20-side*10,5,11,tint);
                Pic(icon,null,20+side*18,20-side*10,4,5,tint);
            }
        }

        private void RerollButton(RectTransform display)
        {
            if (Practice || _run.BoughtRelic) return;
            var b=Pic(display,"Button",1341,816,342,94);
            bool can=_run.CanReroll;
            Click(b,"다시 뽑기",RerollOffers,can);
            if (_run.Rerolled)
            {
                Label(b,"다시 뽑기 완료",171,31,302,38,26,Lilac);
                Label(b,LastMarket ? "마지막 상점" : "방문당 1회",171,63,302,32,21,Lilac);
                return;
            }
            string color=can ? Gold : Lilac;
            RerollArrows(b,48,46,color);
            Label(b,"다시 뽑기",139,31,141,38,26,color);
            Pic(b,null,261,32,100,40,can ? "#23192C" : "#291930").name="RerollPrice";
            ManaLabel(b,267,32,_run.RerollCost,true,can);
            string detail=!can ? LastMarket ? "마지막 상점 · 마력 부족" : "마력 부족" :
                MobileOffersEnabled && _run.CanFreeReroll ? "무료와 합쳐 방문당 1회" :
                LastMarket ? "마지막 상점 · 1회 가능" : "방문당 1회";
            Label(b,detail,188,65,288,32,21,can ? White : "#FFBCB0").name="RerollStatus";
        }

        private void RerollOffers()
        {
            if (!_run.TryReroll()) return;
            SaveProgress();
            _protectUntil=Time.unscaledTime+.18f;
            Fx(Deals[0],.14f);
            Redraw();
        }
    }
}
