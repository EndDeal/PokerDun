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
            int left=shop ? _run.FreeMarketLeft : reward ? _run.FreeEliteLeft : _run.FreeOpeningLeft;
            bool can=_run.CanFreeReroll;
            string status=left==0 ? "이번 판 모두 사용" :
                shop && _run.BoughtRelic ? $"구매 완료 · {left}회 남음" :
                shop && _run.Rerolled ? $"이번 방문 완료 · {left}회 남음" :
                !can ? "바꿀 유물이 부족해요" :
                shop ? $"이번 판 {left}회 남음 · 방문당 1회" :
                reward ? $"이번 판 무료 {left}회 남음" : $"이번 판 {left}회 남음";
            // Align with the first relic. The merchant's MVP and the reward's MVP use opposite corners.
            RewardButton(reward ? "보상 다시 뽑기" : "무료 다시 뽑기",status,
                shop ? 582 : reward ? 355 : 290,88,108,FreeReroll,can);
            if (!shop) return;

            left=_run.FreePotionLeft;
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
                if (_run.CanFreePotionAt(slot)) return true;
            return false;
        }

        private void ChooseFreePotion()
        {
            if (!MobileOffersEnabled || _saleConfirm || !_run.IsMarket || !FreePotionAvailable()) return;
            var box=OpenBottlePanel("ChooseFreePotion",1410,710);
            Label(box,"무료 물약 1병 선택",705,62,1000,60,35,Gold,true);
            Label(box,$"원하는 물약 아래 ‘받기’를 눌러 주세요.    가방 {_run.Potions}/{_data.PotionCapacity}",
                705,116,1210,46,25,White);
            for (int i=0;i<SiegeRun.ShopPotionCount;i++)
            {
                int slot=i;
                var kind=_run.ShopPotionAt(slot);
                bool can=_run.CanFreePotionAt(slot);
                var card=Pic(box,"Panel",263+442*i,344,420,392);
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
