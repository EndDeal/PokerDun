using System;
using System.Collections.Generic;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;

namespace PokerDungeon.Application.Combat
{
    public sealed class DungeonCombat
    {
        private readonly DungeonDefinition _definition;
        private readonly Func<int, IRandomSource> _createRandom;
        private readonly Func<int, IRandomSource> _createCloverRandom;
        private readonly List<HeroEncounter> _heroes = new List<HeroEncounter>();
        private readonly List<CombatEvent> _events = new List<CombatEvent>();
        private int _activeCount;

        public DungeonCombat(DungeonDefinition definition, Func<int, IRandomSource> createRandom,
            Func<int, IRandomSource> createCloverRandom = null)
        {
            _definition = definition ?? throw new ArgumentNullException(nameof(definition));
            _createRandom = createRandom ?? throw new ArgumentNullException(nameof(createRandom));
            if (definition.SuitEffects.CloverChanceBasisPoints > 0 && createCloverRandom == null)
            {
                throw new ArgumentNullException(nameof(createCloverRandom));
            }
            _createCloverRandom = createCloverRandom;
            Heroes = _heroes.AsReadOnly();
            Events = _events.AsReadOnly();
            CoreHealth = definition.CoreHealth;
        }

        public IReadOnlyList<HeroEncounter> Heroes { get; }
        public IReadOnlyList<CombatEvent> Events { get; }
        public int Step { get; private set; }
        public int CoreHealth { get; private set; }
        public long Gold { get; private set; }
        public bool IsChampionRound => _definition.Hero.IsChampion;
        public bool IsDefeated => CoreHealth == 0;
        public bool IsFinished => IsDefeated || (_heroes.Count == _definition.HeroCount && _activeCount == 0);

        public bool TryAdvance(int expectedStep)
        {
            if (expectedStep != Step || IsFinished)
            {
                return false;
            }

            _events.Clear();
            foreach (var hero in _heroes)
            {
                if (hero.Outcome != HeroOutcome.Active)
                {
                    continue;
                }

                if (hero.RoomIndex + 1 == _definition.Rooms.Count)
                {
                    AttackCore(hero);
                    if (IsDefeated)
                    {
                        break;
                    }
                }
                else
                {
                    EnterNextRoom(hero);
                }
            }

            if (!IsDefeated && _heroes.Count < _definition.HeroCount && Step % _definition.SpawnInterval == 0)
            {
                SpawnHero();
            }

            Step++;
            return true;
        }

        private void SpawnHero()
        {
            var heroId = _heroes.Count + 1;
            var cloverRandom = _createCloverRandom?.Invoke(heroId);
            if (_definition.SuitEffects.CloverChanceBasisPoints > 0 && cloverRandom == null)
            {
                throw new InvalidOperationException($"Missing clover random source for hero {heroId}.");
            }
            _heroes.Add(new HeroEncounter(heroId, _definition.Hero.Health,
                new CardGenerator(_definition.Cards, _createRandom(heroId)), cloverRandom));
            _activeCount++;
            _events.Add(new CombatEvent(CombatEventKind.HeroSpawned, heroId));
        }

        private void EnterNextRoom(HeroEncounter hero)
        {
            var roomIndex = hero.RoomIndex + 1;
            var zone = _definition.GetZone(roomIndex);
            if (hero.ZoneIndex != zone.Index)
            {
                hero.EnterZone(zone);
            }
            var card = RevealCard(hero, roomIndex);
            hero.RoomIndex = roomIndex;
            var rules = _definition.SuitEffects;
            var room = _definition.Rooms[roomIndex];
            var baseDamage = room.EffectiveAttack * _definition.Hero.DamageTaken;
            var spade = rules.GetRoomSpadeMultiplier(card.Suit);
            if (room.Effect.Kind == RoomEffectKind.Curse) hero.Curse += room.Effect.Amount;
            var weakness = rules.GetWeaknessMultiplier(hero.ZoneSuits.Hearts) + hero.Curse;
            var damage = CombatMath.AttackDamage(baseDamage, spade, weakness);
            hero.Health = CombatMath.RemainingHealth(hero.Health, damage);
            _events.Add(new CombatEvent(CombatEventKind.RoomAttacked, hero.Id, roomIndex, amount: damage));
            if (hero.Health == 0)
            {
                SettleKill(hero);
                return;
            }

            ApplyTicks(hero, weakness);
            if (hero.Health == 0)
            {
                SettleKill(hero);
                return;
            }
            if (room.Effect.Kind == RoomEffectKind.Burn || room.Effect.Kind == RoomEffectKind.Poison)
            {
                hero.Ticks.Add(new DamageOverTime(room.Effect.Kind, baseDamage * room.Effect.Amount, spade));
            }

            if (hero.Cards.Count == DungeonDefinition.CompleteZoneSize)
            {
                ResolveZoneAttack(hero);
            }
        }

