using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public readonly struct SiegeRelicCue
    {
        public int RelicId { get; }
        public int UnitId { get; } // Zero for effects on the hand, army, mana or castle.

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
        private readonly int[] _eligibleRelics;
        private readonly List<int> _offer = new List<int>();
        private readonly List<int> _relics = new List<int>();
        private readonly List<SiegeUnit> _units = new List<SiegeUnit>();
        private readonly string[] _cards = new string[5];
        private readonly List<string> _summons = new List<string>();
        private SiegeRandom _combat;
        private string[] _hand;
        private bool _raisedRank;
        private int _swappedRelic;
        private readonly List<int> _summonSources = new List<int>();
        private int _nextId;
        private int _cold;
        private int _retained;
        private bool _discountUsed;

        public int Wave { get; private set; } = 1;
        public bool EliteReward { get; private set; }
        public bool CrownActive { get; private set; }
        public int InterestEarned { get; private set; }
        private bool _kingDefeated, _timeUsed;
        public int SynergyCount(int tag) => SiegeHand.SynergyCount(_balance, _relics, tag);
        public int Mana { get; private set; }
        public int CastleHp { get; private set; }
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
        public IReadOnlyList<int> Opening { get; }
        public int HealCost => Has(26) && !_discountUsed ? _balance.DiscountHeal : _balance.HealCost;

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
            SiegeCodex profile, int? openingSeed = null) =>
            new SiegeRun(seed, SiegeBalance.Parse(json), previousOpening, openingSeed, profile);

        private SiegeRun(int seed, SiegeBalance balance, IReadOnlyList<int> previousOpening, int? openingSeed,
            SiegeCodex profile = null)
        {
            _seed = seed;
            SummonSources = _summonSources.AsReadOnly();
            _balance = balance;
            _potions = new SiegePotion[balance.PotionCapacity];
            _potions[0] = SiegePotion.Guard;
            _potionStock = PotionStock(seed);
            _lightningTargets = new SiegeUnit[balance.LightningTargets];
            Mana = balance.StartMana;
            CastleHp = balance.CastleHp;
            var random = new SiegeRandom(seed ^ 91221);
            // Freeze unlocks at the start of a run. Discoveries this run cannot change its reward stream.
            _eligibleRelics = Enumerable.Range(0, balance.Prices.Length).Where(i => i != 9 &&
                (i < 44 || profile != null && profile.TraitTotal(i - 44) >= balance.TraitGoals[i - 44])).ToArray();
            var pool = _eligibleRelics;
            var eligible = pool.Where(i => balance.Prices[i] == 0 &&
                (previousOpening == null || !previousOpening.Contains(i)));

            // Keep the seeded market stream at its original position even with an independent opening.
            var free = random.Shuffle(eligible.ToArray());
            if (openingSeed.HasValue) free = new SiegeRandom(openingSeed.Value).Shuffle(eligible.ToArray());
            Opening = free.Take(3).ToArray();

            // The former all-suit replay shuffled three extra entries before drawing the market.
            if (previousOpening != null && previousOpening.Count > 0 &&
                previousOpening.All(i => i >= 40) && free.Any(i => i >= 40))
            {
                random.Next();
                random.Next();
            }
            _market = random.Shuffle(pool.Where(i => balance.Prices[i] > 0).ToArray());
            BeginWave();
        }

        private bool Has(int id) => _relics.Contains(id);

        // Only the individual relic grant uses this rate, even when a normal summon has the same key.
        public int SuitFavoritePercent(int relicId) => _balance.FavoritePercent(relicId, Levels[relicId & 3]);

        public int SummonStatPercent(int relicId, string unitKey = null) => _balance.SummonStatPercent(relicId, unitKey);

        private void BeginWave()
        {
            _combat = new SiegeRandom(unchecked(_seed ^ (97103 * Wave)));
            _hand = null;
            Array.Clear(_cards, 0, _cards.Length);
            _summons.Clear();
            _summonSources.Clear();
            Rank = Clan = -1;
            SummonCards = Array.Empty<string>();
            _discountUsed = false;
            BoughtRelic = false;
            SaleSlot = -1;
            InterestEarned = 0;
            _kingDefeated = _timeUsed = CrownActive = false;
            if (Wave == 1) _offer.AddRange(Opening);
            if (Wave % 5 == 0)
            {
                // Show all 15 wares once. Refill later shops from unpurchased wares only.
                int start = (Wave / 5 - 1) * 3;
                var stock = start < _market.Length ? _market.Skip(start).Concat(_market.Take(start)) :
                    new SiegeRandom(unchecked(_seed ^ Wave * 45361)).Shuffle(_market.ToArray());
                _offer.AddRange(stock.Where(id => !Has(id)).Take(3));
                // Separate from the stock, hand and combat streams. Stable until leaving the stall.
                var sale = new SiegeRandom(unchecked(_seed ^ (Wave * 107173 + 947)));
                // Mix neighbouring test seeds before using the generator's first, strongly correlated draw.
                sale.Next();
                sale.Next();
                if (sale.Next() < _balance.SaleChance / 100.0)
                    SaleSlot = (int)(sale.Next() * (_offer.Count + 1));
            }
            Phase = _offer.Count > 0 ? "offer" : "draw";

            _units.RemoveAll(u => !u.Ally || u.Hp <= 0);
            _retained = _units.Count;
            foreach (var unit in _units) unit.Retain();
            var layout = _balance.Layouts[Wave - 1];
            for (int i = 0; i < layout.Length; i++)
            {
                var key = SiegeBalance.EnemyKey(layout[i]);
                var enemy = Spawn(key);
                enemy.PosX = key == "king" ? 301 : 324 + (i / 3) * 37 + (i % 3 == 1 ? 0 : 7);
                enemy.PosY = key == "king" ? 65 : 24 + 42 * (i % 3);
            }
            Deploy();
        }

        private void OfferEliteReward()
        {
            // The crown is a choice, never an extra automatic reward. Other slots use free relics.
            var pool = _eligibleRelics.Where(id => !Has(id) && _balance.Prices[id] == 0).ToArray();
            var random = new SiegeRandom(unchecked(_seed ^ (Wave * 34061)));
            _offer.Clear();
            if (!Has(9)) _offer.Add(9);
            // A favorite reserves the first hand summon. A second one could never take effect.
            bool hasFavorite = _relics.Any(id => id >= 40);
            _offer.AddRange(random.Shuffle(pool).Where(id => id < 40 || !hasFavorite)
                .Take(3 - _offer.Count));
            SaleSlot = -1;
            BoughtRelic = false;
            EliteReward = true;
            Phase = "offer";
        }

        public bool IsMarket => Phase=="offer" && Wave%5==0 && !EliteReward;
        public bool BoughtRelic { get; private set; }
        public int SaleSlot { get; private set; } = -1;
        public int CurrentPotionPrice => PriceForSlot(_offer.Count, _balance.PotionPrice);

        private int PriceForSlot(int index, int price) => IsMarket && SaleSlot==index
            ? Math.Max(1, (int)((long)price * (100 - _balance.SalePercent) / 100)) : price;

        public int RelicPrice(int id)
        {
            int index = _offer.IndexOf(id);
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(id));
            return IsMarket ? PriceForSlot(index, _balance.Prices[id]) : 0;
        }

        // The stall stays open for its independent potion purchase.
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
            if (Phase != "offer") return;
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
            if (Phase != "draw" || slot < -1 || slot >= 5 || (slot >= 0 && _cards[slot] != null)) return;
            if (_hand == null)
            {
                var random = new SiegeRandom(unchecked(_seed + 73313 * (Wave - 1)));
                _hand = SiegeHand.Deal(random, _balance, Wave, _cold, _relics, out _raisedRank, out _swappedRelic, Levels);
            }
            if (slot < 0) _hand.CopyTo(_cards, 0);
            else _cards[slot] = _hand[slot];

            var visible = _cards.Where(c => c != null).ToArray();
            Rank = SiegeHand.Evaluate(visible);
            SummonCards = SiegeHand.SummonCards(visible, Rank);
            Clan = SiegeHand.Clans.IndexOf(SummonCards[0][1]);
            _summons.Clear();
            _summonSources.Clear();
            SiegeHand.Plan(visible, Rank, SummonCards, _retained, _relics, _balance, _summons,
                visible.Length == 5 ? _summonSources : null);
            if (visible.Length < 5) return;

            Phase = "prepare";
            int greed = SynergyCount(7);
            if (greed >= 2)
            {
                InterestEarned = Math.Min(_balance.InterestCap[greed >= 4 ? 1 : 0],
                    Mana * _balance.InterestPercent / 100);
                Mana += InterestEarned;
            }
            _cold = Rank <= 1 ? _cold + 1 : 0;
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
            if (Phase != "prepare" || Mana < HealCost) return;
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
            StartBattle();
            Phase = "battle";
        }

        public void Tick(float seconds)
        {
            if (Phase != "battle" || !(seconds > 0) || float.IsInfinity(seconds)) return;
            AdvanceBattle(seconds);
        }
    }
}
