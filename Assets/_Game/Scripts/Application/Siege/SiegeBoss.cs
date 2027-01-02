using System;
using System.Collections.Generic;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        public const double EliteCenterY = 68, EliteUpperY = 36, EliteLowerY = 100;
        public const double EliteFrontX = 196, EliteHalfWidth = 10;
        public int ElitePattern => !IsPractice && (Wave == 10 || Wave == 20 || Wave == 40) ? Wave : 0;
        public int EliteStrikeState { get; private set; }
        public bool PercentOpenings { get; private set; }
        public int OpeningHpPercent => PercentOpenings && (ElitePattern != 0 || VeteranPattern == 30)
            ? _balance.BossOpeningHpPercent[Wave / 10 - 1] : 0;
        public bool OpeningMissed { get; private set; }

        public SiegeRun EnablePercentOpenings()
        {
            if (TacticsEnabled && !IsPractice && Wave == 1 && Phase == "offer") PercentOpenings = true;
            return this;
        }

        private double OpeningDamage(SiegeUnit king, SiegeUnit victim, double attackFactor) =>
            OpeningHpPercent > 0 ? victim.MaxHp * (OpeningHpPercent / 100.0) : king.Damage * attackFactor;

        // A delayed ambush is a cast, never an extra time-zero elite strike.
        public int VeteranPattern => Veterans && !IsPractice && Wave is 20 or 30 or 40 ? Wave : 0;
        public bool RearAmbush { get; private set; }
        public int AmbushHits { get; private set; }
        public bool AmbushCancelled { get; private set; }
        private HashSet<SiegeUnit> _ambushTargets;

        // Only the living units marked at deployment are eligible. A revival ends the mark.
        public bool IsAmbushTarget(SiegeUnit unit) => RearAmbush && unit != null && unit.Hp > 0 &&
            !unit.Revived && _ambushTargets.Contains(unit);
        public const double FanOrigin = 301, AmbushBack = 42, AmbushFront = 166;
        public const double StormRearX = 92, StormRadius = 22;
        public static double FanHalfWidth(double x) => (FanOrigin - x) / 8;
        public double AmbushHalfWidth => _balance.LanceHalfWidth;

        public static (double X, double Y) StormCenter(int index) => index switch
        {
            0 => (StormRearX, EliteCenterY),
            1 => (EliteFrontX, EliteUpperY),
            2 => (EliteFrontX, EliteLowerY),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

        private static bool InStorm(double x, double y)
        {
            for (int i = 0; i < 3; i++)
            {
                var center = StormCenter(i);
                double dx = x - center.X, dy = y - center.Y;
                if (dx * dx + dy * dy <= StormRadius * StormRadius) return true;
            }
            return false;
        }

        public bool InEliteStrike(double x, double y) => VeteranPattern switch
        {
            20 => x >= 44 && x <= FanOrigin && Math.Abs(y - EliteCenterY) <= FanHalfWidth(x),
            30 => x >= AmbushBack && x <= AmbushFront && Math.Abs(y - EliteCenterY) <= AmbushHalfWidth,
            40 => InStorm(x, y),
            _ => InClassicStrike(x, y)
        };

        private bool InClassicStrike(double x, double y) => ElitePattern switch
        {
            10 => Math.Abs(y - EliteCenterY) <= EliteHalfWidth,
            20 => Math.Abs(y - EliteUpperY) <= EliteHalfWidth || Math.Abs(y - EliteLowerY) <= EliteHalfWidth,
            40 => Math.Abs(y - EliteCenterY) <= EliteHalfWidth || Math.Abs(x - EliteFrontX) <= EliteHalfWidth,
            _ => false
        };

        private void ResolveEliteStrike()
        {
            if (ElitePattern == 0) return;
            var king = _units.Find(u => u.Key == "king" && u.Hp > 0);
            if (king == null) return;
            EliteStrikeState = Frozen(king) ? -1 : 1;
            if (EliteStrikeState < 0) return;

            // A shield or a frozen caster is not a successful dodge.
            OpeningMissed = PercentOpenings;
            // Check the formation once. Fallen can add new skeletons while resolving hits.
            int count = _units.Count;
            for (int i = 0; i < count; i++)
            {
                var ally = _units[i];
                if (ally.Ally && ally.Hp > 0 && InEliteStrike(ally.PosX, ally.PosY))
                {
                    // Preserve the original hit in the ledger, even when the relic absorbs half.
                    OpeningMissed = false;
                    double hit = OpeningDamage(king, ally, _balance.EliteStrikeDamage);
                    double damage = ally.Front ? hit * _balance.FrontDamage : hit;
                    if (Has(59))
                    {
                        damage *= 1 - _balance.EliteStrikeReduction;
                        Trigger(59, ally);
                    }
                    ApplyHit(ally, damage, hit);
                    if (ally.Hp <= 0) Fallen(king, ally);
                }
            }
        }

        private SiegeUnit _boss, _bossTarget;
        private int _castTicks, _castLength;
        private bool _thrustDue;

        public string BossTelegraph { get; private set; }
        public int BossHit { get; private set; }
        public float BossProgress => _castLength > 0 ? 1f - (float)_castTicks / _castLength : 0;
        public float BossTargetX { get; private set; }
        public float BossTargetY { get; private set; }
        public float BossSourceX => RearAmbush ? (float)AmbushFront : _boss?.X ?? 0;
        public float BossSourceY => _boss?.Y ?? 0;
        public float BossRadius { get; private set; }

        private void EndPattern()
        {
            _ambushTargets?.Clear();
            RearAmbush = false;
            _bossTarget = null;
            BossTelegraph = null;
            BossHit = _castTicks = _castLength = 0;
            BossTargetX = BossTargetY = BossRadius = 0;
        }

        private void StartBoss()
        {
            EndPattern();
            OpeningMissed = false;
            AmbushHits = 0;
            AmbushCancelled = false;
            _thrustDue = false;
            _boss = Wave == 30 || Wave == 50 ? _units.Find(u => u.Key == "king") : null;
            if (_boss != null) AimPattern(VeteranPattern == 30);
        }

        private void CancelFrozenAmbush()
        {
            if (!RearAmbush) return;
            AmbushCancelled = true;
            _thrustDue = true;
            _boss.Cooldown = _balance.LanceRecovery;
            EndPattern();
        }

        private void WindUp(double seconds, double radius)
        {
            _castLength = _castTicks = Math.Max(1, Round(seconds / Step));
            BossRadius = (float)radius;
        }

        private void AimPattern(bool ambush = false)
        {
            double best = double.MaxValue;
            // The opening ambush locks identities. Later casts lock a point on the ground.
            if (ambush) _ambushTargets ??= new HashSet<SiegeUnit>();
            foreach (var u in _units)
            {
                if (!u.Ally || u.Hp <= 0 || u.SpawnDelay > 0) continue;
                if (ambush && InEliteStrike(u.PosX, u.PosY)) _ambushTargets.Add(u);
                double dx = _boss.PosX - u.PosX, dy = _boss.PosY - u.PosY;
                double score = dx * dx + dy * dy;
                if (score >= best) continue;
                best = score;
                _bossTarget = u;
            }
            if (_bossTarget == null) return;
            BossTargetY = _bossTarget.Y;
            if (Wave == 30)
            {
                RearAmbush = ambush;
                BossTelegraph = "lance";
                BossTargetX = (float)AmbushBack;
                if (ambush) BossTargetY = (float)EliteCenterY;
                WindUp(_balance.LanceWindup, _balance.LanceHalfWidth);
            }
            else
            {
                BossTelegraph = "sun";
                BossTargetX = _bossTarget.X;
                WindUp(_balance.SunWindup, _balance.SunRadius);
            }
        }

        private bool InPattern(SiegeUnit u)
        {
            if (RearAmbush) return IsAmbushTarget(u);
            double dy = u.Y - BossTargetY;
            if (BossTelegraph == "lance")
                return u.X >= BossTargetX && u.X <= BossSourceX && Math.Abs(dy) <= BossRadius;
            double dx = u.X - BossTargetX;
            return dx * dx + dy * dy <= BossRadius * BossRadius;
        }

        // Called only on unfrozen simulation steps. Between casts use normal pursuit.
        private bool AdvanceBoss()
        {
            if (_bossTarget == null)
            {
                if (_thrustDue || _boss.Cooldown > 0) return false;
                AimPattern();
                return _bossTarget != null;
            }
            if (--_castTicks > 0) return true;

            // Only an empty initial target set counts, never a fallen or revived mark.
            if (RearAmbush) OpeningMissed = PercentOpenings && _ambushTargets.Count == 0;
            _boss.Swing = .2;
            _boss.LastAttack = _elapsed;
            Cue?.Invoke(new SiegeCue(BossTelegraph, _boss, _bossTarget, BossHit + 1, BossTargetX, BossTargetY));
            bool lance = BossTelegraph == "lance";
            double factor = lance ? _balance.LanceDamage : _balance.SunDamage[BossHit];
            // Fallen may append skeletons. Only actors present at the start of this impact are eligible.
            int count = _units.Count;
            for (int i = 0; i < count; i++)
            {
                var victim = _units[i];
                if (!victim.Ally || victim.Hp <= 0 || victim.SpawnDelay > 0 || !InPattern(victim)) continue;
                int taken = victim.Taken;
                BossDamage(_boss, victim, factor);
                if (RearAmbush && victim.Taken > taken) AmbushHits++;
            }
            if (!lance && BossHit < 2)
            {
                BossHit++;
                WindUp(_balance.SunGap, BossHit == 2 ? _balance.SunFinishRadius : _balance.SunRadius);
                return true;
            }

            _thrustDue = lance;
            _boss.Cooldown = lance ? _balance.LanceRecovery : _balance.SunRecovery;
            EndPattern();
            return true;
        }

        private void BossThrust(SiegeUnit victim)
        {
            _thrustDue = false;
            _boss.LastAttack = _elapsed;
            _boss.Swing = .2;
            _boss.Cooldown = _balance.LanceRecovery;
            BossDamage(_boss, victim, _balance.ThrustDamage);
        }

        private void BossDamage(SiegeUnit king, SiegeUnit victim, double factor)
        {
            double amount = RearAmbush ? OpeningDamage(king, victim, factor) : king.Damage * factor;
            ApplyHit(victim, victim.Front ? amount * _balance.FrontDamage : amount, amount);
            if (victim.Hp <= 0) Fallen(king, victim);
        }
    }
}
