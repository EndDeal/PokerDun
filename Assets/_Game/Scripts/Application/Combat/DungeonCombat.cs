using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;

namespace PokerDungeon.Application.Combat
{
    public sealed class DungeonCombat
    {
        private DungeonDefinition _definition;
        private readonly CardGenerator _generator;
        private readonly List<HeroEncounter> _heroes = new List<HeroEncounter>();
        private readonly List<CombatEvent> _events = new List<CombatEvent>();
        private readonly List<CardData> _zoneCards = new List<CardData>(DungeonDefinition.CompleteZoneSize);
        private readonly HashSet<string> _excludedCards = new HashSet<string>(StringComparer.Ordinal);
        private DungeonDefinition.ZoneLayout _zone;
        private bool _hasCopiedCards;
        private int _activeCount;

        public DungeonCombat(DungeonDefinition definition, IRandomSource random)
        {
            _definition = definition ?? throw new ArgumentNullException(nameof(definition));
            _generator = new CardGenerator(definition.Cards, random);
            Heroes = _heroes.AsReadOnly();
            Events = _events.AsReadOnly();
            ZoneCards = _zoneCards.AsReadOnly();
            CoreHealth = definition.CoreHealth;
        }

        public IReadOnlyList<HeroEncounter> Heroes { get; }
        public IReadOnlyList<CombatEvent> Events { get; }
        public IReadOnlyList<CardData> ZoneCards { get; }
        public DungeonDefinition Definition => _definition;
        public ZoneSuitCounts ZoneSuits { get; private set; }
        public int RoomIndex { get; private set; } = -1;
        public int ZoneIndex => _zone?.Index ?? -1;
        public int RevealedClovers { get; private set; }
        public int ZoneRevealedClovers { get; private set; }
        public decimal CloverWeightBonus => _definition.SuitEffects.GetCloverWeightBonus(RevealedClovers);
        public int Step { get; private set; }
        public int CoreHealth { get; private set; }
        public long Gold { get; private set; }
        public bool IsChampionRound => _definition.Hero.IsChampion;
        public bool IsGrandChampionRound => _definition.Hero.IsGrandChampion;
        public bool IsDefeated => CoreHealth == 0;
        public bool IsFinished => IsDefeated || (Step > 0 && _activeCount == 0);
        internal bool NeedsNextZone => Step > 0 && (_zone == null || RoomIndex + 1 >= _zone.EndRoom);

        internal void AdvanceWithLayout(DungeonDefinition nextLayout, int coreHealth)
        {
            CoreHealth = coreHealth;
            if (nextLayout != null)
            {
                var floor = (ZoneIndex + 1) * DungeonDefinition.CompleteZoneSize;
                var next = 0;
                while (next < nextLayout.RoomSlots.Count && nextLayout.RoomSlots[next] < floor) next++;
                _definition = nextLayout;
                RoomIndex = next - 1;
            }
            TryAdvance(Step);
        }

        public bool TryAdvance(int expectedStep)
        {
            if (expectedStep != Step || IsFinished) return false;

            _events.Clear();
            if (Step == 0)
            {
                for (var id = 1; id <= _definition.HeroCount; id++)
                {
                    var elite = _definition.Elite != null && id == _definition.HeroCount;
                    _heroes.Add(new HeroEncounter(id, elite ? _definition.Elite : _definition.Hero, elite));
                    _events.Add(new CombatEvent(CombatEventKind.HeroSpawned, heroId: id));
                }
                _activeCount = _heroes.Count;
            }
            else if (RoomIndex + 1 < _definition.Rooms.Count)
            {
                EnterNextRoom();
            }
            else
            {
                AttackCore();
            }

            Step++;
            return true;
        }

