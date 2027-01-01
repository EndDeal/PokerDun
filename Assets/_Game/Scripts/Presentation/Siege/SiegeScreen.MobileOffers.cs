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
                string status=remaining==0 ? "이번 판 모두 사용" : !can ? "바꿀 유물이 부족해요" :
                    reward ? $"이번 판 무료 {remaining}회 남음" : $"이번 판 {remaining}회 남음";
                RewardButton(reward ? "보상 다시 뽑기" : "무료 다시 뽑기",status,
                    reward ? 355 : 290,88,108,FreeReroll,can);
                return;
            }

            FreeMarketButton(display,can);
            int left=_run.FreePotionLeft;
            bool full=_run.Potions>=_data.PotionCapacity;
            bool available=FreePotionAvailable();
            string bag=full ? "가방 가득 참" : available ? $"가방 {_run.Potions}/{_data.PotionCapacity}" : "모두 품절";
            // Keep the free bottle next to the bag, away from both the paid stock and the mana reroll.
            RewardButton("물약 1병 받기",left==0 ? "이번 판 수령 완료" : $"무료 {left}회 남음 · {bag}",
                582,816,94,ChooseFreePotion,available);

            void RewardButton(string title,string detail,int x,int y,int height,System.Action action,bool enabled)
            {
                var button=Pic(display,"Button",x,y,378,height);
                Click(button,title,action,enabled);
                Label(button,title,189,height/2-15,342,38,26,enabled ? "#9DF0CC" : Lilac);
                Label(button,detail,189,height/2+17,342,32,21,enabled ? White : Lilac).name="RewardStatus";
            }
        }

        private void FreeMarketButton(RectTransform display,bool can)
        {
            var button=Pic(display,"Button",582,88,378,108);
            Click(button,"무료 다시 뽑기",FreeReroll,can);
            string mint=can ? "#9DF0CC" : Lilac;
            RerollArrows(button,62,54,mint);
            var tag=Pic(button,null,136,54,86,40,can ? mint : "#514562");
            tag.name="FreeRerollTag";
            Label(tag,"무료",43,20,80,36,25,can ? "#142B2A" : Lilac);
            Label(button,"다시 뽑기",252,54,144,40,27,can ? White : Lilac);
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
            Label(box,$"원하는 물약 아래 ‘받기’를 눌러 주세요.    가방 {_run.Potions}/{_data.PotionCapacity}",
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
