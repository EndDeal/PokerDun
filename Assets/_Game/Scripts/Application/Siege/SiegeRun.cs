using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public readonly struct SiegeRelicCue
    {
        public int RelicId { get; }
        public int UnitId { get; } // Zero for effects on the hand, army, mana or run.

        internal SiegeRelicCue(int relicId, int unitId)
        {
            RelicId = relicId;
            UnitId = unitId;
        }
    }

    public sealed partial class SiegeRun
    {
        // Synchronous, read-only presentation hook, just like Cue.
        public event Action<SiegeRelicCue> RelicTriggered;

        private void Trigger(int relic, SiegeUnit unit = null) =>
            RelicTriggered?.Invoke(new SiegeRelicCue(relic, unit?.Id ?? 0));

        private readonly SiegeBalance _balance;
        private readonly int _seed;
        private readonly int[] _market;
        private int _nextMarket;
        private readonly int[] _eligibleRelics;
        private readonly List<int> _offer = new List<int>();
        private readonly List<int> _relics = new List<int>();
        private readonly List<SiegeUnit> _units = new List<SiegeUnit>();
        private readonly string[] _cards = new string[5];
        private readonly List<string> _summons = new List<string>();
        private SiegeRandom _combat;
        private string[] _hand;
        private bool _raisedRank;
        private int _swappedRelic = -1;
        private readonly List<int> _summonSources = new List<int>();
        private int _nextId;
        private int _cold;
        private int _coinHands;
        private int _retained;
        private bool _discountUsed;

        public int Difficulty { get; }
        private char _echoFace;
        private bool _survivorUsed;
        public bool IsPractice { get; }
        public int Wave { get; private set; } = 1;
        public bool EliteReward { get; private set; }
        public bool CrownActive { get; private set; }
        public int InterestEarned { get; private set; }
        private bool _kingDefeated, _timeUsed;
        public int SynergyCount(int tag) => SiegeHand.SynergyCount(_balance, _relics, tag);
        public int Mana { get; private set; }
        public int Survivors
        {
            get
            {
                int count = 0;
                foreach (var unit in _units)
                    if (unit.Ally && unit.Hp > 0) count++;
                return count;
            }
        }
        public int Rank { get; private set; } = -1;
        public int Clan { get; private set; } = -1;
        public int[] Levels { get; } = new int[4];
        public string Phase { get; private set; }
        public IReadOnlyList<int> Offer => _offer;
        public IReadOnlyList<int> Relics => _relics;
        public IReadOnlyList<string> Cards => _cards;
        public IReadOnlyList<string> Summons => _summons;
        // Aligned with Summons after the fifth reveal. Negative entries come from the hand.
        public IReadOnlyList<int> SummonSources { get; }
        public IReadOnlyList<string> SummonCards { get; private set; } = Array.Empty<string>();
        public IReadOnlyList<SiegeUnit> Units => _units;
        public IReadOnlyList<int> Opening { get; private set; }
        public int HealCost => (Has(26) && !_discountUsed ? _balance.DiscountHeal : _balance.HealCost)
            + (Wave <= _healTaxUntil ? _balance.EventHealTax : 0);

        public static SiegeRun CreatePractice(string json) =>
            new SiegeRun(678, SiegeBalance.Parse(json), null, null, practice: true);

        public static SiegeRun Create(int seed, string json) => Create(seed, json, null);

        // On replay, exclude every relic offered in the previous run.
        public static SiegeRun Create(int seed, string json, IReadOnlyList<int> previousOpening)
        {
            return new SiegeRun(seed, SiegeBalance.Parse(json), previousOpening, null);
        }

        // Reproduce a particular opening independently of the market, cards and combat.
        public static SiegeRun Create(int seed, string json, IReadOnlyList<int> previousOpening, int openingSeed)
        {
            return new SiegeRun(seed, SiegeBalance.Parse(json), previousOpening, openingSeed);
        }

        public static SiegeRun CreateForProfile(int seed, string json, IReadOnlyList<int> previousOpening,
            SiegeCodex profile, int? openingSeed = null, int difficulty = 1) =>
            new SiegeRun(seed, SiegeBalance.Parse(json), previousOpening, openingSeed, profile, difficulty: difficulty);

        private SiegeRun(int seed, SiegeBalance balance, IReadOnlyList<int> previousOpening, int? openingSeed,
            SiegeCodex profile = null, bool practice = false, int difficulty = 1)
        {
            if ((uint)difficulty >= balance.DifficultyLife.Length) throw new ArgumentOutOfRangeException(nameof(difficulty));
            Difficulty = difficulty;
            IsPractice = practice;
            _seed = seed;
            SummonSources = _summonSources.AsReadOnly();
            _balance = balance;
            _potions = new SiegePotion[balance.PotionCapacity];
            _potions[0] = SiegePotion.Guard;
            _potionStock = PotionStock(seed);
            _lightningTargets = new SiegeUnit[balance.LightningTargets];
            Mana = balance.StartMana;
            var random = new SiegeRandom(seed ^ 91221);
            // Freeze unlocks at the start of a run. Discoveries this run cannot change its reward stream.
            var codex = profile ?? new SiegeCodex();
            var pool = Enumerable.Range(0, balance.Prices.Length)
                .Where(id => codex.CanOfferRelic(id, balance)).ToArray();
            _eligibleRelics = pool.Where(id => !balance.MarketOnlyRelics.Contains(id)).ToArray();
            var eligible = _eligibleRelics.Where(i => i != 9 &&
                (previousOpening == null || !previousOpening.Contains(i)));

            // Keep the seeded market stream at its original position even with an independent opening.
            var free = random.Shuffle(eligible.ToArray());
            if (openingSeed.HasValue) free = new SiegeRandom(openingSeed.Value).Shuffle(eligible.ToArray());
            // All three practice choices preserve a single summon from the fixed royal flush.
            Opening = IsPractice ? new[] { 25, 22, 16 } : free.Take(3).ToArray();

            _market = random.Shuffle(pool);
            BeginWave();
        }

        private bool Has(int id) => _relics.Contains(id);

        // Only the individual relic grant uses this rate, even when a normal summon has the same key.
        public int SuitFavoritePercent(int relicId) => _balance.FavoritePercent(relicId, Levels[relicId & 3]);

        public int SummonStatPercent(int relicId, string unitKey = null) => _balance.SummonStatPercent(relicId, unitKey);

        // One specialist replaces one regular soldier. Keep boss waves and the four portrait slots intact.
        public string Layout(int wave)
        {
            if (IsPractice && wave == 1) return _balance.PracticeLayout;
            string layout = _balance.Layouts[wave - 1];
            if (Difficulty < 2 || wave < 4 || wave % 10 == 0) return wave == _bonusEnemyWave ? layout + "k" : layout;
            int type = (wave - 4) % 3;
            int slot = layout.IndexOf("kgm"[type]);
            if (slot >= 0)
            {
                char[] roster = layout.ToCharArray();
                roster[slot] = "abp"[type];
                layout = new string(roster);
            }
            return wave == _bonusEnemyWave ? layout + "k" : layout;
        }

        private void BeginWave()
        {
            _combat = new SiegeRandom(unchecked(_seed ^ (97103 * Wave)));
            _hand = null;
            _raisedRank = false;
            _swappedRelic = -1;
            _specialUsed = SiegePotion.None;
            _specialSlot = _specialTarget = _specialChoice = -1;
            Array.Clear(_cards, 0, _cards.Length);
            _summons.Clear();
            _summonSources.Clear();
            Rank = Clan = -1;
            SummonCards = Array.Empty<string>();
            _discountUsed = false;
            Rerolled = false;
            BoughtRelic = false;
            SaleSlot = -1;
            InterestEarned = 0;
            _kingDefeated = _timeUsed = CrownActive = false;
            EliteStrikeState = 0;
            OpeningMissed = false;
            if (Wave == 1) _offer.AddRange(Opening);
            if (Wave % 5 == 0)
            {
                StockMarket(false);
                StockShopPotions();
                // Separate from the stock, hand and combat streams. Stable until leaving the stall.
                var sale = new SiegeRandom(unchecked(_seed ^ (Wave * 107173 + 947)));
                // Mix neighbouring test seeds before using the generator's first, strongly correlated draw.
                sale.Next();
                sale.Next();
                if (sale.Next() < _balance.SaleChance / 100.0)
                {
                    // Keep the original draw, then let each added item replace it with
                    // probability 1 / (items seen). Every slot ends up equally likely.
                    int original = _offer.Count + 1;
                    SaleSlot = sale.Pick(original);
                    for (int i = original; i < _offer.Count + ShopPotionCount; i++)
                        if (sale.Pick(i + 1) == i) SaleSlot = i;
                }
            }
            if (IsPractice && Adventures && Wave == 5)
            {
                // All nine combinations of starting and reward relics lead to the same lesson.
                _offer.Clear();
                _offer.AddRange(new[] { 32, 34, 37 });
                _shopPotions = new[] { SiegePotion.Heal, SiegePotion.Fire, SiegePotion.Frost };
                SaleSlot = -1;
            }
            Phase = _offer.Count > 0 ? "offer" : "draw";

            _units.RemoveAll(u => !u.Ally || u.Hp <= 0);
            _retained = _units.Count;
            foreach (var unit in _units) unit.Retain();
            _survivorUsed = false;
            var layout = Layout(Wave);
            for (int i = 0; i < layout.Length; i++)
            {
                var key = SiegeBalance.EnemyKey(layout[i]);
                var enemy = Spawn(key);
                enemy.PosX = key == "king" ? 301 : 324 + (i / 3) * 37 + (i % 3 == 1 ? 0 : 7);
                enemy.PosY = key == "king" ? 65 : 24 + 42 * (i % 3);
            }
            AssignVolley();
            if (Adventures) StartEncounterWave();
            Deploy();
        }

        private bool CanAcquire(int id)
        {
            if (Has(id)) return false;
            if (id is >= 40 and <= 47) return !_relics.Any(owned => owned is >= 40 and <= 47);
            if (id is >= 48 and <= 51) return !_relics.Any(owned => owned is >= 48 and <= 51);
            return true;
        }

        private void OfferEliteReward()
        {
            if (IsPractice && Adventures)
            {
                _offer.Clear();
                _offer.AddRange(new[] { 0, 5, 14 });
            }
            else if (!TryDraftRelics(false, false)) throw new InvalidOperationException("Insufficient elite rewards");
            SaleSlot = -1;
            BoughtRelic = false;
            EliteReward = true;
            Phase = "offer";
        }

        private bool TryDraftRelics(bool opening, bool replacing)
        {
            // Draw without replacement. The crown has the same weight as every epic or higher.
            Span<int> weights = stackalloc int[_eligibleRelics.Length];
            Span<int> next = stackalloc int[3];
            int total = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                int id = _eligibleRelics[i];
                bool excluded = !CanAcquire(id) || opening && id == 9 || replacing && _offer.Contains(id);
                weights[i] = excluded ? 0 : !opening && SiegeBalance.RelicGrade(id) >= 3 ? _balance.EliteHighGradeWeight : 1;
                total += weights[i];
            }
            // Keep the original elite stream unchanged. A redraw never advances the market,
            // potion, hand or combat streams, including after restoring an older checkpoint.
            var random = new SiegeRandom(unchecked(_seed ^ (Wave * 34061) ^ (replacing ? 0x4D524C : 0)));
            random.Next();
            random.Next();
            for (int slot = 0; slot < next.Length; slot++)
            {
                if (total <= 0) return false;
                int pick = random.Pick(total);
                for (int i = 0; i < weights.Length; i++)
                {
                    pick -= weights[i];
                    if (pick >= 0) continue;
                    next[slot] = _eligibleRelics[i];
                    total -= weights[i];
                    weights[i] = 0;
                    break;
                }
            }
            _offer.Clear();
            foreach (int id in next) _offer.Add(id);
            return true;
        }

        public int RerollCost => _balance.RerollCost;
        public bool Rerolled { get; private set; }
        public bool CanReroll => IsMarket && !IsPractice && !BoughtRelic && !Rerolled && Mana >= RerollCost;

        public bool TryReroll()
        {
            if (!CanReroll) return false;
            // Commit all three cards together. Discounts belong to slots, not items.
            StockMarket(true);
            Mana -= RerollCost;
            Rerolled = true;
            return true;
        }

        private void StockMarket(bool replacing)
        {
            // Use the original run-wide permutation until every eligible item has been shown.
            int cursor = _nextMarket;
            int count = 0;
            var next = new int[3];
            while (count < next.Length && cursor < _market.Length)
            {
                int id = _market[cursor++];
                if (CanAcquire(id) && (!replacing || !_offer.Contains(id))) next[count++] = id;
            }

            if (count < next.Length)
            {
                // Extra paid draws can exhaust the permutation. Reuse only older stock,
                // with a private stream so potions, discounts, cards and combat are untouched.
                var random = new SiegeRandom(unchecked(_seed ^ (Wave * 83431 + (replacing ? 101 : 0))));
                var recycled = random.Shuffle((int[])_market.Clone());
                foreach (int id in recycled)
                {
                    if (!CanAcquire(id) || _offer.Contains(id) || Array.IndexOf(next, id, 0, count) >= 0) continue;
                    next[count++] = id;
                    if (count == next.Length) break;
                }
            }
            if (count != next.Length) throw new InvalidOperationException("Insufficient merchant stock");
            _nextMarket = cursor;
            _offer.Clear();
            _offer.AddRange(next);
        }

        public bool IsMarket => Phase=="offer" && Wave%5==0 && !EliteReward;
        public bool BoughtRelic { get; private set; }
        public int SaleSlot { get; private set; } = -1;
        public int CurrentPotionPrice => PotionPriceAt(0);

        public int VisitPrice(int basePrice) => !IsMarket || MerchantModifier == 0 ? basePrice :
            Math.Max(1, (int)((long)basePrice * (100 + MerchantModifier) / 100));

        private int PriceForSlot(int index, int price)
        {
            if (!IsMarket) return price;
            price = VisitPrice(price);
            return SaleSlot == index ? Math.Max(1, (int)((long)price * (100 - _balance.SalePercent) / 100)) : price;
        }

        public int RelicPrice(int id)
        {
            int index = _offer.IndexOf(id);
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(id));
            return IsMarket ? PriceForSlot(index, _balance.Prices[id]) : 0;
        }

        // Relic and potion purchases share the same visit but have separate stock.
        public bool BuyRelic(int id)
        {
            if (!IsMarket || BoughtRelic || !_offer.Contains(id) || Has(id)) return false;
            int cost=RelicPrice(id);
            if (Mana<cost) return false;
            Mana-=cost;
            _relics.Add(id);
            BoughtRelic=true;
            return true;
        }

        public void Choose(int relicId)
        {
            if (Phase != "offer" || (IsPractice && IsMarket)) return;
            if (relicId == -1)
            {
                if (Wave == 1 || EliteReward) return;
            }
            else if (IsMarket)
            {
                if (!BuyRelic(relicId)) return;
            }
            else
            {
                if (!_offer.Contains(relicId) || Has(relicId)) return;
                _relics.Add(relicId);
            }
            _offer.Clear();
            SaleSlot = -1;
            BoughtRelic = false;
            Rerolled = false;
            if (EliteReward)
            {
                EliteReward = false;
                NextWave();
                return;
            }
            Phase = "draw";
        }

        public void Reveal(int slot)
        {
            if (Phase != "draw" || HasPendingEvent || AwaitingSummon ||
                slot < -1 || slot >= 5 || (slot >= 0 && _cards[slot] != null)) return;
            // The caller opts into adventures after creating the run, before the first reveal.
            if (_hand == null && IsPractice && Wave == 1)
                _hand = new[] { Adventures ? "9s" : "Ts", "Js", "Qs", "Ks", "As" };
            else if (_hand == null)
            {
                var random = new SiegeRandom(unchecked(_seed + 73313 * (Wave - 1)));
                _hand = SiegeHand.Deal(random, _balance, Wave, _cold, _relics, out _raisedRank, out _swappedRelic, Levels);
            }
            if (slot < 0) _hand.CopyTo(_cards, 0);
            else _cards[slot] = _hand[slot];
            RefreshHandPreview();
            if (Array.IndexOf(_cards, null) < 0 && (!Adventures || SpecialsBlocked || !HasSpecialInBag()))
                CommitSummons();
        }

        private void RefreshHandPreview()
        {
            var visible = _cards.Where(c => c != null).ToArray();
            Rank = SiegeHand.Evaluate(visible);
            SummonCards = SiegeHand.SummonCards(visible, Rank);
            Clan = SiegeHand.Clans.IndexOf(SummonCards[0][1]);
            _summons.Clear();
            _summonSources.Clear();
            SiegeHand.Plan(visible, Rank, SummonCards, _retained, _relics, _balance, _summons,
                visible.Length == 5 ? _summonSources : null);
        }

        public void ConfirmSummon()
        {
            if (!AwaitingSummon || HasPendingEvent) return;
            if (IsPractice && Wave == 1 && _specialUsed != SiegePotion.Stone) return;
            CommitSummons();
        }

        private void CommitSummons()
        {
            var visible = _cards;
            Phase = "prepare";
            ConfirmHandRecord();
            int greed = SynergyCount(7);
            if (greed >= 2)
            {
                InterestEarned = Math.Min(_balance.InterestCap[SiegeHand.SynergyIndex(greed)],
                    Mana * _balance.InterestPercent / 100);
                Mana += InterestEarned;
            }
            _cold = Rank <= 1 ? _cold + 1 : 0;
            // Track pairs of low hands separately from the deal's anti-streak counter.
            if (Has(56))
            {
                _coinHands = Rank <= 2 ? _coinHands + 1 : 0;
                if (_coinHands == 2)
                {
                    _coinHands = 0;
                    GrantMana(56, _balance.ColdStreakMana);
                }
            }
            int firstSpawn = _units.Count;
            for (int i = 0; i < _summons.Count; i++)
                Spawn(_summons[i], _summonSources[i]);
            if (Has(14) && SiegeHand.SuitMet(14, visible)) TeamHeal(_balance.DewHeal, 14);
            if (Has(16))
            {
                int gain = _balance.FaceMana * visible.Count(c => "JQK".Contains(c[0]));
                Mana += gain;
                if (gain > 0) Trigger(16);
            }
            if (Has(48) && visible.Count(c => "89T".Contains(c[0])) >= 2) GrantMana(48, _balance.CharmMana);
            if (Has(49) && visible.Count(c => "JQK".Contains(c[0])) >= 2) TeamHeal(_balance.CharmHeal, 49);
            if (Has(50) && visible.All(c => !"JQK".Contains(c[0]))) GrantMana(50, _balance.CharmMana);
            if (Has(51) && visible.All(c => !"89T".Contains(c[0]))) TeamHeal(_balance.CharmHeal, 51);
            if (Has(52) && visible[0][1] == visible[4][1]) TeamHeal(_balance.CharmHeal * 2, 52);
            if (Has(53) && visible.Any(card => card[0] == _echoFace)) GrantMana(53, _balance.EchoMana);
            _echoFace = visible[0][0];
            if (Has(25) && Rank >= 3)
            {
                Mana += _balance.TripleMana;
                if (_balance.TripleMana > 0) Trigger(25);
            }
            Deploy();

            // Only the completed hand may disclose a deal adjustment or a deployed unit.
            if (_raisedRank) Trigger(18);
            if (_swappedRelic >= 0) Trigger(_swappedRelic);
            for (int i = 0; i < _summonSources.Count; i++)
                if (_summonSources[i] >= 0) Trigger(_summonSources[i], _units[firstSpawn + i]);
        }

        private void GrantMana(int id, int amount)
        {
            Mana += amount;
            Trigger(id);
        }

        private void CheckEmptyBelt()
        {
            if (Has(55) && Array.TrueForAll(_potions, item => item == SiegePotion.None))
                GrantMana(55, _balance.BottleMana);
        }

        private void CheckLastSurvivor()
        {
            if (_survivorUsed || !Has(54)) return;
            SiegeUnit last = null;
            foreach (var unit in _units)
            {
                if (!unit.Ally || unit.Hp <= 0) continue;
                if (last != null) return;
                last = unit;
            }
            if (last == null || !last.Heal(_balance.LastHeal)) return;
            _survivorUsed = true;
            Trigger(54, last);
        }

        public int UpgradeCost(int clan)
        {
            if (clan < 0 || clan >= Levels.Length) throw new ArgumentOutOfRangeException(nameof(clan));
            int baseCost = Has(27) && Levels[clan] < _balance.DiscountUpgradeLevels
                ? _balance.DiscountUpgrade : _balance.UpgradeCost;
            return baseCost + _balance.UpgradeStep * Levels[clan];
        }

        public void Upgrade(int clan)
        {
            if (Phase != "prepare" || clan < 0 || clan >= Levels.Length || Mana < UpgradeCost(clan)) return;
            int cost = UpgradeCost(clan);
            Mana -= cost;
            Levels[clan]++;
            if (cost < _balance.UpgradeCost + _balance.UpgradeStep * (Levels[clan] - 1)) Trigger(27);
            foreach (var unit in _units)
            {
                if (unit.Clan != clan) continue;
                ApplyLevel(unit);
                if (Has(7) && unit.Heal(_balance.UpgradeHeal)) Trigger(7, unit);
            }
        }

        public void Heal()
        {
            if (Phase != "prepare" || HealingLocked || Mana < HealCost) return;
            bool salve = Has(31);
            if (!TeamHeal(salve ? _balance.SalveHeal : _balance.Heal, salve ? 31 : -1)) return;
            int cost = HealCost;
            Mana -= cost;
            _discountUsed = true;
            if (cost < _balance.HealCost) Trigger(26);
        }

        private bool TeamHeal(double ratio, int relic)
        {
            bool healed = false;
            foreach (var unit in _units)
            {
                if (!unit.Ally) continue;
                int before = unit.Hp;
                if (!unit.Heal(ratio)) continue;
                healed = true;
                // A capped heal may gain nothing from the salve.
                if (relic >= 0 && unit.Hp > before &&
                    (relic != 31 || unit.Hp - before > Math.Ceiling(unit.MaxHp * _balance.Heal)))
                    Trigger(relic, unit);
            }
            return healed;
        }

        public void Fight()
        {
            if (Phase != "prepare") return;
            CaptureRetry();
            StartBattle();
            Phase = "battle";
            UseOpeningPotions();
        }

        public void Tick(float seconds)
        {
            if (Phase != "battle" || !(seconds > 0) || float.IsInfinity(seconds)) return;
            AdvanceBattle(seconds);
        }
    }
}
