using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private RectTransform _saleConfirm, _salePanel;
        private static readonly string[] StockNames={"물약 구매","물약 구매 2","물약 구매 3"};
        private static readonly string[] SaleNames={"물약 판매 1","물약 판매 2","물약 판매 3"};

        private const float ShopCardScale=.935f;
        private const float ShopTurnSeconds=.34f;
        private readonly RectTransform[] _turningBacks=new RectTransform[2];
        private int _turningCount;
        private bool _turnAfterPurchase;

        // Only the successful purchase draws the transition. All later draws, including
        // potion sales and settings changes, derive the final face from owned relics.
        private void ClosedShopCard(RectTransform card,int slot,bool animate)
        {
            card.name="Relic"+slot;
            var button=card.gameObject.AddComponent<SiegeButton>();
            button.interactable=false;
            button.transition=Selectable.Transition.None;
            button.navigation=new Navigation { mode=Navigation.Mode.None };
            // No Click, Tip or OfferSynergies. Even during the turn there is no
            // raycastable content and no reference to the retired merchandise.
            if (animate) Pic(card,"MerchantSeal",203,251,112,112);
            var back=Pic(card,"Back",203,251,406,502,"#CEC2DC");
            back.name="RelicBack";
            Pic(card,null,203,540,232,56,"#181128DD");
            Label(card,"판매 종료",203,540,222,50,25,Lilac);
            if (!animate) return;
            back.gameObject.SetActive(false);
            _turningBacks[_turningCount++]=back;
        }

        private void AnimateShopCards()
        {
            float progress=Mathf.Clamp01((_fxTime-_offerSince)/ShopTurnSeconds);
            float width=Mathf.Max(.03f,Mathf.Abs(Mathf.Cos(progress*Mathf.PI)));
            var scale=new Vector3(width,1,1)*ShopCardScale;
            for (int i=0;i<_turningCount;i++)
            {
                var back=_turningBacks[i];
                back.parent.localScale=scale;
                if (progress>=.5f && !back.gameObject.activeSelf) back.gameObject.SetActive(true);
            }
            if (progress>=1) ClearShopTurn();
        }

        private void ClearShopTurn()
        {
            while (_turningCount>0) _turningBacks[--_turningCount]=null;
        }

        private void BuyStock(int slot)
        {
            if (!_run.BuyPotion(slot)) return;
            SaveProgress();
            Fx("Buy", .19f);
            PurchaseAudio();
            _protectUntil=Time.unscaledTime+.18f;
            Redraw();
        }

        private void ShopPotion(RectTransform display)
        {
            bool full=_run.Potions>=_data.PotionCapacity;
            string line=_run.BoughtRelic && _run.BoughtPotion ? "다음에 또 와!" :
                _run.BoughtRelic ? "안목이 좋다냥!" : _run.BoughtPotion ? "물약은 살살 다뤄 줘!" :
                _run.SaleSlot>=0 ? "할인 상품도 있다냥!" : "어서 와, 마왕님!";
            if (!Practice)
            {
                var speech=Pic(display,"Panel",208,81,357,104);
                Label(speech,line,178,52,322,56,23,Gold);
            }
            for(int i=0;i<SiegeRun.ShopPotionCount;i++)
            {
                int slot=i;
                var kind=_run.ShopPotionAt(slot);
                bool sold=_run.BoughtPotionAt(slot);
                int price=_run.PotionPriceAt(slot);
                bool sale=price<_data.PotionPrice && !sold && !full;
                bool can=_run.CanBuyPotionAt(slot);
                var bottle=Pic(display,"Button",88+120*i,645,112,224);
                Click(bottle,StockNames[i],()=>BuyStock(slot),can);
                Tip(bottle,()=>PotionHint(kind),kind:TipKind.MarketPotion);
                bottle.GetComponent<SiegeButton>().InspectOnHold=true;
                Label(bottle,PotionName(kind).Split(' ')[0],56,36,86,36,25,PotionTint(kind),true);
                var image=Bottle(bottle,kind,56,sale ? 80 : 103,sale ? 58 : 79);
                if (sold) image.color=Ink("#A69BB980");
                Pic(bottle,null,56,sale ? 184 : 178,88,45,"#191129");
                if (sold || full)
                    Label(bottle,sold ? "품절" : "가득 참",56,178,85,40,22,sold ? Gold : Lilac);
                else
                {
                    if (sale)
                    {
                        Label(bottle,$"-{_data.SalePercent}%",56,119,85,28,22,"#FFBC99",true);
                        Label(bottle,"정가",39,146,43,27,18,"#E4D8EB");
                        Label(bottle,_data.PotionPrice.ToString(),76,146,32,27,18,"#E4D8EB");
                    }
                    ManaLabel(bottle,61,sale ? 184 : 178,price,true,price<=_run.Mana);
                }
                if (Practice && can && slot==0) _practiceBuy=bottle;
            }
            PotionInventory(display,166,813,72);
            Label(display,$"{_run.Potions}/{_data.PotionCapacity}",322,794,80,42,24,Lilac);
            Label(display,"판매",322,831,80,37,21,_run.Potions>0 ? Gold : Lilac);
        }

        private void EnableSale(RectTransform cell,int slot,SiegePotion kind)
        {
            bool can=_run.CanSellPotionAt(slot) && (!Practice || _run.BoughtPotion && !_practiceSold);
            Click(cell,SaleNames[slot],()=>AskSale(slot),can);
            Tip(cell,()=>PotionHint(kind),kind:TipKind.MarketPotion);
            cell.GetComponent<SiegeButton>().InspectOnHold=true;
            if (Practice && can) _practiceSale=cell;
        }

        private void CancelSale()
        {
            if (!_saleConfirm) return;
            _saleConfirm.gameObject.SetActive(false);
            Destroy(_saleConfirm.gameObject);
            _saleConfirm=null;
            CloseSaleFocus();
            if (Practice) RefreshCoach();
            _protectUntil=Time.unscaledTime+.18f;
        }

        private void AskSale(int slot)
        {
            if (_saleConfirm || !_run.CanSellPotionAt(slot)) return;
            HideTip();
            var item=_run.PotionAt(slot);
            int price=_run.PotionSellPriceAt(slot);
            _saleConfirm=Pic(_modal,null,800,450,1600,900,"#080615DA");
            _saleConfirm.GetComponent<Image>().raycastTarget=true;
            _saleConfirm.name="ConfirmBottleSale";
            if (Practice) RefreshCoach();
            CoverView(_saleConfirm);
            var box=_salePanel=Pic(_saleConfirm,"Panel",_overlaySize.x*.5f,_overlaySize.y*.5f,624,385);
            box.anchoredPosition=-_overlayCenter;
            box.localScale=Vector3.one*_uiScale;
            Label(box,"물약 판매",312,60,510,60,35,Gold,true);
            Bottle(box,item,170,140,70);
            Label(box,PotionName(item),353,139,275,55,31,PotionTint(item),true);
            Pic(box,"Mana",276,211,36,36);
            Label(box,"+"+price,343,211,94,55,32,"#96EFF9",true);
            _protectUntil=Time.unscaledTime+.18f;
            ButtonAt(box,"취소",184,300,224,91,CancelSale,true,Lilac);
            var confirm=ButtonAt(box,"판매 확정",440,300,224,91,()=>{
                if (!_saleConfirm || _run.PotionAt(slot)!=item || !_run.SellPotion(slot)) return;
                SaveProgress();
                Fx("Sell", .18f);
                if (Practice) _practiceSold=true;
                _protectUntil=Time.unscaledTime+.18f;
                Redraw();
                CloseSaleFocus();
            });
            if (Practice) PracticeGlove(box).Follow(confirm,.89f,.5f,90);
        }
    }
}