        private void EnterNextRoom()
        {
            RoomIndex++;
            var nextZone = _definition.GetZone(RoomIndex);
            if (nextZone != _zone)
            {
                _zone = nextZone;
                _zoneCards.Clear();
                _hasCopiedCards = false;
                _excludedCards.Clear();
                _excludedCards.UnionWith(_zone.ReservedCards);
                ClearEffects();
            }

            var card = GetZoneCard(RoomIndex);
            ZoneSuits = ZoneSuits.WithCard(card.Suit);
            PublishCard(RoomIndex, card);

            foreach (var hero in _heroes)
                if (hero.Outcome == HeroOutcome.Active) hero.RoomIndex = RoomIndex;

            ApplyTicks();
            SettleKills();
            if (_activeCount == 0) return;

            var room = _definition.Rooms[RoomIndex];
            var rules = _definition.SuitEffects;
            var baseDamage = room.EffectiveAttack;
            var spade = rules.GetRoomSpadeMultiplier(card.Suit);
            var roomHits = new List<CombatHit>(_activeCount);
            foreach (var hero in _heroes)
            {
                if (hero.Outcome != HeroOutcome.Active) continue;

                if (room.Effect.Kind == RoomEffectKind.Curse) hero.Curse += room.Effect.Amount;
                roomHits.Add(hero.TakeHit(CombatMath.AttackDamage(baseDamage * hero.Definition.DamageTaken, spade, GetWeakness(hero))));
            }
            _events.Add(new CombatEvent(CombatEventKind.RoomAttacked, roomIndex: RoomIndex, hits: roomHits.AsReadOnly()));
            SettleKills();
            if (_activeCount == 0) return;

            if (room.Effect.Kind == RoomEffectKind.Explosion)
            {
                var explosion = baseDamage * room.Effect.Amount * _activeCount;
                var hits = new List<CombatHit>(_activeCount);
                foreach (var hero in _heroes)
                    if (hero.Outcome == HeroOutcome.Active)
                        hits.Add(hero.TakeHit(CombatMath.AttackDamage(explosion * hero.Definition.DamageTaken, spade, GetWeakness(hero))));
                _events.Add(new CombatEvent(CombatEventKind.Explosion, roomIndex: RoomIndex, hits: hits.AsReadOnly()));
                SettleKills();
                if (_activeCount == 0) return;
            }

            if (room.Effect.Kind == RoomEffectKind.Burn || room.Effect.Kind == RoomEffectKind.Poison)
            {
                foreach (var hero in _heroes)
                {
                    if (hero.Outcome == HeroOutcome.Active)
                        hero.Ticks.Add(new DamageOverTime(room.Effect.Kind,
                            baseDamage * hero.Definition.DamageTaken * room.Effect.Amount, spade));
                }
            }
            if (_zone.IsComplete && RoomIndex + 1 == _zone.EndRoom)
            {
                ResolveZoneAttack();
                SettleKills();
            }
        }

        private decimal GetWeakness(HeroEncounter hero) =>
            _definition.SuitEffects.GetWeaknessMultiplier(ZoneSuits.Hearts) + hero.Curse;

        private void ApplyTicks()
        {
            foreach (var hero in _heroes)
            {
                if (hero.Outcome != HeroOutcome.Active) continue;
                for (var i = 0; i < hero.Ticks.Count && hero.Health > 0;)
                {
                    var tick = hero.Ticks[i];
                    var damage = CombatMath.AttackDamage(tick.Damage, tick.SpadeMultiplier, GetWeakness(hero));
                    var hit = hero.TakeHit(damage);
                    _events.Add(new CombatEvent(CombatEventKind.PeriodicDamage, hero.Id, RoomIndex, amount: damage,
                        effect: tick.Kind, hits: Array.AsReadOnly(new[] { hit })));
                    if (--tick.RemainingTicks == 0) hero.Ticks.RemoveAt(i);
                    else i++;
                }
            }
        }

        private void ResolveZoneAttack()
        {
            var hand = PokerEvaluator.Evaluate(_zoneCards, _hasCopiedCards);
            var hits = new List<CombatHit>(_activeCount);
            foreach (var hero in _heroes)
            {
                if (hero.Outcome == HeroOutcome.Active)
                    hits.Add(hero.TakeHit(_definition.GetZoneDamage(_zone, hand, ZoneSuits, hero.Curse, hero.Definition)));
            }
            _events.Add(new CombatEvent(CombatEventKind.ZoneAttacked, roomIndex: RoomIndex, hand: hand, hits: hits.AsReadOnly()));
        }

