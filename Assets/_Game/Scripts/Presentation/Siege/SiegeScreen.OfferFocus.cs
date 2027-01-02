using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private readonly RectTransform[] _choices=new RectTransform[3];
        private readonly Image[] _choiceShades=new Image[3];
        private readonly Image[] _marketFrames=new Image[3];
        private readonly Graphic[] _marketActions=new Graphic[3];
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
                _marketFrames[i]=null;
                _marketActions[i]=null;
                _choiceWeight[i]=0;
            }
        }

        private void AddChoiceFocus(RectTransform card,int slot)
        {
            if ((!_desktop && !_run.IsMarket) || _run.BoughtRelic) return;
            _choiceScale=card.localScale.x;
            _choices[slot]=card;
            // The shade follows the silhouette of the frame and never intercepts tags or clicks.
            if (_desktop)
            {
                var shade=Pic(card,"RelicFrame",203,251,406,502,"#00000000").GetComponent<Image>();
                shade.name="OfferDim";
                _choiceShades[slot]=shade;
            }
            card.GetComponent<SiegeButton>().Hover=over=>
            {
                if (_choices[slot]!=card) return;
                if (over) _hoveredChoice=slot;
                else if (_hoveredChoice==slot) _hoveredChoice=-1;
            };
        }

        // Called after the price is attached. Keep the price, grade and set tags at full contrast.
        private void BindMarketAction(RectTransform card,SiegeButton button)
        {
            for (int slot=0;slot<_choices.Length;slot++)
            {
                if (_choices[slot]!=card) continue;
                _marketFrames[slot]=card.GetComponent<Image>();
                if (button.interactable)
                {
                    _marketActions[slot]=button.targetGraphic;
                    // Give the two Korean glyphs enough pixels on the 800 x 360 viewport.
                    var buy=card.Find("BuyStatus").GetComponent<TMP_Text>();
                    buy.color=new Color32(30,14,54,255);
                    buy.fontSize=buy.fontSizeMax=30;
                    buy.fontSizeMin=27;
                    buy.fontStyle=FontStyles.Bold;
                }
                TintMarketChoice(slot,0);
                return;
            }
        }

        private void TintMarketChoice(int slot,float value)
        {
            if (!_marketFrames[slot]) return;
            // Violet at rest, mint on inspection. Amber is reserved for new set tiers.
            float amount=Mathf.Clamp01(value);
            _marketFrames[slot].color=Color.Lerp(new Color32(171,176,217,255),Color.white,amount);
            if (_marketActions[slot])
                _marketActions[slot].color=Color.Lerp(new Color32(224,211,255,255),new Color32(152,255,216,255),amount);
        }

        private void AnimateChoiceFocus()
        {
            if (!_choices[0]) return;
            if (_saleConfirm || _turnSlot>=0) _hoveredChoice=-1;
            if (_salePointer.HasValue &&
                (Mouse.current==null || (Mouse.current.position.ReadValue()-_salePointer.Value).sqrMagnitude>=9))
                _salePointer=null;
            int focus=_salePointer.HasValue ? -1 : _hoveredChoice;
            // Touch has no persistent hover. A tap on the art or either tag keeps that
            // card lit for the lifetime of the existing inspection, without moving hit targets.
            if (!_desktop && focus<0 && !_saleConfirm && _inspecting && _tipKind==TipKind.OfferSet)
                for (int slot=0;slot<_choices.Length;slot++)
                    if (_choices[slot] && _inspecting.IsChildOf(_choices[slot])) { focus=slot; break; }
            for (int i=0;i<_choices.Length;i++)
            {
                float target=focus<0 ? 0 : focus==i ? 1 : -1;
                float from=_choiceWeight[i];
                if (from==target) continue;
                float value=_desktop ? Mathf.MoveTowards(from,target,Time.unscaledDeltaTime*(from*target<0 ? 20 : 12)) : target;
                _choiceWeight[i]=value;
                TintMarketChoice(i,value);
                if (!_desktop) continue;
                float weight=Mathf.SmoothStep(0,1,Mathf.Abs(value));
                float scale=value>0 ? 1+.05f*weight : 1-.04f*weight;
                _choices[i].localScale=Vector3.one*(_choiceScale*scale);
                _choiceShades[i].color=new Color(0,0,0,value<0 ? .36f*weight : 0);
            }
        }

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
            if (Practice) return;
            bool paired=MobileOffersEnabled;
            if (paired && display.Find(LeaveCaption) is RectTransform leave)
                leave.anchoredPosition=new Vector2(1427-display.sizeDelta.x*.5f,leave.anchoredPosition.y);
            if (_run.BoughtRelic) return;
            var b=Pic(display,"Button",paired ? 1120 : 1341,816,280,94);
            bool can=_run.CanReroll;
            Click(b,"다시 뽑기",RerollOffers,can);
            if (_run.Rerolled)
            {
                Label(b,"다시 뽑기 완료",140,47,240,38,25,Lilac);
                return;
            }
            string color=can ? "#B3F3FF" : Lilac;
            RerollArrows(b,37,47,color);
            Label(b,"다시 뽑기",119,47,112,40,23,can ? White : Lilac);
            Pic(b,null,221,47,84,40,can ? "#23192C" : "#291930").name="RerollPrice";
            ManaLabel(b,229,47,_run.RerollCost,true,can);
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
