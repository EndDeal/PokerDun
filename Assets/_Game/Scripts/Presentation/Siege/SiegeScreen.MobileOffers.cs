using PokerDungeon.Application.Siege;
using UnityEngine;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private bool MobileOffersEnabled => !_desktop && _run is { MobileRewardsEnabled:true, Phase:"offer" } && !Practice;

        // The chooser exists only while its shop overlay is on screen. No selection is saved.
        private void ResetMobileOffers()
        {
            if (_saleConfirm) _saleConfirm.gameObject.SetActive(false);
            _saleConfirm=_salePanel=null;
        }

        private void MobileOfferButtons(RectTransform display)
        {
            bool shop=_run.IsMarket, reward=_run.EliteReward;
            bool can=_run.CanFreeReroll;
            if (!shop)
            {
                int remaining=reward ? _run.FreeEliteLeft : _run.FreeOpeningLeft;
                string status=remaining==0 ? "모두 사용함" : !can ? "남은 유물 부족" :
                    reward ? $"무료 {remaining}회 남음" : $"{remaining}회 남음";
                RewardButton(reward ? "보상 다시 뽑기" : "무료 다시 뽑기",status,
                    reward ? 355 : 290,88,108,FreeReroll,can);
                return;
            }

            FreeMarketButton(display,can);
            int left=_run.FreePotionLeft;
            bool full=_run.Potions>=_data.PotionCapacity;
            bool available=FreePotionAvailable();
            string detail=left==0 ? "받기 완료" : full ? "가방 가득 참" : !available ? "모두 품절" :
                $"무료 {left}회 · 가방 {_run.Potions}/{_data.PotionCapacity}";
            // The bottle is next to the bag. Both rerolls share the rest of the row with Leave.
            RewardButton("물약 1병 받기",detail,535,816,94,ChooseFreePotion,available);

            void RewardButton(string title,string detail,int x,int y,int height,System.Action action,bool enabled)
            {
                int width=shop ? 286 : 378;
                var button=Pic(display,"Button",x,y,width,height);
                Click(button,title,action,enabled);
                Label(button,title,width/2,height/2-15,width-32,38,26,enabled ? "#9DF0CC" : Lilac);
                Label(button,detail,width/2,height/2+17,width-32,32,21,enabled ? White : Lilac).name="RewardStatus";
            }
        }

        private void FreeMarketButton(RectTransform display,bool can)
        {
            var button=Pic(display,"Button",829,816,258,94);
            Click(button,"무료 다시 뽑기",FreeReroll,can);
            string mint=can ? "#9DF0CC" : Lilac;
            RerollArrows(button,37,47,mint);
            var tag=Pic(button,null,96,47,64,40,can ? mint : "#514562");
            tag.name="FreeRerollTag";
            Label(tag,"무료",32,20,60,36,24,can ? "#142B2A" : Lilac);
            if (_run.FreeMarketLeft==0)
                Pic(tag,null,32,20,54,3,"#EF98AE").name="FreeRerollsSpent";
            Label(button,"다시 뽑기",185,47,112,40,23,can ? White : Lilac);
        }

        private void FreeReroll()
        {
            if (!MobileOffersEnabled || _saleConfirm || !_run.CanFreeReroll) return;
            if (!ApplyMobileReward(_run.TryFreeReroll)) return;
            Fx(Deals[0],.14f);
            Redraw();
        }

        private bool FreePotionAvailable()
        {
            for (int slot=0;slot<SiegeRun.ShopPotionCount;slot++)
                if (!SiegeRun.IsSpecial(_run.ShopPotionAt(slot)) && _run.CanFreePotionAt(slot)) return true;
            return false;
        }

        private void ChooseFreePotion()
        {
            if (!MobileOffersEnabled || _saleConfirm || !_run.IsMarket || !FreePotionAvailable()) return;
            var box=OpenBottlePanel("ChooseFreePotion",1410,710);
            Label(box,"무료 물약 1병 선택",705,62,1000,60,35,Gold,true);
            Label(box,$"가방 {_run.Potions}/{_data.PotionCapacity}",
                705,116,1210,46,25,White);
            int count=0;
            for (int i=0;i<SiegeRun.ShopPotionCount;i++)
                if (!SiegeRun.IsSpecial(_run.ShopPotionAt(i))) count++;
            int shown=0;
            for (int i=0;i<SiegeRun.ShopPotionCount;i++)
            {
                int slot=i;
                var kind=_run.ShopPotionAt(slot);
                if (SiegeRun.IsSpecial(kind)) continue;
                bool can=_run.CanFreePotionAt(slot);
                var card=Pic(box,"Panel",705+442*(shown++-(count-1)*.5f),344,420,392);
                Click(card,$"무료 물약 선택 {i+1}",()=>{
                    if (!_saleConfirm || _salePanel!=box || !MobileOffersEnabled || _run.ShopPotionAt(slot)!=kind ||
                        !_run.CanFreePotionAt(slot) || !ApplyMobileReward(()=>_run.TryFreePotion(slot))) return;
                    Fx("Buy",.19f);
                    PurchaseAudio();
                    Redraw();
                },can);
                var take=CardAction(card,210,330,358,92,can);
                var icon=Bottle(card,kind,210,76,104);
                if (!can) icon.color=Ink("#A69BB980");
                Label(card,PotionHint(kind),210,201,384,148,24,can ? White : Lilac).lineSpacing=8;
                Label(take,can ? "받기" : "품절",179,46,310,54,28,can ? "#401C23" : Lilac);
            }
            ButtonAt(box,"취소",705,620,320,94,()=>{
                CancelSale();
                // Recreate the exposed shop buttons with the post-dismissal tap guard.
                Redraw();
            },true,Lilac).name="무료 물약 취소";
        }
    }
}
