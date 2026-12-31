using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace PokerDungeon.Domain.Siege
{
    [DataContract]
    public sealed class SiegeStats
    {
        [DataMember] public string Key { get; private set; }
        [DataMember] public int Hp { get; private set; }
        [DataMember] public int Attack { get; private set; }
        [DataMember] public double Interval { get; private set; }
        [DataMember] public int Speed { get; private set; }
        [DataMember] public int Range { get; private set; }
        [DataMember] public int Height { get; private set; }
        [DataMember] public int Breach { get; private set; }
        [DataMember] public int Count { get; private set; }
        [DataMember] public bool Back { get; private set; }
        [DataMember] public bool Area { get; private set; }
        [DataMember] public bool Dragon { get; private set; }
    }

    [DataContract]
    public sealed class SiegeBalance
    {
        [DataMember(IsRequired = true)] public int StartMana { get; private set; }
        [DataMember(IsRequired = true)] public int CastleHp { get; private set; }
        [DataMember(IsRequired = true)] public int UpgradeCost { get; private set; }
        [DataMember(IsRequired = true)] public int UpgradeStep { get; private set; }
        [DataMember(IsRequired = true)] public int DiscountUpgrade { get; private set; }
        [DataMember(IsRequired = true)] public int DiscountUpgradeLevels { get; private set; }
        [DataMember(IsRequired = true)] public int HealCost { get; private set; }
        [DataMember(IsRequired = true)] public int DiscountHeal { get; private set; }
        [DataMember(IsRequired = true)] public double Heal { get; private set; }
        [DataMember(IsRequired = true)] public double SalveHeal { get; private set; }
        [DataMember(IsRequired = true)] public double UpgradeHeal { get; private set; }
        [DataMember(IsRequired = true)] public double DewHeal { get; private set; }
        [DataMember(IsRequired = true)] public int FaceMana { get; private set; }
        [DataMember(IsRequired = true)] public int TripleMana { get; private set; }
        [DataMember(IsRequired = true)] public int KillMana { get; private set; }
        [DataMember(IsRequired = true)] public int KingMana { get; private set; }
        [DataMember(IsRequired = true)] public int[] Prices { get; private set; }
        [DataMember(IsRequired = true)] public int BellSummonPercent { get; private set; }
        [DataMember(IsRequired = true)] public int MirrorSummonPercent { get; private set; }
        [DataMember(IsRequired = true)] public int[] SuitFavoritePercent { get; private set; }
        [DataMember(IsRequired = true)] public int[] SuitSummonPercent { get; private set; }
        [DataMember(IsRequired = true)] public int SwordSummonPercent { get; private set; }
        [DataMember(IsRequired = true)] public double RewindHeal { get; private set; }
        [DataMember(IsRequired = true)] public int BoneSummonPercent { get; private set; }
        [DataMember(IsRequired = true)] public int WingSummonPercent { get; private set; }
        [DataMember(IsRequired = true)] public int HornSummonPercent { get; private set; }
        [DataMember(IsRequired = true)] public int LensSummonPercent { get; private set; }
        [DataMember(IsRequired = true)] public int LensLegendPercent { get; private set; }
        [DataMember(IsRequired = true)] public int DiceInterval { get; private set; }
        [DataMember(IsRequired = true)] public int[][] RelicSynergies { get; private set; }
        [DataMember(IsRequired = true)] public double[] ClanWeight { get; private set; }
        [DataMember(IsRequired = true)] public double[] ColorWeight { get; private set; }
        [DataMember(IsRequired = true)] public int[] RedMoonAttackPercent { get; private set; }
        [DataMember(IsRequired = true)] public double[] TimeHeal { get; private set; }
        [DataMember(IsRequired = true)] public int[] InterestCap { get; private set; }
        [DataMember(IsRequired = true)] public int InterestPercent { get; private set; }
        [DataMember(IsRequired = true)] public double[] RankThresholds { get; private set; }
        [DataMember(IsRequired = true)] public string[] Layouts { get; private set; }
        [DataMember(IsRequired = true)] public double[] LifeScale { get; private set; }
        [DataMember(IsRequired = true)] public double[] PowerScale { get; private set; }
        [DataMember(IsRequired = true)] public int[] HpGrowth { get; private set; }
        [DataMember(IsRequired = true)] public int[] AttackGrowth { get; private set; }
        [DataMember(IsRequired = true)] public int[] SpeedGrowth { get; private set; }
        [DataMember(IsRequired = true)] public double StreakWindow { get; private set; }
        [DataMember(IsRequired = true)] public int StreakLimit { get; private set; }
        [DataMember(IsRequired = true)] public double StreakSpeed { get; private set; }
        [DataMember(IsRequired = true)] public double ClawSpeed { get; private set; }
        [DataMember(IsRequired = true)] public double ReviveChance { get; private set; }
        [DataMember(IsRequired = true)] public double NeedleChance { get; private set; }
        [DataMember(IsRequired = true)] public double ReviveHp { get; private set; }
        [DataMember(IsRequired = true)] public double GolemDamage { get; private set; }
        [DataMember(IsRequired = true)] public double ArmorDamage { get; private set; }
        [DataMember(IsRequired = true)] public double CritChance { get; private set; }
        [DataMember(IsRequired = true)] public double CritDamage { get; private set; }
        [DataMember(IsRequired = true)] public double EyeDamage { get; private set; }
        [DataMember(IsRequired = true)] public double FrontDamage { get; private set; }
        [DataMember(IsRequired = true)] public double BackAttack { get; private set; }
        [DataMember(IsRequired = true)] public double MeleeWaitSeconds { get; private set; }
        [DataMember(IsRequired = true)] public double BlockedReach { get; private set; }
        [DataMember(IsRequired = true)] public double GuardTime { get; private set; }
        [DataMember(IsRequired = true)] public double LanceWindup { get; private set; }
        [DataMember(IsRequired = true)] public double LanceHalfWidth { get; private set; }
        [DataMember(IsRequired = true)] public double LanceDamage { get; private set; }
        [DataMember(IsRequired = true)] public double LanceRecovery { get; private set; }
        [DataMember(IsRequired = true)] public double ThrustDamage { get; private set; }
        [DataMember(IsRequired = true)] public double SunWindup { get; private set; }
        [DataMember(IsRequired = true)] public double SunGap { get; private set; }
        [DataMember(IsRequired = true)] public double SunRadius { get; private set; }
        [DataMember(IsRequired = true)] public double SunFinishRadius { get; private set; }
        [DataMember(IsRequired = true)] public double SunRecovery { get; private set; }
        [DataMember(IsRequired = true)] public double[] SunDamage { get; private set; }
        [DataMember(IsRequired = true)] public double StrongSplash { get; private set; }
        [DataMember(IsRequired = true)] public double Splash { get; private set; }
        [DataMember(IsRequired = true)] public double RewindInterval { get; private set; }
        [DataMember(IsRequired = true)] public int RewindCount { get; private set; }
        [DataMember(IsRequired = true)] public int RewindTargets { get; private set; }
        [DataMember(IsRequired = true)] public int LossMana { get; private set; }
        [DataMember(IsRequired = true)] public int LossManaLimit { get; private set; }
        [DataMember(IsRequired = true)] public double ShieldSeconds { get; private set; }
        [DataMember(IsRequired = true)] public double ExecuteHp { get; private set; }
        [DataMember(IsRequired = true)] public double BannerSpeed { get; private set; }
        [DataMember(IsRequired = true)] public int BoneLimit { get; private set; }
        [DataMember(IsRequired = true)] public double CrownAttack { get; private set; }
        [DataMember(IsRequired = true)] public double MaskAttack { get; private set; }
        [DataMember(IsRequired = true)] public double RingHeal { get; private set; }
        [DataMember(IsRequired = true)] public double VeteranAttack { get; private set; }
        [DataMember(IsRequired = true)] public double DrumSpeed { get; private set; }
        [DataMember(IsRequired = true)] public double DrumSeconds { get; private set; }
        [DataMember(IsRequired = true)] public int CandleLosses { get; private set; }
        [DataMember(IsRequired = true)] public double CandleHeal { get; private set; }
        [DataMember(IsRequired = true)] public double FrenzyAttack { get; private set; }
        [DataMember(IsRequired = true)] public int GreedMana { get; private set; }
        [DataMember(IsRequired = true)] public double GreedAttack { get; private set; }
        [DataMember(IsRequired = true)] public int HornThreshold { get; private set; }
        [DataMember(IsRequired = true)] public double AxeAttack { get; private set; }
        [DataMember(IsRequired = true)] public double SpearAttack { get; private set; }
        [DataMember(IsRequired = true)] public int PhoenixHp { get; private set; }
        [DataMember(IsRequired = true)] private SiegeStats[] Units { get; set; }

        [DataMember(IsRequired = true)] public double FirstApproachSeconds { get; private set; }
        [DataMember(IsRequired = true)] public int PotionPrice { get; private set; }
        [DataMember(IsRequired = true)] public int PotionCapacity { get; private set; }
        [DataMember(IsRequired = true)] public int SaleChance { get; private set; }
        [DataMember(IsRequired = true)] public int SalePercent { get; private set; }
        [DataMember(IsRequired = true)] public double PotionHeal { get; private set; }
        [DataMember(IsRequired = true)] public double PotionFire { get; private set; }
        [DataMember(IsRequired = true)] public double PotionLightning { get; private set; }
        [DataMember(IsRequired = true)] public int LightningTargets { get; private set; }
        [DataMember(IsRequired = true)] public double PotionAcid { get; private set; }
        [DataMember(IsRequired = true)] public double PotionBossScale { get; private set; }
        [DataMember(IsRequired = true)] public double FrostSeconds { get; private set; }
        [DataMember(IsRequired = true)] public double PotionSeconds { get; private set; }
        [DataMember(IsRequired = true)] public double PotionReduction { get; private set; }
        [DataMember(IsRequired = true)] public int[] TraitGoals { get; private set; }
        [DataMember(IsRequired = true)] public int GrowthFavoriteBase { get; private set; }
        [DataMember(IsRequired = true)] public int GrowthFavoriteStep { get; private set; }
        [DataMember(IsRequired = true)] public int GrowthFavoriteLimit { get; private set; }

        public int FavoritePercent(int id, int level) => id switch
        {
            >= 40 and <= 43 => SuitFavoritePercent[id - 40],
            >= 44 and <= 47 => (int)Math.Min(GrowthFavoriteLimit, GrowthFavoriteBase + (long)GrowthFavoriteStep * Math.Max(0, level)),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };

        public int SummonStatPercent(int relicId, string unitKey = null) => relicId switch
        {
            0 => BellSummonPercent,
            1 => MirrorSummonPercent,
            8 => BoneSummonPercent,
            >= 10 and <= 13 => SuitSummonPercent[relicId - 10],
            15 => WingSummonPercent,
            17 => SwordSummonPercent,
            29 => HornSummonPercent,
            // A promoted four of a kind keeps this scale even when upgraded in a later wave.
            30 when unitKey?.Length == 2 && unitKey[1] == '8' => LensLegendPercent,
            30 => LensSummonPercent,
            _ => 100
        };

        private Dictionary<string, SiegeStats> _byKey;
        public SiegeStats this[string key] => _byKey[key];

        public static SiegeBalance Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("Missing SiegeBalance.json", nameof(json));
            var reader = new DataContractJsonSerializer(typeof(SiegeBalance));
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                var balance = (SiegeBalance)reader.ReadObject(stream);
                if (balance == null) throw new InvalidDataException("Empty SiegeBalance");
                balance.Validate();
                return balance;
            }
        }

        public static string EnemyKey(char symbol)
        {
            switch (symbol)
            {
                case 'k': return "knight";
                case 'g': return "guard";
                case 'm': return "mage";
                case 'r': return "king";
                default: throw new InvalidDataException("Unknown enemy " + symbol);
            }
        }

        private static bool ValidPercent(int value) => value > 0 && value <= 100;

        private void Validate()
        {
            if (!(LanceWindup > 0 && LanceWindup <= 10 && LanceRecovery > 0 && LanceRecovery <= 10 &&
                LanceHalfWidth > 0 && LanceHalfWidth <= 116 && LanceDamage > 0 && LanceDamage <= 5 &&
                ThrustDamage > 0 && ThrustDamage < LanceDamage))
                throw new InvalidDataException("Invalid lance timing, width or damage");
            if (!(SunWindup > 0 && SunWindup <= 10 && SunGap > 0 && SunGap <= 5 &&
                SunRadius > 0 && SunFinishRadius > SunRadius && SunFinishRadius <= 418 &&
                SunRecovery > 0 && SunRecovery <= 10) || SunDamage?.Length != 3 ||
                SunDamage.Any(damage => !(damage > 0 && damage <= 5)))
                throw new InvalidDataException("Invalid solar combo timing, radius or damage");
            if (!(FirstApproachSeconds > 0 && FirstApproachSeconds < double.PositiveInfinity))
                throw new InvalidDataException("Invalid FirstApproachSeconds");
            if (PotionPrice <= 0 || PotionCapacity < 1 || SaleChance < 0 || SaleChance > 100 ||
                SalePercent <= 0 || SalePercent >= 100)
                throw new InvalidDataException("Invalid merchant stock or discount");
            if (PotionCapacity != 3 || LightningTargets < 1 || LightningTargets > 3)
                throw new InvalidDataException("Expected three potion slots and one to three lightning targets");
            if (!(PotionHeal > 0 && PotionHeal <= 1 && PotionFire > 0 && PotionFire <= 1 &&
                PotionLightning > 0 && PotionLightning <= 1 && PotionAcid > 0 && PotionAcid <= 1 &&
                PotionBossScale > 0 && PotionBossScale <= 1 && FrostSeconds > 0 && FrostSeconds <= 60))
                throw new InvalidDataException("Invalid potion healing, damage, boss multiplier or frost duration");
            if (!(PotionSeconds > 0 && PotionSeconds <= 60 && PotionReduction > 0 && PotionReduction < 1))
                throw new InvalidDataException("Invalid guard potion duration or damage reduction");
            if (TraitGoals?.Length != 4 || TraitGoals.Any(goal => goal <= 0) || GrowthFavoriteBase < 25 ||
                GrowthFavoriteStep <= 0 || GrowthFavoriteLimit > 100 || GrowthFavoriteBase >= GrowthFavoriteLimit)
                throw new InvalidDataException("Invalid trait milestones or growth relic probabilities");
            if (Prices?.Length != 48 || Prices.Any(p => p < 0) || Prices.Count(p => p > 0) < 6 ||
                Prices.Skip(40).Any(p => p != 0) || Prices.Count(p => p == 0) < 8)
                throw new InvalidDataException("Invalid relic Prices or offer pools");
            if (RelicSynergies?.Length != Prices.Length || RelicSynergies.Any(pair =>
                    pair?.Length != 2 || pair[0] == pair[1] || pair.Any(tag => tag < 0 || tag >= 8)) ||
                Enumerable.Range(0, 8).Any(tag => RelicSynergies.Count(p => p.Contains(tag)) < 4))
                throw new InvalidDataException("Expected two distinct tags per relic and four sources per synergy");
            if (RedMoonAttackPercent?.Length != 2 || !RedMoonAttackPercent.All(ValidPercent) ||
                RedMoonAttackPercent[1] < RedMoonAttackPercent[0])
                throw new InvalidDataException("Invalid RedMoonAttackPercent for two or four relics");
            if (ClanWeight?.Length != 2 || ColorWeight?.Length != 2 ||
                ClanWeight.Concat(ColorWeight).Any(v => !(v >= 1 && v <= 5)) ||
                TimeHeal?.Length != 2 || TimeHeal.Any(v => !(v > 0 && v <= 1)) ||
                InterestCap?.Length != 2 || InterestCap.Any(v => v <= 0) || !ValidPercent(InterestPercent))
                throw new InvalidDataException("Invalid two- or four-relic synergy values");
            if (SuitFavoritePercent?.Length != 4 || SuitFavoritePercent.Any(p => p < 25 || p > 100))
                throw new InvalidDataException("Expected four SuitFavoritePercent values in 25..100 for hcds");
            if (!ValidPercent(BellSummonPercent) || !ValidPercent(MirrorSummonPercent) ||
                !ValidPercent(SwordSummonPercent) || !ValidPercent(BoneSummonPercent) ||
                !ValidPercent(WingSummonPercent) || !ValidPercent(HornSummonPercent) ||
                !ValidPercent(LensSummonPercent) || !ValidPercent(LensLegendPercent) ||
                SuitSummonPercent?.Length != 4 ||
                SuitSummonPercent.Any(p => !ValidPercent(p)))
                throw new InvalidDataException("Expected relic summon percentages in 1..100");
            if (!(RewindHeal > 0 && RewindHeal <= 1) || !(RewindInterval > 0) ||
                double.IsInfinity(RewindInterval) || RewindCount <= 0 || RewindTargets <= 0)
                throw new InvalidDataException("Invalid RewindHeal, RewindInterval, RewindCount or RewindTargets");
            if (DiceInterval < 2 || DiceInterval > 10 || BoneLimit < 1)
                throw new InvalidDataException("Invalid DiceInterval or BoneLimit");
            if (!(MeleeWaitSeconds > 0) || double.IsInfinity(MeleeWaitSeconds) ||
                !(BlockedReach >= 0) || double.IsInfinity(BlockedReach))
                throw new InvalidDataException("Invalid MeleeWaitSeconds or BlockedReach");
            if (Layouts?.Length != 50 || LifeScale?.Length != 50 || PowerScale?.Length != 50 ||
                Layouts.Where((s,i) => string.IsNullOrEmpty(s) || s.Count(c => c == 'r') != ((i+1)%10 == 0 ? 1 : 0)).Any() ||
                LifeScale.Any(v => !(v > 0)) || PowerScale.Any(v => !(v > 0)))
                throw new InvalidDataException("Expected 50 siege waves, one king every tenth wave and positive stat scales");
            if (HpGrowth?.Length != 4 || AttackGrowth?.Length != 4 || SpeedGrowth?.Length != 4)
                throw new InvalidDataException("Expected hp, attack and speed growth for hcds");
            if (RankThresholds?.Length != 10 || RankThresholds[9] != 1 ||
                RankThresholds.Where((v, i) => !(v >= (i == 0 ? 0 : RankThresholds[i - 1]))).Any())
                throw new InvalidDataException("Invalid cumulative RankThresholds");
            if (CastleHp <= 0 || StartMana < 0 || HealCost <= 0 || DiscountHeal <= 0 ||
                UpgradeCost <= 0 || DiscountUpgrade <= 0 || DiscountUpgrade >= UpgradeCost ||
                DiscountUpgradeLevels <= 0 || UpgradeStep < 0 || CandleLosses <= 0)
                throw new InvalidDataException("Invalid siege economy or castle configuration");
            if (Units?.Length != 44) throw new InvalidDataException("Expected 44 unit types");
            _byKey = new Dictionary<string, SiegeStats>();
            foreach (var unit in Units)
            {
                if (unit == null || string.IsNullOrEmpty(unit.Key) || _byKey.ContainsKey(unit.Key) ||
                    unit.Hp <= 0 || unit.Attack <= 0 || !(unit.Interval > 0) || unit.Speed <= 0 ||
                    unit.Range <= 0 || unit.Height <= 0 || (unit.Key.Length == 2 ? unit.Count : unit.Breach) <= 0)
                    throw new InvalidDataException("Invalid or duplicate siege unit " + unit?.Key);
                _byKey.Add(unit.Key, unit);
            }
            foreach (var clan in SiegeHand.Clans)
                for (int rank = 0; rank < 10; rank++)
                {
                    string key = clan.ToString() + rank;
                    RequireUnit(key);
                    if (this[key].Count != SiegeHand.SummonCount(rank))
                        throw new InvalidDataException("Hand count does not match summoning cards for " + key);
                }
            foreach (var layout in Layouts)
            {
                if (string.IsNullOrEmpty(layout)) throw new InvalidDataException("Empty wave layout");
                foreach (char symbol in layout) RequireUnit(EnemyKey(symbol));
            }
        }

        private void RequireUnit(string key)
        {
            if (!_byKey.ContainsKey(key)) throw new InvalidDataException("Missing siege unit " + key);
        }
    }
}