        private CardData GetZoneCard(int roomIndex)
        {
            var index = roomIndex - _zone.StartRoom;
            if (index < _zoneCards.Count) return _zoneCards[index];

            var card = DrawZoneCard(_definition.Rooms[roomIndex], _zoneCards, _generator, _excludedCards, ref _hasCopiedCards);
            _zoneCards.Add(card);
            return card;
        }

        internal static CardData DrawZoneCard(RoomDefinition room, IReadOnlyList<CardData> priorCards,
            CardGenerator generator, ISet<string> excludedCards, ref bool hasCopiedCards)
        {
            if (room.Effect.Kind == RoomEffectKind.Clone && priorCards.Count > 0)
            {
                hasCopiedCards = true;
                return priorCards[priorCards.Count - 1];
            }
            if (room.FixedCardId != null) return generator.GenerateFixed(room.FixedCardId);
            if (generator.TryGenerateWeighted(room.Pool, excludedCards, out var card))
            {
                excludedCards.Add(card.CardId);
                return card;
            }
            throw new InvalidOperationException($"Room '{room.Id}' has no available cards in pool '{room.PoolId}'.");
        }

        private void PublishCard(int roomIndex, CardData card, bool rewardOnly = false)
        {
            if (card.Suit == CardSuit.Clubs)
            {
                RevealedClovers++;
                ZoneRevealedClovers++;
            }
            _events.Add(new CombatEvent(CombatEventKind.CardRevealed, roomIndex: roomIndex,
                card: card, rewardOnly: rewardOnly));
        }

        private void SettleKills()
        {
            if (!_heroes.Any(hero => hero.Outcome == HeroOutcome.Active && hero.Health == 0)) return;

            var firstUnvisitedRoom = RoomIndex + 1;
            for (var room = _zone.StartRoom + _zoneCards.Count; room < _zone.EndRoom; room++)
            {
                GetZoneCard(room);
            }
            var diamonds = _zoneCards.Count(card => card.Suit == CardSuit.Diamonds);
            var firstKill = _events.Count;
            foreach (var hero in _heroes)
            {
                if (hero.Outcome != HeroOutcome.Active || hero.Health != 0) continue;
                hero.Outcome = HeroOutcome.Killed;
                _activeCount--;
                _events.Add(new CombatEvent(CombatEventKind.HeroKilled, hero.Id, RoomIndex));
            }
            var endKills = _events.Count;
            // Reward previews never apply combat effects to the surviving wave.
            if (_activeCount == 0)
            {
                for (var room = firstUnvisitedRoom; room < _zone.EndRoom; room++)
                    PublishCard(room, GetZoneCard(room), rewardOnly: true);
            }
            for (var i = firstKill; i < endKills; i++)
            {
                var hero = _heroes[_events[i].HeroId - 1];
                var gold = CombatMath.KillReward(hero.Definition.BaseGold, diamonds,
                    _definition.SuitEffects.DiamondBonus, _definition.GoldMultiplier);
                gold = Math.Min(long.MaxValue - Gold, gold);
                Gold += gold;
                _events.Add(new CombatEvent(CombatEventKind.GoldGranted, hero.Id, RoomIndex, amount: gold));
            }
        }

        private void ClearEffects()
        {
            ZoneSuits = default;
            ZoneRevealedClovers = 0;
            foreach (var hero in _heroes)
            {
                if (hero.Outcome != HeroOutcome.Active) continue;
                hero.Curse = 0;
                hero.Ticks.Clear();
            }
        }

        private void AttackCore()
        {
            ClearEffects();
            foreach (var hero in _heroes)
            {
                if (hero.Outcome != HeroOutcome.Active) continue;
                var damage = (int)Math.Min(int.MaxValue, CombatMath.RoundAmount(hero.Definition.CoreDamage * _definition.CoreDamageFactor));
                CoreHealth = (int)CombatMath.RemainingHealth(CoreHealth, damage);
                hero.Outcome = HeroOutcome.Escaped;
                _activeCount--;
                _events.Add(new CombatEvent(CombatEventKind.CoreHit, hero.Id, amount: damage));
            }
            if (IsDefeated) _events.Add(new CombatEvent(CombatEventKind.Defeated));
        }
    }
}
