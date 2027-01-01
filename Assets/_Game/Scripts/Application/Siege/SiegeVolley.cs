using System;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        // A prior-version fight must still replay with its original opening, even after
        // finishing the current wave and saving again on this version.
        private bool _volleyRules = true;
        private bool _spentFirstShot;
        private SiegeUnit _volleyShooter;
        public bool VolleyActive => _volleyShooter != null;
        public int VolleyShooterId => _volleyShooter?.Id ?? 0;
        public int VolleyShieldId { get; private set; }
        public int VolleyState { get; private set; }
        public int VolleyHits { get; private set; }
        public const int VolleyFront = 136;

        public static bool InVolley(double x, double y) =>
            x >= 44 && x <= VolleyFront && Math.Abs(y - EliteCenterY) <= EliteHalfWidth;

        public bool InOpeningAttack(double x, double y) =>
            VolleyActive ? InVolley(x, y) : InEliteStrike(x, y);

        private void AssignVolley()
        {
            _volleyShooter = null;
            VolleyShieldId = VolleyState = VolleyHits = 0;
            _spentFirstShot = false;
            if (!_volleyRules || IsPractice || Wave is not (15 or 25 or 35 or 45)) return;
            // Select two existing enemies on the same rank. No extra spawn, random draw or loot.
            double best = double.MaxValue;
            foreach (var mage in _units)
            {
                if (mage.Key != "mage") continue;
                foreach (var shield in _units)
                {
                    if (shield.Key is not ("guard" or "bastion") || shield.PosX >= mage.PosX ||
                        shield.PosY != mage.PosY) continue;
                    double score = Math.Abs(mage.PosY - EliteCenterY) * 10 + mage.PosX - shield.PosX;
                    if (score >= best) continue;
                    best = score;
                    _volleyShooter = mage;
                    VolleyShieldId = shield.Id;
                }
            }
        }

        private void ResolveVolley()
        {
            var shooter = _volleyShooter;
            if (shooter == null) return;
            _spentFirstShot = true;
            VolleyState = Frozen(shooter) ? -1 : 1;
            if (VolleyState < 0 || shooter.Hp <= 0) return;
            shooter.LastAttack = _elapsed;
            shooter.Swing = .2;
            int count = _units.Count;
            for (int i = 0; i < count; i++)
            {
                var ally = _units[i];
                if (!ally.Ally || ally.Hp <= 0 || !InVolley(ally.PosX, ally.PosY)) continue;
                VolleyHits++;
                double damage = shooter.Damage;
                ApplyHit(ally, ally.Front ? damage * _balance.FrontDamage : damage, damage);
                if (ally.Hp <= 0) Fallen(shooter, ally);
            }
        }

        // Advancing the shot to the opening consumes the first normal attack even
        // when the player dodged it or froze the shooter. Later attacks are unchanged.
        private bool ConsumeOpeningShot(SiegeUnit attacker)
        {
            if (!_spentFirstShot || attacker != _volleyShooter) return false;
            _spentFirstShot = false;
            attacker.Cooldown = Interval(attacker);
            return true;
        }
    }
}