        private void ApplyTicks(HeroEncounter hero, decimal weakness)
        {
            for (var i = 0; i < hero.Ticks.Count && hero.Health > 0;)
            {
                var tick = hero.Ticks[i];
                var damage = CombatMath.AttackDamage(tick.Damage, tick.SpadeMultiplier, weakness);
                hero.Health = CombatMath.RemainingHealth(hero.Health, damage);
                _events.Add(new CombatEvent(CombatEventKind.PeriodicDamage, hero.Id, hero.RoomIndex, amount: damage, effect: tick.Kind));
                if (--tick.RemainingTicks == 0) hero.Ticks.RemoveAt(i);
                else i++;
            }
        }

        private void ResolveZoneAttack(HeroEncounter hero)
        {
            var hand = PokerEvaluator.Evaluate(hero.Cards, hero.HasCopiedCards);
            var rules = _definition.SuitEffects;
            var damage = CombatMath.AttackDamage(_definition.GetZone(hero.RoomIndex).HandDamage[(int)hand] * _definition.Hero.DamageTaken,
                rules.GetZoneSpadeMultiplier(hero.ZoneSuits.Spades), rules.GetWeaknessMultiplier(hero.ZoneSuits.Hearts) + hero.Curse);
            hero.Health = CombatMath.RemainingHealth(hero.Health, damage);
            _events.Add(new CombatEvent(CombatEventKind.ZoneAttacked, hero.Id, hero.RoomIndex, amount: damage, hand: hand));

            if (hero.Health > 0 && rules.RollClover(hero.ZoneSuits.Clovers, hero.CloverRandom))
            {
                hero.Health = CombatMath.RemainingHealth(hero.Health, damage);
                _events.Add(new CombatEvent(CombatEventKind.ZoneRetriggered, hero.Id, hero.RoomIndex, amount: damage, hand: hand));
            }
            if (hero.Health == 0)
            {
                SettleKill(hero);
            }
        }

        private CardData RevealCard(HeroEncounter hero, int roomIndex, bool rewardOnly = false)
        {
            var room = _definition.Rooms[roomIndex];
            CardData card;
            if (room.Effect.Kind == RoomEffectKind.Clone && hero.Cards.Count > 0)
            {
                card = hero.Cards[hero.Cards.Count - 1];
                hero.HasCopiedCards = true;
            }
            else if (room.FixedCardId != null)
            {
                card = hero.Generator.GenerateFixed(room.FixedCardId);
            }
            else if (hero.Generator.TryGenerateWeighted(room.Pool, hero.ExcludedCards, out card))
            {
                hero.ExcludedCards.Add(card.CardId);
            }
            else
            {
                throw new InvalidOperationException($"Room '{room.Id}' has no available cards in pool '{room.PoolId}'.");
            }

            hero.Reveal(card, rewardOnly);
            _events.Add(new CombatEvent(CombatEventKind.CardRevealed, hero.Id, roomIndex, card));
            return card;
        }

        private void SettleKill(HeroEncounter hero)
        {
            hero.Outcome = HeroOutcome.Killed;
            _activeCount--;
            _events.Add(new CombatEvent(CombatEventKind.HeroKilled, hero.Id, hero.RoomIndex));

            // Completing the hand for its gold bonus does not move the hero or trigger attacks.
            var zone = _definition.GetZone(hero.RoomIndex);
            for (var roomIndex = zone.StartRoom + hero.Cards.Count; roomIndex < zone.EndRoom; roomIndex++)
            {
                RevealCard(hero, roomIndex, rewardOnly: true);
            }

            var gold = CombatMath.KillReward(_definition.Hero.BaseGold, hero.DiamondCount,
                _definition.SuitEffects.DiamondBonus, _definition.GoldMultiplier);
            Gold += gold;
            _events.Add(new CombatEvent(CombatEventKind.GoldGranted, hero.Id, amount: gold));
        }

        private void AttackCore(HeroEncounter hero)
        {
            hero.ZoneSuits = default;
            hero.Curse = 0;
            hero.Ticks.Clear();
            var damage = CombatMath.RoundAmount(_definition.Hero.CoreDamage * _definition.CoreDamageFactor);
            CoreHealth = CombatMath.RemainingHealth(CoreHealth, damage);
            hero.Outcome = HeroOutcome.Escaped;
            _activeCount--;
            _events.Add(new CombatEvent(CombatEventKind.CoreHit, hero.Id, amount: damage));
            if (IsDefeated)
            {
                _events.Add(new CombatEvent(CombatEventKind.Defeated, hero.Id));
            }
        }
    }
}
