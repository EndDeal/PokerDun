using System;
using System.Linq;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        private const double Step = 1.0 / 60;
        private double _accumulator;
        private double _elapsed;
        private double _endDelay;
        private int _rewinds;
        private SiegeUnit[] _rewindTargets = Array.Empty<SiegeUnit>();
        private int _losses;
        private int _bones;
        private bool _shieldUsed;
        private bool _anchorUsed;
        private bool _armyBuffsShown;
        private bool _banner;
        private bool _greed;
        private int _missing;
        private double _redMoonFactor;

        public int RedMoonAttackPercent
        {
            get
            {
                int count = SynergyCount(4);
                return count < 2 ? 0 : _balance.RedMoonAttackPercent[SiegeHand.SynergyIndex(count)];
            }
        }

        private static int Round(double value) => (int)Math.Floor(value + .5);
        private static double Clamp(double v, double min, double max) => Math.Max(min, Math.Min(max, v));

        private SiegeUnit Spawn(string key, int summonRelicId = -1)
        {
            var stats = _balance[key];
            var unit = new SiegeUnit(++_nextId, stats, _combat, summonRelicId);
            if (unit.Ally)
            {
                ApplyLevel(unit);
                unit.SummonedAt = Wave;
                if (!IsPractice) _participants.Add(unit);
            }
            else if (IsPractice && Wave == 1 && key == "king")
            {
                unit.Hp = unit.MaxHp = _balance.PracticeKingHp;
                unit.Damage = _balance.PracticeKingAttack;
            }
            else
            {
                int life = IsPractice ? _balance.PracticeEnemyPercent : _balance.DifficultyLife[Difficulty];
                int power = IsPractice ? _balance.PracticeEnemyPercent : _balance.DifficultyPower[Difficulty];
                unit.Hp = unit.MaxHp = (int)Math.Ceiling(stats.Hp * _balance.LifeScale[Wave - 1] * (life / 100.0));
                unit.Damage = Math.Ceiling(stats.Attack * _balance.PowerScale[Wave - 1] * (power / 100.0));
            }
            _units.Add(unit);
            return unit;
        }

        private double Growth(int clan, int[] rates) => 1 + rates[clan] * Levels[clan] / 100.0;

        private void ApplyLevel(SiegeUnit unit)
        {
            // Recalculate from base stats each level and preserve missing HP on survivors.
            double scale = SummonStatPercent(unit.SummonRelicId, unit.Key) / 100.0;
            int next = Math.Max(1, Round(unit.Stats.Hp * Growth(unit.Clan, _balance.HpGrowth) * scale));
            unit.Hp += next - unit.MaxHp;
            unit.MaxHp = next;
            unit.Damage = unit.Stats.Attack * Growth(unit.Clan, _balance.AttackGrowth) * scale;
        }

        private void Deploy()
        {
            DeployLine(false);
            DeployLine(true);
            RefreshFormation();
        }

        private void DeployLine(bool front)
        {
            var line = _units.Where(u => u.Ally && u.Front == front)
                .OrderByDescending(u => u.Stats.Height).ToArray();
            if (line.Length == 0) return;
            int cols = (line.Length + 4) / 5;
            int rows = (line.Length + cols - 1) / cols;
            double spacingX = Math.Min(36, (front ? 67.0 : 76.0) / Math.Max(1, cols - 1));
            double spacingY = Math.Min(32, 105.0 / Math.Max(1, rows - 1));
            for (int i = 0; i < line.Length; i++)
            {
                int col = i % cols, row = i / cols;
                line[i].PosX = (front ? 200 : 96) + (col - (cols - 1) / 2.0) * spacingX + (row % 2 == 1 ? 4 : -4);
                line[i].PosY = 68 + (row - (rows - 1) / 2.0) * spacingY + (col % 2 == 1 ? 3 : -3);
            }
        }

        private void StartBattle()
        {
            LockTactics();
            LastBattle = IsPractice ? null : new SiegeBattleReview(this);
            BattleSteps = 0;
            _accumulator = _elapsed = _endDelay = 0;
            ClearPotionEffects();
            _firstPotionUsed = _duelShown = false;
            StartBoss();
            _rewinds = _losses = _bones = 0;
            _shieldUsed = _anchorUsed = false;
            _armyBuffsShown = false;
            _redMoonFactor = 1 + RedMoonAttackPercent / 100.0;
            int suits = 0;
            _missing = 4;
            foreach (var card in _cards)
            {
                int bit = 1 << SiegeHand.Clans.IndexOf(card[1]);
                if ((suits & bit) == 0) _missing--;
                suits |= bit;
            }
            _greed = Has(28) && Mana >= _balance.GreedMana;
            int army = 0;
            if (Has(6))
                foreach (var unit in _units)
                    if (unit.Ally) army |= 1 << unit.Clan;
            _banner = army == 15;
            if (Has(2))
            {
                int capacity = (int)Math.Min(_balance.RewindTargets, _units.Count + (long)_balance.BoneLimit);
                if (_rewindTargets.Length < capacity) _rewindTargets = new SiegeUnit[capacity];
            }
        }

        private void RewindWounds()
        {
            // Keep only the largest deficits. Strict comparison retains field order on ties.
            int count = 0;
            foreach (var unit in _units)
            {
                if (!unit.Ally || unit.Hp <= 0 || unit.Hp >= unit.MaxHp) continue;
                int deficit = unit.MaxHp - unit.Hp;
                int i = count;
                while (i > 0)
                {
                    var previous = _rewindTargets[i - 1];
                    if (previous.MaxHp - previous.Hp >= deficit) break;
                    if (i < _rewindTargets.Length) _rewindTargets[i] = previous;
                    i--;
                }
                if (i == _rewindTargets.Length) continue;
                _rewindTargets[i] = unit;
                if (count < _rewindTargets.Length) count++;
            }
            for (int i = 0; i < count; i++)
            {
                var unit = _rewindTargets[i];
                _rewindTargets[i] = null;
                if (unit.Heal(_balance.RewindHeal)) Trigger(2, unit);
            }
        }

        private void AdvanceBattle(float seconds)
        {
            // One normal-speed wall second advances 1.2 seconds in the prototype.
            _accumulator += seconds * 1.2;
            while (Phase == "battle" && _accumulator >= Step)
            {
                _accumulator -= Step;
                AdvanceBattleStep();
            }
        }

        private void FinishWave()
        {
            LastBattle?.Finish(this);
            if (Survivors == 0)
            {
                ResolveDefeat();
                return;
            }
            CountSurvivors();
            ClearRetry();
            // Only victories with another battle ahead need a relic selection.
            if (_kingDefeated && Wave < _balance.Layouts.Length) OfferEliteReward();
            else NextWave();
        }

        private void NextWave()
        {
            if (Wave >= _balance.Layouts.Length)
            {
                Phase = "won";
                return;
            }
            if (IsPractice && Wave == 1)
            {
                // Finish the lesson at the first regular merchant after taking the elite reward.
                Wave = 5;
            }
            else Wave++;
            BeginWave();
            // Any displayed relic must leave enough for any of the three bottles.
            if (IsPractice && IsMarket)
                Mana = Math.Max(Mana, checked(_offer.Max(RelicPrice) + _balance.PotionPrice));
        }

        private void SimulateStep()
        {
            if (_elapsed == 0)
            {
                ResolveEliteStrike();
                ResolveVolley();
            }
            _elapsed += Step;
            if (Has(2) && _rewinds < _balance.RewindCount && _elapsed >= _balance.RewindInterval * (_rewinds + 1))
            {
                _rewinds++;
                RewindWounds();
            }

            foreach (var unit in _units) unit.Assigned = 0;
            // Fallen allies can add a skeleton during this pass.
            for (int i = 0; i < _units.Count; i++)
            {
                var unit = _units[i];
                if (unit.Hp <= 0 || Frozen(unit)) continue;
                unit.SpawnDelay -= Step;
                if (unit.SpawnDelay > 0) continue;
                if (_elapsed - unit.LastAttack > _balance.StreakWindow) unit.Streak = 0;
                unit.Cooldown = Math.Max(0, unit.Cooldown - Step);
                unit.Swing = Math.Max(0, unit.Swing - Step);
                // Each attacker sees the current line. A previous strike in this tick can remove its last guard.
                bool guarding = !unit.Ally && _elapsed < _balance.GuardTime &&
                    _units.Exists(u => u.Front && u.Hp > 0 && u.SpawnDelay <= 0);
                Act(unit, guarding);
            }
            _units.RemoveAll(u => u.Hp <= 0);
            SeparateUnits();
            // Resolve revival and death summons first, including allies still entering the field.
            if (!_units.Exists(u => u.Ally) || !_units.Exists(u => !u.Ally)) BeginEndDelay();
            else AdvancePotionEffects();
        }

        private void BeginEndDelay()
        {
            _endDelay = 1.65;
            ClearPotionEffects();
            EndPattern();
        }

        private static double StrikeRange(SiegeUnit unit, SiegeUnit target) =>
            Math.Max(unit.Stats.Range + (unit.Ally ? 10 : 3), 18 + (unit.Stats.Height + target.Stats.Height) * .205);

        private const double MaxFriendlySpacing = 31;
        private const double MaxSeparation = 23;

        private static double Spacing(SiegeUnit a, SiegeUnit b) =>
            Math.Min(MaxFriendlySpacing, 18 + (a.Stats.Height + b.Stats.Height) * .16);

        private bool AllyInPath(SiegeUnit unit, SiegeUnit target)
        {
            double vx = target.PosX - unit.PosX, vy = target.PosY - unit.PosY;
            double length = Math.Sqrt(vx * vx + vy * vy);
            foreach (var ally in _units)
            {
                if (!ally.Ally || ally == unit || ally.Hp <= 0 || ally.SpawnDelay > 0) continue;
                double x = ally.PosX - unit.PosX, y = ally.PosY - unit.PosY;
                double space = Spacing(unit, ally);
                if (x * x + y * y < space * space && x * vx + y * vy > 0 &&
                    Math.Abs(x * vy - y * vx) <= 12 * length) return true;
            }
            return false;
        }

        private void Act(SiegeUnit unit, bool guarding)
        {
            if (unit == _boss && AdvanceBoss()) return;
            var plan = Opener(unit);
            var marked = PlannedEnemy(plan);
            SiegeUnit enemy = null, reachable = null;
            bool meleeReady = unit.Front && unit.Stats.Range <= 40 && unit.Cooldown <= 0;
            double reachableScore = double.MaxValue, reachableDistance = 0;
            double distance = double.MaxValue, score = double.MaxValue, dx = 0, dy = 0;
            bool ally = unit.Ally;
            double originX = unit.PosX, originY = unit.PosY;
            for (int i = 0; i < _units.Count; i++)
            {
                var other = _units[i];
                if (other == unit || other.Hp <= 0 || other.SpawnDelay > 0) continue;
                double x = other.PosX - originX, y = other.PosY - originY;
                if (ally != other.Ally)
                {
                    if (marked != null && other != marked) continue;
                    if (guarding && !ally && !other.Front) continue;
                    double d = Math.Sqrt(x * x + y * y * .7744);
                    double priority = d + Math.Abs(y) * .61 + Math.Min(4, other.Assigned) * 13
                        - (d <= unit.Stats.Range ? 12 : 0);
                    if (meleeReady && priority < reachableScore && d <= StrikeRange(unit, other))
                    {
                        reachable = other;
                        reachableScore = priority;
                        reachableDistance = d;
                    }
                    if (priority >= score) continue;
                    score = priority;
                    distance = d;
                    enemy = other;
                }
                else
                {
                    // Friendly repulsion is zero outside the pair's spacing.
                    double squared = x * x + y * y;
                    if (squared >= MaxFriendlySpacing * MaxFriendlySpacing) continue;
                    double space = Spacing(unit, other);
                    if (squared > space * space) continue;
                    double d = Math.Sqrt(squared);
                    double force = Math.Max(0, space - d) * 3.2 / (d == 0 ? 1 : d);
                    dx -= x * force;
                    dy -= y * force;
                }
            }

            if (plan != null && plan.Moves && enemy != null && unit.Cooldown <= 0)
            {
                LandOpener(unit, enemy, plan);
                return;
            }
            double range = enemy == null ? 0 : StrikeRange(unit, enemy);
            // A brief approach keeps normal formation. Intervene only during a continuous missed opportunity.
            if (meleeReady && enemy != null && distance > range)
            {
                bool blocked = reachable == null && distance - range <= _balance.BlockedReach && AllyInPath(unit, enemy);
                unit.MissTicks = reachable == null ? 0 : unit.MissTicks + 1;
                unit.BlockedTicks = !blocked ? 0 : unit.BlockedTarget == enemy.Id ? unit.BlockedTicks + 1 : 1;
                unit.BlockedTarget = enemy.Id;
                if ((unit.MissTicks - 1) * Step >= _balance.MeleeWaitSeconds)
                {
                    enemy = reachable;
                    distance = reachableDistance;
                    range = StrikeRange(unit, enemy);
                }
                else if ((unit.BlockedTicks - 1) * Step >= _balance.MeleeWaitSeconds)
                    range += _balance.BlockedReach;
            }
            else unit.ResetPursuit();
            if (enemy != null) enemy.Assigned++;
            if (enemy != null && distance <= range)
            {
                if (unit.Cooldown <= 0)
                {
                    unit.ResetPursuit();
                    if (unit == _boss) BossThrust(enemy);
                    else if (!ConsumeOpeningShot(unit)) Strike(unit, enemy);
                }
            }
            else
            {
                double vx = enemy != null ? enemy.PosX - unit.PosX : (unit.Ally ? 1 : -1);
                double vy = enemy != null ? (enemy.PosY - unit.PosY) * .53 : 0;
                double length = Math.Sqrt(vx * vx + vy * vy);
                if (length == 0) length = 1;
                // A rear melee unit can spend a whole fight yielding to the front row.
                // On its first approach, keep sideways separation but stop pushing it backwards.
                if (meleeReady && enemy != null && unit.LastAttack < 0 &&
                    _elapsed >= _balance.FirstApproachSeconds && reachable == null && AllyInPath(unit, enemy))
                {
                    double push = (dx * vx + dy * vy) / length;
                    if (push < 0)
                    {
                        dx -= push * vx / length;
                        dy -= push * vy / length;
                    }
                }
                dx += unit.Stats.Speed * unit.Pace * vx / length;
                dy += unit.Stats.Speed * vy / length;
            }
            unit.PosX = Clamp(unit.PosX + dx * Step * (enemy != null ? 1 : 2), unit.Ally ? 43 : 42,
                unit.Ally ? (enemy != null ? 453 : 375) : 460);
            unit.PosY = Clamp(unit.PosY + dy * Step, 10, 126);
        }

        private static bool AwaitingFirstStrike(SiegeUnit unit) =>
            unit.LastAttack < 0 && unit.Front && unit.Stats.Range <= 40;

        private void SeparateUnits()
        {
            bool lateFormation = Wave > 30 && _elapsed >= _balance.FirstApproachSeconds;
            for (int i = 0; i < _units.Count; i++)
            {
                var u = _units[i];
                double ux = u.PosX, uy = u.PosY;
                for (int j = i + 1; j < _units.Count; j++)
                {
                    var v = _units[j];
                    double x = v.PosX - ux, y = v.PosY - uy;
                    double squared = x * x + y * y;
                    if (squared >= MaxSeparation * MaxSeparation) continue;
                    double d = Math.Sqrt(squared);
                    double space = Math.Min(MaxSeparation, 9 + (v.Stats.Height + u.Stats.Height) * .19);
                    if (d >= space) continue;
                    double shift = (space - d) * .34 / (d == 0 ? 1 : d);
                    double a = x * shift, b = (d > 0 ? y : 1) * shift;
                    // In the dense final waves, an ally who already struck can yield the whole
                    // separation distance. Keep the pair's total displacement and radius unchanged.
                    double share = 1;
                    if (Frozen(u))
                    {
                        if (Frozen(v)) continue;
                        share = 0;
                    }
                    else if (Frozen(v)) share = 2;
                    else if (lateFormation && u.Ally && v.Ally)
                    {
                        if (x > 0 && v.LastAttack >= 0 && AwaitingFirstStrike(u)) share = 0;
                        else if (x < 0 && u.LastAttack >= 0 && AwaitingFirstStrike(v)) share = 2;
                    }
                    ux = Clamp(ux - a * share, 42, 460);
                    uy = Clamp(uy - b * share, 10, 126);
                    v.PosX = Clamp(v.PosX + a * (2 - share), 42, 460);
                    v.PosY = Clamp(v.PosY + b * (2 - share), 10, 126);
                }
                u.PosX = ux;
                u.PosY = uy;
            }
        }
    }
}
