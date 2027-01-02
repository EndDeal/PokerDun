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
        private const string MarketHint="유물은 딱 하나만";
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

        private string MerchantLine(bool full)
        {
            if (_run.Adventures)
            {
                if (_run.BoughtRelic)
                {
                    int grade=RelicGrade(_run.Relics[_run.Relics.Count-1]);
                    if (grade>=5) return $"{Grades[grade]} 유물! 눈부시다냥!";
                    if (grade>=2) return $"{Grades[grade]} 유물을 골랐구나!";
                }
                else
                {
                    int cheapest=int.MaxValue;
                    foreach (int id in _run.Offer) cheapest=Mathf.Min(cheapest,_run.RelicPrice(id));
                    if (_run.Mana<cheapest && cheapest<int.MaxValue)
                        return $"마력 {cheapest-_run.Mana} 더 모으면 돼!";
                    var visits=_run.EncounterLog;
                    if (!_run.BoughtPotion && visits.Count>=2 &&
                        !visits[visits.Count-1].Passed && !visits[visits.Count-1].Positive &&
                        !visits[visits.Count-2].Passed && !visits[visits.Count-2].Positive)
                        return "운이 안 풀릴 땐 쉬어 가!";
                    if (!_run.BoughtPotion && _history?.Records.Count>=2 &&
                        !_history.Records[0].Won && !_history.Records[1].Won)
                        return _run.Wave%10==5 ? "이번엔 내가 응원할게!" : "여기까지 잘 왔다냥!";
                }
                if (full) return "가방에서 하나 팔아 봐!";
                if (_run.BoughtPotionAt(2)) return "다섯 장을 다 보고 써 봐!";
                if (!_run.BoughtRelic && !_run.BoughtPotion && _run.SaleSlot<0)
                    return _run.Wave%10==5 ? "새 물건을 들여왔다냥!" : "먼 길 오느라 고생했어!";
            }
            return _run.BoughtRelic && _run.BoughtPotion ? "다음에 또 와!" :
                _run.BoughtRelic ? "안목이 좋다냥!" : _run.BoughtPotion ? "잘 써 줘, 마왕님!" :
                _run.SaleSlot>=0 ? "할인 상품도 있다냥!" : "어서 와, 마왕님!";
        }

        private void SaleTag(RectTransform panel,int x,int y)
        {
            var tag=Pic(panel,null,x,y,82,34,"#FFB66B");
            tag.name="SaleBadge";
            Pic(tag,null,41,17,88,26,"#FFB66B");
            Label(tag,$"-{_data.SalePercent}%",41,17,82,34,24,"#48162B",true);
        }

        private static string BeforeSale(int amount) => $"<color=#FFBE87>할인 전 {amount}</color>";

        private void MarketPrice(RectTransform parent,int x,int y,int amount,bool affordable)
        {
            // Keep the same mana crystal and colours as the wallet. Centre the pair
            // for two digits and reserve the full width for a marked-up joker.
            var cost=ManaLabel(parent,x+(amount>=100 ? -3 : 5),y,amount,true,affordable);
            cost.rectTransform.sizeDelta=new Vector2(62,44);
            cost.rectTransform.anchoredPosition=new Vector2(18,0);
            cost.fontSize=cost.fontSizeMax=34;
            cost.fontSizeMin=29;
            cost.fontStyle=TMPro.FontStyles.Bold;
        }

        private void ShopPotion(RectTransform display)
        {
            _practiceBuys.Clear();
            _practiceSales.Clear();
            _practiceBuy=_practiceSale=null;
            bool full=_run.Potions>=_data.PotionCapacity;
            if (!Practice)
            {
                int modifier=_run.MerchantModifier;
                string line=MerchantLine(full);
                var speech=Pic(display,"Panel",208,81,357,104);
                bool hint=MobileOffersEnabled && _coach && _run.Wave==5;
                bool doubleLine=hint || modifier!=0;
                string first=modifier==0 ? line : $"모든 물건 {Mathf.Abs(modifier)}% "+(modifier<0 ? "할인" : "할증");
                Label(speech,first,178,doubleLine ? 34 : 52,322,doubleLine ? 38 : 56,23,
                    modifier==0 ? White : modifier<0 ? "#9DF0CC" : "#FFBC99").name="MerchantSpeech";
                if (hint) Label(speech,"7/7  "+MarketHint,178,70,322,34,20,White).name="MarketHint";
                else if (modifier!=0) Label(speech,line,178,70,322,34,21,White).name="MerchantReply";
            }
            for(int i=0;i<SiegeRun.ShopPotionCount;i++)
            {
                int slot=i;
                var kind=_run.ShopPotionAt(slot);
                bool sold=_run.BoughtPotionAt(slot);
                int visitPrice=_run.VisitPrice(_run.StockBasePrice(slot));
                int price=_run.PotionPriceAt(slot);
                bool sale=price<visitPrice && !sold && !full;
                bool can=_run.CanBuyPotionAt(slot);
                // Keep the upper label and bottle available for inspection. The whole
                // width of the lower sign is the tap target, including the mana chip.
                var bottle=Pic(display,null,88+120*i,644,112,242,"#241934");
                Click(bottle,StockNames[i],()=>BuyStock(slot),can);
                var buy=StockPriceButton(bottle,can);
                string hintText=PotionHint(kind)+(sale ? "\n"+BeforeSale(visitPrice) : "");
                Tip(bottle,()=>hintText,kind:TipKind.MarketPotion);
                bottle.GetComponent<SiegeButton>().InspectOnHold=true;
                Pic(bottle,null,56,2,112,4,PotionTint(kind)+"99");
                bool special=SiegeRun.IsSpecial(kind);
                string title=special ? SpecialShortName(kind) : PotionName(kind).Split(' ')[0];
                Label(bottle,title,56,25,106,36,title.Length>3 ? 22 : 25,PotionTint(kind),true);
                var image=Bottle(bottle,kind,56,sale ? 76 : 92,sale ? 60 : 80);
                if (sold)
                {
                    image.color=Ink("#A69BB980");
                    if (special) image.gameObject.AddComponent<CanvasGroup>().alpha=.55f;
                }
                if (sold || full)
                    Label(buy,sold ? "품절" : "가득 참",56,49,90,44,22,Lilac);
                else
                {
                    if (sale) SaleTag(bottle,63,125);
                    bool affordable=price<=_run.Mana;
                    if (!affordable) Label(buy,"부족",56,26,90,30,21,"#FFACA9");
                    MarketPrice(buy,56,affordable ? 49 : 64,price,affordable);
                }
                if (Practice && can)
                {
                    _practiceBuys.Add(buy);
                    if (!_practiceBuy) _practiceBuy=buy;
                }
            }
            PotionInventory(display,166,813,72);
            Label(display,$"{_run.Potions}/{_data.PotionCapacity}",322,794,80,42,24,Lilac);
            Label(display,"판매",322,831,80,37,21,_run.Potions>0 ? White : Lilac);
        }

        // Keep the full hit area (also the practice hand's target) around a compact price.
        private RectTransform StockPriceButton(RectTransform bottle,bool can)
        {
            var button=bottle.GetComponent<SiegeButton>();
            var area=Node(bottle,"CardAction",56,193,112,98);
            button.ActionArea=area;
            var face=Pic(area,"Button",56,49,110,can ? 68 : 88,can ? "#C6EFFF" : "#927F9F");
            face.name=can ? "ActionFace" : "Unavailable";
            if (can)
            {
                SiegeInlay.ActionFace(face,Ink("#23334F"),Ink("#6194A6"),Ink("#15162D"));
                button.targetGraphic=face.GetComponentInChildren<SiegeInlay>(true);
            }
            else button.targetGraphic=face.GetComponent<Image>();
            return area;
        }

        private void EnableSale(RectTransform cell,int slot,SiegePotion kind)
        {
            bool can=_run.CanSellPotionAt(slot) && (!Practice || _run.BoughtPotion && !_practiceSold);
            Click(cell,SaleNames[slot],()=>AskSale(slot),can);
            Tip(cell,()=>PotionHint(kind),kind:TipKind.MarketPotion);
            cell.GetComponent<SiegeButton>().InspectOnHold=true;
            if (Practice && can)
            {
                _practiceSales.Add(cell);
                _practiceSale=cell;
            }
        }

        private void CancelSale()
        {
            if (!_saleConfirm) return;
            Destroy(_saleConfirm.gameObject);
            ResetMobileOffers();
            CloseSaleFocus();
            if (Practice) RefreshCoach();
            _protectUntil=Time.unscaledTime+.18f;
        }

        // Both bottle dialogs use the same input shield, back action and safe-area layout.
        private RectTransform OpenBottlePanel(string name,int width,int height)
        {
            HideTip();
            _saleConfirm=Pic(_modal,null,800,450,1600,900,"#080615DA");
            _saleConfirm.GetComponent<Image>().raycastTarget=true;
            _saleConfirm.name=name;
            if (Practice) RefreshCoach();
            CoverView(_saleConfirm);
            var box=_salePanel=Pic(_saleConfirm,"Panel",_overlaySize.x*.5f,_overlaySize.y*.5f,width,height);
            box.anchoredPosition=-_overlayCenter;
            box.localScale=Vector3.one*_uiScale;
            _protectUntil=Time.unscaledTime+.18f;
            return box;
        }

        private void AskSale(int slot)
        {
            if (_saleConfirm || !_run.CanSellPotionAt(slot)) return;
            var item=_run.PotionAt(slot);
            int price=_run.PotionSellPriceAt(slot);
            var box=OpenBottlePanel("ConfirmBottleSale",624,385);
            Label(box,SiegeRun.IsSpecial(item) ? "특수 카드 판매" : "물약 판매",312,60,510,60,35,Gold,true);
            Bottle(box,item,170,140,70);
            Label(box,PotionName(item),353,139,275,55,31,PotionTint(item),true);
            Pic(box,"Mana",276,211,36,36);
            Label(box,"+"+price,343,211,94,55,32,"#96EFF9",true).name="SaleAmount";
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
