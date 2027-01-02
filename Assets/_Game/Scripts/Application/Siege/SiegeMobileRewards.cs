namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        private int _freeOpeningUsed, _freeMarketUsed, _freeEliteUsed, _freePotionUsed;

        // Capability belongs to the current device. Only the spent allowances belong to the run.
        public bool MobileRewardsEnabled { get; private set; }
        public void EnableMobileRewards() => MobileRewardsEnabled = !IsPractice;
        public int FreeOpeningLeft => MobileRewardsEnabled ? _balance.FreeOpeningLimit - _freeOpeningUsed : 0;
        public int FreeMarketLeft => MobileRewardsEnabled ? _balance.FreeMarketLimit - _freeMarketUsed : 0;
        public int FreeEliteLeft => MobileRewardsEnabled ? _balance.FreeEliteLimit - _freeEliteUsed : 0;
        public int FreePotionLeft => MobileRewardsEnabled ? _balance.FreePotionLimit - _freePotionUsed : 0;

        public bool CanFreeReroll
        {
            get
            {
                if (!MobileRewardsEnabled || Phase != "offer" || _offer.Count != 3) return false;
                if (IsMarket)
                {
                    if (FreeMarketLeft == 0 || Rerolled || BoughtRelic) return false;
                }
                else if (EliteReward)
                {
                    if (FreeEliteLeft == 0 || Wave is not (10 or 20 or 30 or 40)) return false;
                }
                else if (Wave != 1 || FreeOpeningLeft == 0) return false;

                int count = 0;
                foreach (int id in IsMarket ? _market : _eligibleRelics)
                {
                    if (Wave == 1 && id == 9 || _offer.Contains(id) || !CanAcquire(id)) continue;
                    if (++count == 3) return true;
                }
                return false;
            }
        }

        public bool TryFreeReroll()
        {
            if (!CanFreeReroll) return false;
            if (IsMarket)
            {
                StockMarket(true);
                Rerolled = true;
                _freeMarketUsed++;
            }
            else if (EliteReward)
            {
                if (!TryDraftRelics(false, true)) return false;
                _freeEliteUsed++;
            }
            else
            {
                if (!TryDraftRelics(true, true)) return false;
                // Both the saved opening and the next run's exclusion refer to the final offer.
                Opening = _offer.ToArray();
                _freeOpeningUsed++;
            }
            return true;
        }

        public bool CanFreePotionAt(int slot) => FreePotionLeft > 0 && HasPotionStockAndSpace(slot) &&
            !IsSpecial(ShopPotionAt(slot));

        public bool TryFreePotion(int slot)
        {
            if (!CanFreePotionAt(slot)) return false;
            TakeShopPotion(slot);
            _freePotionUsed++;
            return true;
        }
    }
}
