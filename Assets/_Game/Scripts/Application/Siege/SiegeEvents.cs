using System;
using System.Linq;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        // Only new campaigns opt in. Older saved games keep their original markets and draw timing.
        public bool Adventures { get; private set; }
        private int[] _eventIds, _eventWaves, _eventDecisions;
        private int _resolvedEvents;
        private int _bonusEnemyWave, _hatchWave, _shopWave, _shopPercent;
        private int _healTaxUntil, _healLockUntil, _sealUntil, _curseUntil, _coinWave, _coinPercent;
        public bool SpecialsBlocked => Wave <= _sealUntil;
        public bool HealingLocked => Wave <= _healLockUntil;
        public int HatchWave => _hatchWave;
        public bool EggHatched { get; private set; }
        public bool HealingTaxed => Wave <= _healTaxUntil;
        public int MerchantModifier => Wave == _shopWave ? _shopPercent : 0;
        public int NextMerchantWave => _shopWave > Wave && _shopPercent != 0 ? _shopWave : 0;
        public int NextMerchantModifier => NextMerchantWave > 0 ? _shopPercent : 0;
        public int HealTaxRounds => RoundsLeft(_healTaxUntil);
        public int HealLockRounds => RoundsLeft(_healLockUntil);
        public int SpecialSealRounds => RoundsLeft(_sealUntil);
        public int AttackEffectRounds => Wave == _coinWave ? 1 : RoundsLeft(_curseUntil);
        public bool ExtraKnightThisRound => Wave == _bonusEnemyWave;
        private int RoundsLeft(int until) => Math.Max(0, Math.Min(_balance.Layouts.Length, until) - Wave + 1);
        public int EventAttackPercent => (Wave == _coinWave ? _coinPercent : 100)
            * (Wave <= _curseUntil ? 100 - _balance.EventCursePercent : 100) / 100;

        public SiegeRun EnableAdventures()
        {
            if (!Adventures && Phase == "offer" && Wave == 1) PlanEncounters();
            return this;
        }

        private void PlanEncounters()
        {
            Adventures = true;
            _eventDecisions = new int[5];
            if (IsPractice)
            {
                _eventWaves = new[] { 1 };
                _eventIds = new[] { 2 };
                return;
            }
            var r = new SiegeRandom(unchecked(_seed ^ 0x4D41504C));
            r.Next();
            r.Next();
            // Separate substreams from cards, combat, inventory and rerolls. No event at the market.
            _eventIds = r.Shuffle(Enumerable.Range(0, 22).ToArray()).Take(5).ToArray();
            _eventWaves = new int[5];
            for (int i = 0; i < 5; i++)
            {
                int turn = r.Pick(i == 0 ? 7 : 8) + (i == 0 ? 2 : 1);
                _eventWaves[i] = 10 * i + turn + (turn >= 5 ? 1 : 0);
                // A late egg must have time to hatch.
                if (_eventIds[i] == 6 && _eventWaves[i] + _balance.HatchDelay > _balance.Layouts.Length)
                    (_eventIds[0], _eventIds[i]) = (_eventIds[i], _eventIds[0]);
            }
        }

        public int EventWave(int index) => Adventures && (uint)index < _eventWaves.Length ? _eventWaves[index] : -1;
        public int PendingEvent => Adventures && Phase == "draw" && EventWave(_resolvedEvents) == Wave
            ? _eventIds[_resolvedEvents] : -1;
        public bool HasPendingEvent => PendingEvent >= 0;
        public string EventResult { get; private set; }
        public string EventRewardUnit { get; private set; }
        public int EventRewardRelic { get; private set; } = -1;
        public bool EventPositive { get; private set; }

        private SiegeRandom EncounterRoll(int wave, int id)
        {
            var r = new SiegeRandom(unchecked(_seed ^ wave * 296041 ^ id * 73856093 ^ 0x57495348));
            r.Next();
            r.Next();
            return r;
        }

        private SiegeUnit FallenAlly => _participants.LastOrDefault(u => u.Hp <= 0);
        private int PotionToBrew => Array.FindIndex(_potions, p => p != SiegePotion.None && !IsSpecial(p));
        private bool BagFull => Array.IndexOf(_potions, SiegePotion.None) < 0;

        public int EventRelic(int choice)
        {
            if (PendingEvent != 1 || (uint)choice >= 3) return -1;
            return DrawEventRelic(1, choice);
        }

        private int DrawEventRelic(int id, int index)
        {
            var pool = _eligibleRelics.Where(k => k != 9 && CanAcquire(k)).ToArray();
            if (id == 16)
            {
                var upper = pool.Where(k => SiegeBalance.RelicGrade(k) >= 3).ToArray();
                if (upper.Length > 0) pool = upper;
            }
            return index < pool.Length ? EncounterRoll(Wave, 100 + id).Shuffle(pool)[index] : -1;
        }

        public SiegePotion EventCard(int choice)
        {
            if (PendingEvent != 2 || (uint)choice >= (IsPractice ? 1 : 3) || BagFull) return SiegePotion.None;
            if (IsPractice) return SiegePotion.Stone;
            var pool = new[] { SiegePotion.Glove, SiegePotion.Copy, SiegePotion.Redraw, SiegePotion.RedInk,
                SiegePotion.BlackInk, SiegePotion.Stone, SiegePotion.Oracle };
            return EncounterRoll(Wave, 102).Shuffle(pool)[choice];
        }

        private static int OfferCount(int id) => id switch
        {
            -1 => 0, 1 or 2 or 20 => 4, 0 or 10 => 3, _ => 2
        };

        public int EventChoices => !HasPendingEvent ? 0 : IsPractice ? 1 :
            PendingEvent == 2 && BagFull ? 2 : OfferCount(PendingEvent);

        public bool CanResolveEvent(int choice)
        {
            if ((uint)choice >= EventChoices) return false;
            if (choice > 0) return true;
            return PendingEvent switch
            {
                0 => _units.Any(u => u.Ally && u.Hp > 0 && u.Hp < u.MaxHp),
                13 or 16 => Mana >= _balance.GambleCost,
                17 => PotionToBrew >= 0,
                _ => true
            };
        }

        private bool WinsEncounter(int id, int wave) => IsPractice || EncounterRoll(wave, id).Pick(2) == 0;

        private void EventMana(int amount)
        {
            Mana += amount;
            EventResult = $"마력 +{amount}";
        }

        private void EventRelicReward(int id, int choice = 0)
        {
            int relic = DrawEventRelic(id, choice);
            if (relic < 0) { EventMana(_balance.FeastMana); return; }
            _relics.Add(relic);
            EventRewardRelic = relic;
            EventResult = "유물 획득!";
        }

        private void EventAlly(string key)
        {
            Spawn(key);
            _retained++;
            Deploy();
            EventRewardUnit = key;
        }

        private void ReturnFallen()
        {
            var ally = FallenAlly;
            if (ally == null) { EventMana(_balance.FeastMana); return; }
            // Keep the same fighter ID and counters, including after a save where the dead have no stats.
            ally.MaxHp = ally.Hp = 0;
            ApplyLevel(ally);
            ally.Retain();
            _units.Add(ally);
            _units.Sort((x, y) => x.Id.CompareTo(y.Id));
            _retained++;
            Deploy();
            EventRewardUnit = ally.Key;
            EventResult = "아군 부활!";
        }

        private void ExtraEnemy()
        {
            int i = Layout(Wave).Length;
            var enemy = Spawn("knight");
            enemy.PosX = 324 + (i / 3) * 37 + (i % 3 == 1 ? 0 : 7);
            enemy.PosY = 24 + 42 * (i % 3);
            _bonusEnemyWave = Wave;
            EventResult = "이번 전투 왕국 검사 +1";
        }

        private void StartEncounterWave()
        {
            EventRewardUnit = null;
            EventRewardRelic = -1;
            EventResult = null;
            EggHatched = _hatchWave == Wave;
            if (!EggHatched) return;
            EventAlly("s7");
            _hatchWave = 0;
        }

        private void SetMarketModifier(int sign, int wave)
        {
            int market = (wave / 5 + 1) * 5;
            if (market != _shopWave) _shopPercent = 0;
            _shopWave = market;
            _shopPercent += sign * _balance.EventShopPercent;
        }

        // A resolved encounter never re-applies its grant during a battle rewind or checkpoint load.
        public bool ResolveEvent(int choice)
        {
            if (!CanResolveEvent(choice)) return false;
            int id = PendingEvent;
            string option = Veterans ? EventChoiceTitle(choice) : null;
            var r = EncounterRoll(Wave, id);
            int until = Wave + _balance.EventDuration - 1;
            int shop = _balance.EventShopPercent;
            EventPositive = id < 7;
            EventRewardUnit = null;
            EventRewardRelic = -1;
            bool pass = !IsPractice && choice == EventChoices - 1;
            if (pass) { EventPositive = false; EventResult = "지나감"; }
            else if (id < 7 && !WinsEncounter(id, Wave))
            {
                EventPositive = false;
                EventResult = "꽝!";
            }
            else if (id >= 7 && id <= 12 && WinsEncounter(id, Wave))
            {
                EventPositive = true;
                EventMana(id == 8 ? _balance.PlagueToll : _balance.EventToll);
            }
            else switch (id)
            {
                case 0:
                    if (choice == 1) EventMana(_balance.FeastMana);
                    else
                    {
                        TeamHeal(_balance.FeastHealPercent / 100.0, -1);
                        EventResult = $"아군 전체 최대 체력의 {_balance.FeastHealPercent}% 회복";
                    }
                    break;
                case 1: EventRelicReward(id, choice); break;
                case 2:
                    if (BagFull) EventMana(_balance.FeastMana);
                    else
                    {
                        var card = EventCard(choice);
                        _potions[Array.IndexOf(_potions, SiegePotion.None)] = card;
                        EventResult = "특수 카드 획득 · 다섯 장 공개 후 사용";
                    }
                    break;
                case 3: ReturnFallen(); break;
                case 4:
                    SetMarketModifier(-1, Wave);
                    EventResult = $"다음 상점 전 상품 {shop}% 할인";
                    break;
                case 5:
                    r.Next(); // Roll the clan independently of the coin that awarded it.
                    int clan = r.Pick(4);
                    Levels[clan]++;
                    foreach (var ally in _units) if (ally.Clan == clan) ApplyLevel(ally);
                    EventResult = $"{ClanLabel(clan)} 강화   Lv. {Levels[clan]}";
                    break;
                case 6:
                    _hatchWave = Wave + _balance.HatchDelay;
                    EventResult = $"{_hatchWave}라운드에 용이 깨어나요.";
                    break;
                case 7: ExtraEnemy(); break;
                case 8:
                    foreach (var u in _units)
                        if (u.Ally) u.Hp = Math.Max(1, u.Hp - (int)Math.Ceiling(u.MaxHp * _balance.PlaguePercent / 100.0));
                    EventResult = $"아군 최대 체력의 {_balance.PlaguePercent}% 손실 · 최소 체력 1";
                    break;
                case 9:
                    _healTaxUntil = until;
                    EventResult = $"{until}라운드까지 전체 회복 비용 +{_balance.EventHealTax}마력";
                    break;
                case 10:
                    if (choice == 0) { _curseUntil = until; EventResult = $"{until}라운드까지 아군 공격력 −{_balance.EventCursePercent}%"; }
                    else { _healLockUntil = until; EventResult = $"{until}라운드까지 정비 중 전체 회복 불가"; }
                    break;
                case 11:
                    SetMarketModifier(1, Wave);
                    EventResult = $"다음 상점 전 상품 {shop}% 할증";
                    break;
                case 12:
                    _sealUntil = until;
                    EventResult = $"{until}라운드까지 특수 카드 사용 불가";
                    break;
                default: TryFortune(id, choice, r); break;
            }
            if (Veterans) _visits.Add(new SiegeVisit(id, Wave, choice, pass, EventPositive,
                EncounterTitles[id], option, EventResult));
            _eventDecisions[_resolvedEvents++] = pass ? byte.MaxValue : choice;
            return true;
        }
    }
}
