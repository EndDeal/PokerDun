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
        [DataMember] public int Count { get; private set; }
        [DataMember] public bool Back { get; private set; }
        [DataMember] public bool Area { get; private set; }
        [DataMember] public int FirstHitPercent { get; private set; }
        [DataMember] public int FirstHealPercent { get; private set; }
        [DataMember] public int FirstDelayMs { get; private set; }
        public bool HasSignature => FirstHitPercent>0 || FirstHealPercent>0 || FirstDelayMs>0;

        internal void ValidateSignature()
        {
            bool hits = Key is "h7" or "h8" or "h9" or "d8" or "s7" or "s8" or "s9";
            bool heals = Key is "c8" or "c9" or "d9";
            bool slows = Key is "d7" or "c7" or "h9";
            if ((hits ? FirstHitPercent is < 10 or > 30 : FirstHitPercent != 0) ||
                (heals ? FirstHealPercent is < 3 or > 6 : FirstHealPercent != 0) ||
                (slows ? FirstDelayMs is < 1 or > 300 : FirstDelayMs != 0))
                throw new InvalidDataException("Invalid first attack skill for " + Key);
        }
        [DataMember] public bool Dragon { get; private set; }
    }

    [DataContract]
    public sealed class SiegeBalance
    {
        // IDs index the resource names, persisted discoveries and the 64-bit history mask.
        public const int RelicCount = 60;
        [DataMember(IsRequired = true)] public int ColdStreakMana { get; private set; }
        [DataMember(IsRequired = true)] public double DuelBonus { get; private set; }
        [DataMember(IsRequired = true)] public double FirstPotionHeal { get; private set; }
        [DataMember(IsRequired = true)] public double EliteStrikeReduction { get; private set; }
        [DataMember(IsRequired = true)] public int RageSeconds { get; private set; }
        [DataMember(IsRequired = true)] public double RageBonus { get; private set; }
        [DataMember(IsRequired = true)] public int RegenSeconds { get; private set; }
        [DataMember(IsRequired = true)] public double RegenHeal { get; private set; }
        [DataMember(IsRequired = true)] public int[] DiscoveryRelics { get; private set; }
        [DataMember(IsRequired = true)] public int[] UnlockGoals { get; private set; }
        [DataMember(IsRequired = true)] public int[] DifficultyLife { get; private set; }
        [DataMember(IsRequired = true)] public int[] DifficultyPower { get; private set; }
        [DataMember(IsRequired = true)] public int CharmMana { get; private set; }
        [DataMember(IsRequired = true)] public double CharmHeal { get; private set; }
        [DataMember(IsRequired = true)] public int EchoMana { get; private set; }
        [DataMember(IsRequired = true)] public double LastHeal { get; private set; }
        [DataMember(IsRequired = true)] public int BottleMana { get; private set; }
        [DataMember(IsRequired = true)] public int StartMana { get; private set; }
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
        [DataMember(IsRequired = true)] public int[] GradePrices { get; private set; }
        [DataMember(IsRequired = true)] public int[] MarketOnlyRelics { get; private set; }
        [DataMember(IsRequired = true)] public int EliteHighGradeWeight { get; private set; }
        public int[] Prices { get; private set; }

        // Discovery gates move independently of the permanent IDs in saved runs.
        public int DiscoveryGoal(int id)
        {
            if ((uint)id >= RelicCount) throw new ArgumentOutOfRangeException(nameof(id));
            int index = Array.IndexOf(DiscoveryRelics, id);
            return index < 0 ? 0 : UnlockGoals[index];
        }

        public static int RelicGrade(int id) => id switch
        {
            3 or 16 or 25 or 26 or 27 or 31 => 0,
            14 or 22 or 23 or 28 or 32 or 38 => 1,
            5 or 7 or 10 or 11 or 12 or 13 or 15 or 19 or 20 or 24 or 37 => 2,
            0 or 6 or 8 or 17 or 21 or 29 or 33 or 35 or 36 => 3,
            4 or 30 or 40 or 41 or 42 or 43 or 44 or 45 or 46 or 47 => 4,
            1 or 2 or 18 or 34 or 39 => 5,
            >= 48 and <= 51 => 4,
            52 or 53 or 55 or 56 or 59 => 3,
            57 or 58 => 4,
            54 => 5,
            9 => 6,
            _ => throw new System.ArgumentOutOfRangeException(nameof(id))
        };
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
        [DataMember(IsRequired = true)] public string PracticeLayout { get; private set; }
        [DataMember(IsRequired = true)] public int PracticeKingHp { get; private set; }
        [DataMember(IsRequired = true)] public int PracticeKingAttack { get; private set; }
        [DataMember(IsRequired = true)] public int PracticeEnemyPercent { get; private set; }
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
        [DataMember(IsRequired = true)] public int[] BossOpeningHpPercent { get; private set; }
        [DataMember(IsRequired = true)] public double EliteStrikeDamage { get; private set; }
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
        [DataMember(IsRequired = true)] public int GuardSharePercent { get; private set; }
        [DataMember(IsRequired = true)] public int GuardRadius { get; private set; }
        [DataMember(IsRequired = true)] public int ChainRadius { get; private set; }
        [DataMember(IsRequired = true)] public int EruptionRadius { get; private set; }
        [DataMember(IsRequired = true)] public int FrostHalfWidth { get; private set; }
        [DataMember(IsRequired = true)] public int RoarReach { get; private set; }
        [DataMember(IsRequired = true)] public int RoarSpread { get; private set; }
        [DataMember(IsRequired = true)] public int FlameReach { get; private set; }
        [DataMember(IsRequired = true)] public int FlameSpread { get; private set; }
        [DataMember(IsRequired = true)] public int PounceGap { get; private set; }
        [DataMember(IsRequired = true)] public int ChargeGap { get; private set; }
        [DataMember(IsRequired = true)] public int AllySplashRadius { get; private set; }
        [DataMember(IsRequired = true)] public double AllySplash { get; private set; }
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
        [DataMember(IsRequired = true)] private SiegeStats[] Units { get; set; }

        [DataMember(IsRequired = true)] public double FirstApproachSeconds { get; private set; }
        [DataMember(IsRequired = true)] public int[] SpecialPrices { get; private set; }
        [DataMember(IsRequired = true)] public int SpecialWeight { get; private set; }
        [DataMember(IsRequired = true)] public int JokerWeight { get; private set; }
        [DataMember(IsRequired = true)] public int FeastMana { get; private set; }
        [DataMember(IsRequired = true)] public int FeastHealPercent { get; private set; }
        [DataMember(IsRequired = true)] public int EventToll { get; private set; }
        [DataMember(IsRequired = true)] public int PlagueToll { get; private set; }
        [DataMember(IsRequired = true)] public int PlaguePercent { get; private set; }
        [DataMember(IsRequired = true)] public int EventShopPercent { get; private set; }
        [DataMember(IsRequired = true)] public int EventCursePercent { get; private set; }
        [DataMember(IsRequired = true)] public int EventDuration { get; private set; }
        [DataMember(IsRequired = true)] public int HatchDelay { get; private set; }
        [DataMember(IsRequired = true)] public int GambleCost { get; private set; }
        [DataMember(IsRequired = true)] public int GambleWin { get; private set; }
        [DataMember(IsRequired = true)] public int EventHealTax { get; private set; }
        [DataMember(IsRequired = true)] public int CoinBoost { get; private set; }
        [DataMember(IsRequired = true)] public int CoinPenalty { get; private set; }
        [DataMember(IsRequired = true)] public int PotionPrice { get; private set; }
        [DataMember(IsRequired = true)] public int PotionSellPrice { get; private set; }
        [DataMember(IsRequired = true)] public int PotionCapacity { get; private set; }
        [DataMember(IsRequired = true)] public int RerollCost { get; private set; }
        [DataMember(IsRequired = true)] public int FreeOpeningLimit { get; private set; }
        [DataMember(IsRequired = true)] public int FreeMarketLimit { get; private set; }
        [DataMember(IsRequired = true)] public int FreeEliteLimit { get; private set; }
        [DataMember(IsRequired = true)] public int FreePotionLimit { get; private set; }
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
                case 'a': return "raider";
                case 'b': return "bastion";
                case 'p': return "bomber";
                case 'r': return "king";
                default: throw new InvalidDataException("Unknown enemy " + symbol);
            }
        }

        private static bool ValidPercent(int value) => value > 0 && value <= 100;

        private static bool Ascending<T>(T[] values) where T:IComparable<T> =>
            values[0].CompareTo(values[1])<=0 && values[1].CompareTo(values[2])<=0;

        private void Validate()
        {
            if (GuardSharePercent is < 1 or > 100 || GuardRadius is < 8 or > 200 ||
                ChainRadius is < 1 or > 250 || EruptionRadius is < 1 or > 250 ||
                FrostHalfWidth is < 1 or > 60 || RoarReach is < 100 or > 450 ||
                FlameReach is < 100 or > 450 || RoarSpread is < 1 or > 150 ||
                FlameSpread is < 1 or > 150 || PounceGap is < 8 or > 40 || ChargeGap is < 8 or > 40)
                throw new InvalidDataException("Invalid opening skill range, landing distance or guard share");
            if (AllySplashRadius < 1 || AllySplashRadius > 32)
                throw new InvalidDataException("Invalid AllySplashRadius");
            if (!(AllySplash > 0 && AllySplash <= 1))
                throw new InvalidDataException("Invalid AllySplash");
            if (BossOpeningHpPercent?.Length != 4 || BossOpeningHpPercent.Any(percent => percent is < 1 or > 100))
                throw new InvalidDataException("Invalid BossOpeningHpPercent");
            if (!(EliteStrikeDamage > 0 && EliteStrikeDamage <= 1))
                throw new InvalidDataException("Invalid EliteStrikeDamage");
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
            if (RerollCost <= 0) throw new InvalidDataException("Invalid RerollCost");
            if (FreeOpeningLimit is < 0 or > 1 || FreeMarketLimit is < 0 or > 10 ||
                FreeEliteLimit is < 0 or > 1 || FreePotionLimit is < 0 or > 1)
                throw new InvalidDataException("Invalid mobile reward limits");
            if (SpecialPrices == null || SpecialPrices.Length != 8 || Array.Exists(SpecialPrices, p => p is < 2 or > 999))
                throw new InvalidDataException("Invalid special card prices");
            if (SpecialWeight is < 1 or > 10000 || JokerWeight is < 1 or > 10000 ||
                FeastMana is < 1 or > 10000 || FeastHealPercent is < 1 or > 100 ||
                EventToll is < 1 or > 10000 || PlagueToll is < 1 or > 10000 || PlaguePercent is < 1 or > 99 ||
                EventShopPercent is < 1 or > 80 || EventCursePercent is < 1 or > 95 ||
                EventDuration is < 1 or > 5 || HatchDelay is < 1 or > 9 ||
                GambleCost is < 1 or > 10000 || GambleWin <= GambleCost || GambleWin > 100000 ||
                EventHealTax is < 1 or > 10000 || CoinBoost is < 101 or > 500 || CoinPenalty is < 1 or > 99)
                throw new InvalidDataException("Invalid special card or encounter settings");
            if (PotionPrice <= 0 || PotionCapacity < 1 || SaleChance < 0 || SaleChance > 100 ||
                SalePercent <= 0 || SalePercent >= 100)
                throw new InvalidDataException("Invalid merchant stock or discount");
            if (PotionSellPrice <= 0 || PotionSellPrice > PotionPrice)
                throw new InvalidDataException("Invalid potion sell price");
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
            if (ColdStreakMana < 1 || ColdStreakMana > 10000 || RageSeconds is < 1 or > 60 || RegenSeconds is < 1 or > 60 ||
                !(DuelBonus > 0 && DuelBonus <= 1 && FirstPotionHeal > 0 && FirstPotionHeal <= 1 &&
                  EliteStrikeReduction > 0 && EliteStrikeReduction < 1 && RageBonus > 0 && RageBonus <= 1 &&
                  RegenHeal > 0 && RegenHeal <= 1))
                throw new InvalidDataException("Invalid discovery relic or timed potion parameters");
            if (DiscoveryRelics?.Length != 12 || DiscoveryRelics.Distinct().Count() != DiscoveryRelics.Length ||
                DiscoveryRelics.Any(id => (uint)id >= RelicCount || id is 9 or 16 or 22 or 25 or (>= 44 and < 48)) ||
                UnlockGoals?.Length != DiscoveryRelics.Length || UnlockGoals.Any(v => v < 1 || v > RelicCount - DiscoveryRelics.Length))
                throw new InvalidDataException("Invalid discovery relic IDs or unlock goals");
            if (DifficultyLife?.Length != 13 || DifficultyPower?.Length != 13 ||
                Enumerable.Range(1, 12).Any(i => DifficultyLife[i] <= DifficultyLife[i - 1] ||
                    DifficultyPower[i] <= DifficultyPower[i - 1]) ||
                DifficultyLife.Concat(DifficultyPower).Any(v => v < 1 || v > 300) ||
                CharmMana <= 0 || EchoMana <= 0 || BottleMana <= 0 ||
                !(CharmHeal > 0 && CharmHeal <= 1 && LastHeal > 0 && LastHeal <= 1))
                throw new InvalidDataException("Invalid siege difficulty, discovery goal or charm effect");
            if (GradePrices?.Length != 7 || GradePrices.Any(p => p <= 0 || p > 10000) ||
                GradePrices.Skip(1).Where((price, index) => price <= GradePrices[index]).Any())
                throw new InvalidDataException("GradePrices must increase across all seven grades");
            if (MarketOnlyRelics == null || MarketOnlyRelics.Length > 24 ||
                MarketOnlyRelics.Any(id => id < 0 || id >= 40 || id == 9 || id == 25 || id == 22 || id == 16) ||
                MarketOnlyRelics.Distinct().Count() != MarketOnlyRelics.Length || DiscoveryRelics.Any(MarketOnlyRelics.Contains))
                throw new InvalidDataException("Invalid MarketOnlyRelics or insufficient free rewards");
            if (EliteHighGradeWeight < 1 || EliteHighGradeWeight > 100)
                throw new InvalidDataException("Invalid EliteHighGradeWeight");
            Prices = Enumerable.Range(0, RelicCount).Select(id => GradePrices[RelicGrade(id)]).ToArray();
            if (RelicSynergies?.Length != Prices.Length || RelicSynergies.Any(pair =>
                    pair?.Length != 2 || pair[0] == pair[1] || pair.Any(tag => tag < 0 || tag >= 8)) ||
                Enumerable.Range(0, 8).Any(tag => RelicSynergies.Count(p => p.Contains(tag)) < 6))
                throw new InvalidDataException("Expected two distinct tags per relic and six sources per synergy");
            if (RedMoonAttackPercent?.Length != 3 || !RedMoonAttackPercent.All(ValidPercent) ||
                RedMoonAttackPercent[1] < RedMoonAttackPercent[0] || RedMoonAttackPercent[2] < RedMoonAttackPercent[1])
                throw new InvalidDataException("Invalid RedMoonAttackPercent for two, four or six relics");
            if (ClanWeight?.Length != 3 || ColorWeight?.Length != 3 ||
                ClanWeight.Concat(ColorWeight).Any(v => !(v >= 1 && v <= 5)) ||
                TimeHeal?.Length != 3 || TimeHeal.Any(v => !(v > 0 && v <= 1)) ||
                InterestCap?.Length != 3 || InterestCap.Any(v => v <= 0) || !ValidPercent(InterestPercent) ||
                !Ascending(ClanWeight) || !Ascending(ColorWeight) || !Ascending(TimeHeal) || !Ascending(InterestCap))
                throw new InvalidDataException("Invalid two-, four- or six-relic synergy values");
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
            if (string.IsNullOrEmpty(PracticeLayout) || PracticeLayout.Count(c => c == 'r') != 1 ||
                PracticeKingHp <= 0 || PracticeKingAttack <= 0 || PracticeEnemyPercent is < 1 or > 300)
                throw new InvalidDataException("Expected one practice king and positive practice stats");
            if (Layouts?.Length != 50 || LifeScale?.Length != 50 || PowerScale?.Length != 50 ||
                Layouts.Where((s,i) => string.IsNullOrEmpty(s) || s.Count(c => c == 'r') != ((i+1)%10 == 0 ? 1 : 0)).Any() ||
                LifeScale.Any(v => !(v > 0)) || PowerScale.Any(v => !(v > 0)))
                throw new InvalidDataException("Expected 50 siege waves, one king every tenth wave and positive stat scales");
            if (HpGrowth?.Length != 4 || AttackGrowth?.Length != 4 || SpeedGrowth?.Length != 4)
                throw new InvalidDataException("Expected hp, attack and speed growth for hcds");
            if (RankThresholds?.Length != 10 || RankThresholds[9] != 1 ||
                RankThresholds.Where((v, i) => !(v >= (i == 0 ? 0 : RankThresholds[i - 1]))).Any())
                throw new InvalidDataException("Invalid cumulative RankThresholds");
            if (StartMana < 0 || HealCost <= 0 || DiscountHeal <= 0 ||
                UpgradeCost <= 0 || DiscountUpgrade <= 0 || DiscountUpgrade >= UpgradeCost ||
                DiscountUpgradeLevels <= 0 || UpgradeStep < 0 || CandleLosses <= 0)
                throw new InvalidDataException("Invalid siege economy configuration");
            if (Units?.Length != 47) throw new InvalidDataException("Expected 47 unit types");
            _byKey = new Dictionary<string, SiegeStats>();
            foreach (var unit in Units)
            {
                if (unit == null || string.IsNullOrEmpty(unit.Key) || _byKey.ContainsKey(unit.Key) ||
                    unit.Hp <= 0 || unit.Attack <= 0 || !(unit.Interval > 0) || unit.Speed <= 0 ||
                    unit.Range <= 0 || unit.Height <= 0 || (unit.Key.Length == 2 && unit.Count <= 0))
                    throw new InvalidDataException("Invalid or duplicate siege unit " + unit?.Key);
                unit.ValidateSignature();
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
            foreach (char extra in "abp") RequireUnit(EnemyKey(extra));
            foreach (char symbol in PracticeLayout) RequireUnit(EnemyKey(symbol));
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
