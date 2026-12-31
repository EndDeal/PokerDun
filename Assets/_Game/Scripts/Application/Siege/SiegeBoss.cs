using System;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        public const double EliteCenterY = 68, EliteUpperY = 36, EliteLowerY = 100;
        public const double EliteFrontX = 196, EliteHalfWidth = 10;
        public int ElitePattern => !IsPractice && (Wave == 10 || Wave == 20 || Wave == 40) ? Wave : 0;
        public int EliteStrikeState { get; private set; }

        public bool InEliteStrike(double x, double y) => ElitePattern switch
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

            // Check the formation once. Fallen can add new skeletons while resolving hits.
            int count = _units.Count;
            for (int i = 0; i < count; i++)
            {
                var ally = _units[i];
                if (ally.Ally && ally.Hp > 0 && InEliteStrike(ally.PosX, ally.PosY))
                {
                    // Preserve the original hit in the ledger, even when the relic absorbs half.
                    double hit = king.Damage * _balance.EliteStrikeDamage;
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
        public float BossSourceX => _boss?.X ?? 0;
        public float BossSourceY => _boss?.Y ?? 0;
        public float BossRadius { get; private set; }

        private void EndPattern()
        {
            _bossTarget = null;
            BossTelegraph = null;
            BossHit = _castTicks = _castLength = 0;
            BossTargetX = BossTargetY = BossRadius = 0;
        }

        private void StartBoss()
        {
            EndPattern();
            _thrustDue = false;
            _boss = Wave == 30 || Wave == 50 ? _units.Find(u => u.Key == "king") : null;
            if (_boss != null) AimPattern();
        }

        private void WindUp(double seconds, double radius)
        {
            _castLength = _castTicks = Math.Max(1, Round(seconds / Step));
            BossRadius = (float)radius;
        }

        private void AimPattern()
        {
            double best = double.MaxValue;
            // Choose a live target once. Moving away from the marked ground avoids a hit.
            foreach (var u in _units)
            {
                if (!u.Ally || u.Hp <= 0 || u.SpawnDelay > 0) continue;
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
                BossTelegraph = "lance";
                BossTargetX = 42;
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
                BossDamage(_boss, victim, factor);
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
            double amount = king.Damage * factor;
            ApplyHit(victim, victim.Front ? amount * _balance.FrontDamage : amount, amount);
            if (victim.Hp <= 0) Fallen(king, victim);
        }
    }
}
