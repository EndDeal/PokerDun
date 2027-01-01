using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    [DataContract]
    public struct SiegeReviewUnit
    {
        [DataMember(IsRequired = true)] public int Id { get; private set; }
        [DataMember(IsRequired = true)] public string Key { get; private set; }
        [DataMember(IsRequired = true)] public double X { get; private set; }
        [DataMember(IsRequired = true)] public double Y { get; private set; }
        [DataMember(IsRequired = true)] public int Hp { get; private set; }
        [DataMember(IsRequired = true)] public int MaxHp { get; private set; }
        [DataMember(IsRequired = true)] public bool InDanger { get; private set; }

        internal SiegeReviewUnit(SiegeUnit unit, bool inDanger)
        {
            Id = unit.Id;
            Key = unit.Key;
            X = unit.PosX;
            Y = unit.PosY;
            Hp = unit.Hp;
            MaxHp = unit.MaxHp;
            InDanger = inDanger;
        }

        internal bool Valid(bool ally)
        {
            if (Id <= 0 || Hp <= 0 || MaxHp < Hp || !(X >= 0 && X <= 4096 && Y >= 0 && Y <= 256))
                return false;
            if (ally) return Key?.Length == 2 && SiegeHand.Clans.IndexOf(Key[0]) >= 0 &&
                Key[1] >= '0' && Key[1] <= '9';
            return !InDanger && Key is "knight" or "guard" or "mage" or "king" or "raider" or "bastion" or "bomber";
        }
    }

    // One attempt only. Never retain live actors or feed observations back into combat.
    [DataContract]
    public sealed class SiegeBattleReview
    {
        [DataMember(IsRequired = true)] public int Wave { get; private set; }
        [DataMember(IsRequired = true)] public bool Won { get; private set; }
        [DataMember(IsRequired = true)] public SiegeReviewUnit[] Allies { get; private set; }
        [DataMember(IsRequired = true)] public SiegeReviewUnit[] Enemies { get; private set; }
        [DataMember(IsRequired = true)] public int ElitePattern { get; private set; }
        [DataMember(EmitDefaultValue = false)] public int VeteranPattern { get; private set; }
        [DataMember(EmitDefaultValue = false)] public double AmbushHalfWidth { get; private set; }
        [DataMember(IsRequired = true)] public bool VolleyActive { get; private set; }
        [DataMember(IsRequired = true)] public int VolleyShooterId { get; private set; }
        [DataMember(IsRequired = true)] public int VolleyShieldId { get; private set; }
        [DataMember(IsRequired = true)] public bool OpeningFrozen { get; private set; }
        [DataMember(IsRequired = true)] public int DangerHits { get; private set; }
        [DataMember(IsRequired = true)] public int FirstDeathId { get; private set; }
        [DataMember(IsRequired = true)] public string FirstDeathKey { get; private set; }
        [DataMember(IsRequired = true)] public int AttackerId { get; private set; }
        [DataMember(IsRequired = true)] public string AttackerKey { get; private set; }
        [DataMember(IsRequired = true)] public int StartMana { get; private set; }
        [DataMember(IsRequired = true)] public int StartPotions { get; private set; }
        [DataMember(IsRequired = true)] public int Mana { get; private set; }
        [DataMember(IsRequired = true)] public int Potions { get; private set; }
        [DataMember(IsRequired = true)] public int HealCost { get; private set; }
        [DataMember(IsRequired = true)] public bool CanHeal { get; private set; }

        internal SiegeBattleReview(SiegeRun run)
        {
            Wave = run.Wave;
            ElitePattern = run.ElitePattern;
            VeteranPattern = run.VeteranPattern;
            if (VeteranPattern == 30) AmbushHalfWidth = run.AmbushHalfWidth;
            VolleyActive = run.VolleyActive;
            VolleyShooterId = VolleyActive ? run.VolleyShooterId : 0;
            VolleyShieldId = VolleyActive ? run.VolleyShieldId : 0;
            Mana = StartMana = run.Mana;
            Potions = StartPotions = run.BottleCount;
            HealCost = run.HealingLocked ? int.MaxValue : run.HealCost;
            int allies = 0, enemies = 0;
            for (int i = 0; i < run.Units.Count; i++)
            {
                var u = run.Units[i];
                if (u.Hp <= 0) continue;
                if (u.Ally) allies++;
                else enemies++;
            }
            Allies = new SiegeReviewUnit[allies];
            Enemies = new SiegeReviewUnit[enemies];
            allies = enemies = 0;
            for (int i = 0; i < run.Units.Count; i++)
            {
                var u = run.Units[i];
                if (u.Hp <= 0) continue;
                if (!u.Ally) Enemies[enemies++] = new SiegeReviewUnit(u, false);
                else
                {
                    bool danger = run.InOpeningAttack(u.PosX, u.PosY);
                    Allies[allies++] = new SiegeReviewUnit(u, danger);
                    if (u.Hp < u.MaxHp && StartMana >= HealCost) CanHeal = true;
                }
            }
        }

        internal void RecordDangerHit() => DangerHits++;

        internal void RecordDeath(SiegeUnit victim, SiegeUnit attacker)
        {
            if (FirstDeathId != 0) return;
            FirstDeathId = victim.Id;
            FirstDeathKey = victim.Key;
            AttackerId = attacker?.Id ?? 0;
            AttackerKey = attacker?.Key;
        }

        internal void Finish(SiegeRun run)
        {
            Won = run.Survivors > 0;
            OpeningFrozen = run.EliteStrikeState == -1 || run.VolleyState == -1 || run.AmbushCancelled;
            if (VeteranPattern == 30) DangerHits = run.AmbushHits;
            Mana = run.Mana;
            Potions = run.BottleCount;
        }

        internal bool IsValid(int wave, bool won)
        {
            if (Wave != wave || Won != won || StartMana < 0 || Mana < 0 || HealCost < 0 ||
                StartPotions is < 0 or > 3 || Potions < 0 || Potions > StartPotions ||
                Allies == null || Allies.Length > 4096 || Enemies == null || Enemies.Length > 4096 ||
                ElitePattern != (Wave is 10 or 20 or 40 ? Wave : 0) ||
                VeteranPattern != 0 && (VeteranPattern != Wave || Wave is not (20 or 30 or 40)) ||
                (VeteranPattern == 30 ? !(AmbushHalfWidth > 0 && AmbushHalfWidth <= 128)
                                      : AmbushHalfWidth != 0) ||
                VolleyActive && Wave is not (15 or 25 or 35 or 45) ||
                VolleyActive != (VolleyShooterId > 0) || VolleyActive != (VolleyShieldId > 0) ||
                VolleyShooterId < 0 || VolleyShieldId < 0 || OpeningFrozen && DangerHits != 0) return false;

            int exposed = 0;
            bool heal = false, death = false, attacker = false, shooter = false, shield = false;
            foreach (var u in Allies)
            {
                if (!u.Valid(true)) return false;
                if (u.InDanger) exposed++;
                if (u.Hp < u.MaxHp && StartMana >= HealCost) heal = true;
                if (u.Id == FirstDeathId && u.Key == FirstDeathKey) death = true;
            }
            foreach (var u in Enemies)
            {
                if (!u.Valid(false)) return false;
                if (u.Id == AttackerId && u.Key == AttackerKey) attacker = true;
                if (u.Id == VolleyShooterId && u.Key == "mage") shooter = true;
                if (u.Id == VolleyShieldId && u.Key is "guard" or "bastion") shield = true;
            }
            return heal == CanHeal && DangerHits >= 0 && DangerHits <= exposed &&
                shooter == VolleyActive && shield == VolleyActive &&
                (death || FirstDeathId == 0 && FirstDeathKey == null) &&
                (attacker && death || AttackerId == 0 && AttackerKey == null);
        }
    }

    public sealed partial class SiegeRun
    {
        public SiegeBattleReview LastBattle { get; private set; }

        // Only a failed attempt returning to preparation needs extra checkpoint data.
        // An in-flight fight or pending choice reconstructs the review during step replay.
        private bool HasRetryReview => Phase == "prepare" && LastBattle != null && !LastBattle.Won && LastBattle.Wave == Wave;

        private void WriteRetryReview(BinaryWriter w)
        {
            if (!HasRetryReview) return;
            using var buffer = new MemoryStream();
            new DataContractJsonSerializer(typeof(SiegeBattleReview)).WriteObject(buffer, LastBattle);
            w.Write((int)buffer.Length);
            w.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
        }

        private void ReadRetryReview(BinaryReader r)
        {
            if (r.BaseStream.Position == r.BaseStream.Length) return;
            Require(Phase == "prepare" && (MobileReviveUsed || PhoenixUsed));
            int size = Number(r, 1, MaxProgressBytes);
            Require(size <= r.BaseStream.Length - r.BaseStream.Position);
            using var input = new MemoryStream(r.ReadBytes(size), false);
            try
            {
                LastBattle = (SiegeBattleReview)new DataContractJsonSerializer(typeof(SiegeBattleReview)).ReadObject(input);
            }
            catch (Exception ex) when (ex is XmlException or FormatException)
            {
                throw new InvalidDataException("Invalid battle review", ex);
            }
            Require(LastBattle != null && LastBattle.IsValid(Wave, false));
        }
    }
}
