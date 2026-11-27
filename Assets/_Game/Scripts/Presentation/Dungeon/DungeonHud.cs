using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Poker;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Dungeon
{
    internal sealed class DungeonHud
    {
        private const float RoomSpacing = 230f;
        private const float FirstRoomX = -490f;
        private const float EntryX = -730f;
        private const float CoreX = 735f;
        private static readonly Color Ink = new Color32(229, 236, 230, 255);
        private static readonly Color Muted = new Color32(151, 176, 167, 255);
        private static readonly Color Gold = new Color32(242, 192, 105, 255);
        private static readonly Color Red = new Color32(229, 122, 110, 255);
        private static readonly Color Panel = new Color32(25, 42, 41, 255);
        private static readonly Color Line = new Color32(49, 76, 67, 255);
        private static readonly Color Paper = new Color32(224, 231, 218, 255);

        private readonly RectTransform _board;
        private readonly GameObject _background;
        private readonly DungeonArt _art;
        private readonly TMP_FontAsset _font;
        private readonly TMP_Text[] _cards;
        private readonly Image[] _roomFrames;
        private readonly TMP_Text _core;
        private readonly TMP_Text _gold;
        private readonly TMP_Text _round;
        private readonly TMP_Text _hero;
        private readonly TMP_Text _status;
        private readonly TMP_Text _roomResult;
        private readonly TMP_Text _zoneResult;
        private readonly TMP_Text _suitSummary;
        private readonly Image _coreHealth;
        private readonly IReadOnlyList<int> _roomSlots;
        private readonly float _roomSpacing;

        public DungeonHud(RectTransform canvas, TMP_FontAsset font, DungeonDefinition definition, DungeonArt art)
        {
            _font = font;
            _art = art;
            _roomSlots = definition.RoomSlots;
            _roomSpacing = definition.SlotCount <= 5 ? RoomSpacing : 1150f / definition.SlotCount;
            _cards = new TMP_Text[definition.SlotCount];
            _roomFrames = new Image[definition.SlotCount];

            var background = Block(canvas, "Background", 0, 0, 0, 0, new Color32(13, 24, 25, 255));
            background.rectTransform.anchorMin = Vector2.zero;
            background.rectTransform.anchorMax = Vector2.one;
            background.rectTransform.SetAsFirstSibling();
            _background = background.gameObject;
            _board = Rect(background.rectTransform, "Dungeon HUD", 0, 0, 1640, 860);

            var title = Label(_board, "PokerDungeon", -430, 367, 740, 76, 64, Ink, TextAlignmentOptions.MidlineLeft);
            title.fontStyle = FontStyles.Bold;
            _gold = Label(_board, "골드 0", 630, 368, 320, 54, 33, Gold, TextAlignmentOptions.MidlineRight);
            _round = Label(_board, "", -545, 281, 510, 45, 26, Muted, TextAlignmentOptions.MidlineLeft);

            Block(_board, "Corridor", 0, -128, 1490, 4, Line);
            Label(_board, "입구", EntryX, -200, 110, 42, 24, Muted);
            var occupied = new HashSet<int>(_roomSlots);
            var effects = new Dictionary<int, PokerDungeon.Domain.Combat.RoomEffectKind>();
            for (var i = 0; i < definition.Rooms.Count; i++)
                effects.Add(_roomSlots[i], definition.Rooms[i].Effect.Kind);
            var width = Mathf.Min(190, _roomSpacing - 8);
            for (var i = 0; i < definition.SlotCount; i++)
            {
                var x = FirstRoomX + i * _roomSpacing;
                _roomFrames[i] = Block(_board, $"Room {i + 1}", x, 70, width, 228, Line);
                var body = Block(_roomFrames[i].rectTransform, "Room panel", 0, 0, width - 4, 224, Panel);
                Label(body.rectTransform, $"방 {i + 1}", 0, 78, width, 48, Mathf.Min(24, width / 3), Muted);
                _cards[i] = Label(body.rectTransform, "·", 0, -42, width, 102, Mathf.Min(54, width / 2.7f), Muted);
                if (effects.TryGetValue(i, out var effect))
                    Icon(body.rectTransform, "Room artwork", art.Room(effect), 0, 26, Mathf.Min(44, width * 0.6f));
                if (!occupied.Contains(i)) Label(body.rectTransform, "빈 슬롯", 0, -78, width, 40, Mathf.Min(20, width / 4), Muted);
                if (definition.SlotCount > 5 && i % DungeonDefinition.CompleteZoneSize == 0)
                {
                    Label(_board, $"구역 {i / DungeonDefinition.CompleteZoneSize + 1}", x, 212,
                        Mathf.Max(width, 100), 34, 22, Muted);
                }
            }

            Block(_board, "Core panel", CoreX, 70, 185, 228, Panel);
            Label(_board, "던전 코어", CoreX, 129, 180, 40, 24, Muted);
            Icon(_board, "Core artwork", art.Core, CoreX, 162, 28);
            _core = Label(_board, "", CoreX, 69, 180, 50, 34, Ink);
            var healthTrack = Block(_board, "Core health track", CoreX, 19, 134, 8, Line);
            _coreHealth = Block(healthTrack.rectTransform, "Core health", 0, 0, 0, 8, Gold);
            _coreHealth.rectTransform.anchorMin = new Vector2(0, 0.5f);
            _coreHealth.rectTransform.anchorMax = new Vector2(1, 0.5f);
            _coreHealth.rectTransform.pivot = new Vector2(0, 0.5f);

            Block(_board, "Combat summary", 0, -304, 1600, 146, Panel);
            _hero = Label(_board, "", -502, -271, 528, 56, 31, Ink, TextAlignmentOptions.MidlineLeft);
            _status = Label(_board, "", 408, -271, 710, 56, 31, Gold, TextAlignmentOptions.MidlineRight);
            _roomResult = Label(_board, "", -421, -328, 690, 50, 26, Muted, TextAlignmentOptions.MidlineLeft);
            _zoneResult = Label(_board, "", 415, -328, 696, 50, 26, Muted, TextAlignmentOptions.MidlineRight);
            _suitSummary = Label(_board, "", 0, -408, 1530, 48, 25, Muted, TextAlignmentOptions.MidlineLeft);
        }

        public float GetPosition(int roomIndex)
        {
            if (roomIndex < 0)
            {
                return EntryX;
            }
            return roomIndex >= _roomSlots.Count ? CoreX : FirstRoomX + _roomSlots[roomIndex] * _roomSpacing;
        }

        public void Destroy()
        {
            _background.SetActive(false);
            Object.Destroy(_background);
        }

        public static float GetHeroLane(int id) => -116 - (id - 1) % 3 * 23;

        public RectTransform AddHero(int id)
        {
            var token = Block(_board, $"Hero {id}", EntryX, GetHeroLane(id), 48, 36, Gold);
            Icon(token.rectTransform, "Hero artwork", _art.Hero, -9, 0, 27);
            Label(token.rectTransform, id.ToString(), 13, 0, 22, 34, 18, new Color32(32, 33, 24, 255));
            return token.rectTransform;
        }

        private static void Icon(RectTransform parent, string name, Sprite sprite, float x, float y, float size)
        {
            var image = Block(parent, name, x, y, size, size, Color.white);
            image.sprite = sprite;
            image.preserveAspect = true;
        }

        public void Show(DungeonCombat combat, DungeonDefinition definition, HeroEncounter focused, long bankedGold,
            int maxCoreHealth, int round, int bestRound)
        {
            ShowIdle(combat.CoreHealth, maxCoreHealth, bankedGold + System.Math.Min(long.MaxValue - bankedGold, combat.Gold),
                round, bestRound);
            _round.text = $"{round}라운드 · 최고 {bestRound}" +
                (definition.Hero.IsChampion ? $" · {definition.Hero.ChampionName}" : "");
            if (focused == null)
            {
                return;
            }

            var name = definition.Hero.IsChampion ? definition.Hero.ChampionName : $"용사 {focused.Id}";
            _hero.text = $"{name}   ·   체력 {focused.Health} / {definition.Hero.Health}";
            _status.text = combat.IsDefeated ? "패배 · 코어 붕괴"
                : combat.IsFinished ? "전투 종료"
                : focused.Outcome == HeroOutcome.Active ? "전투 중" : "다음 용사 접근 중";
            _status.color = combat.IsDefeated ? Red : Gold;
            var suits = definition.SuitEffects;
            var zone = focused.ZoneSuits;
            _suitSummary.text = $"♠ 구역 피해 +{(suits.GetZoneSpadeMultiplier(zone.Spades) - 1) * 100:0.##}%"
                + $"    ♥ 받는 피해 +{(suits.GetWeaknessMultiplier(zone.Hearts) - 1 + focused.Curse) * 100:0.##}%"
                + $"    ♦ 처치 골드 +{suits.DiamondBonus * focused.DiamondCount * 100:0.##}%"
                + $"    ♣ 추가 공격 확률 {suits.GetCloverChance(zone.Clovers) / 100m:0.##}%";
            if (_cards.Length > 5 && focused.ZoneIndex >= 0)
            {
                _hero.text += $"   ·   구역 {focused.ZoneIndex + 1}";
            }
            for (var i = 0; i < _cards.Length; i++)
            {
                _roomFrames[i].color = Line;
                _cards[i].text = "·";
                _cards[i].color = Muted;
            }
            if (focused.RoomIndex >= 0) _roomFrames[_roomSlots[focused.RoomIndex]].color = Gold;
            for (var i = 0; i < focused.Cards.Count; i++)
            {
                var slot = _roomSlots[focused.FirstRoomInZone + i];
                _cards[slot].text = FormatCard(focused.Cards[i]);
                _cards[slot].color = CardColor(focused.Cards[i].Suit);
            }

            _roomResult.text = "";
            _zoneResult.text = "";
            var periodicDamage = 0L;
            foreach (var result in combat.Events)
            {
                if (result.HeroId != focused.Id)
                {
                    continue;
                }
                switch (result.Kind)
                {
                    case CombatEventKind.RoomAttacked:
                        _roomResult.text = $"방 {_roomSlots[result.RoomIndex] + 1} 공격   {result.Amount}";
                        break;
                    case CombatEventKind.ZoneAttacked:
                        _zoneResult.text = $"{HandName(result.Hand.Value)}   ·   구역 공격 {result.Amount}";
                        break;
                    case CombatEventKind.ZoneRetriggered:
                        _zoneResult.text += $"   ·   클로버 추가 {result.Amount}";
                        break;
                    case CombatEventKind.PeriodicDamage:
                        periodicDamage += result.Amount;
                        break;
                    case CombatEventKind.GoldGranted:
                        _status.text += $"   ·   처치 +{result.Amount} 골드";
                        break;
                    case CombatEventKind.CoreHit:
                        _roomResult.text = $"코어 피해   {result.Amount}";
                        break;
                }
            }
            if (periodicDamage > 0) _roomResult.text += $"   ·   지속 피해 {periodicDamage}";
        }

        public void ShowIdle(int coreHealth, int maxCoreHealth, long gold, int round, int bestRound)
        {
            _core.text = $"{coreHealth} / {maxCoreHealth}";
            _coreHealth.rectTransform.anchorMax = new Vector2((float)coreHealth / maxCoreHealth, 0.5f);
            _gold.text = $"골드 {gold:N0}";
            _round.text = $"{round}라운드 · 최고 {bestRound}";
            _status.text = "정비 중";
        }

        private static Color CardColor(CardSuit suit)
            => suit == CardSuit.Diamonds || suit == CardSuit.Hearts ? Red : Paper;

        internal static string FormatCard(CardData card)
        {
            var rank = card.Rank switch
            {
                CardRank.Ace => "A",
                CardRank.Jack => "J",
                CardRank.Queen => "Q",
                CardRank.King => "K",
                _ => ((int)card.Rank).ToString()
            };
            return rank + " " + (card.Suit switch
            {
                CardSuit.Spades => "♠",
                CardSuit.Diamonds => "♦",
                CardSuit.Hearts => "♥",
                _ => "♣"
            });
        }

        internal static string HandName(PokerHand hand) => hand switch
        {
            PokerHand.HighCard => "하이카드",
            PokerHand.OnePair => "원페어",
            PokerHand.TwoPair => "투페어",
            PokerHand.ThreeOfAKind => "트리플",
            PokerHand.Straight => "스트레이트",
            PokerHand.Flush => "플러시",
            PokerHand.FullHouse => "풀하우스",
            PokerHand.FourOfAKind => "포카드",
            PokerHand.StraightFlush => "스트레이트 플러시",
            PokerHand.RoyalFlush => "로열 플러시",
            PokerHand.FiveOfAKind => "파이브카드",
            PokerHand.FlushHouse => "플러시 하우스",
            PokerHand.FlushFive => "플러시 파이브",
            _ => hand.ToString()
        };

        private TMP_Text Label(RectTransform parent, string text, float x, float y, float width, float height, float size,
            Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
            => CreateLabel(parent, _font, text, x, y, width, height, size, color, alignment);

        internal static TMP_Text CreateLabel(RectTransform parent, TMP_FontAsset font, string text,
            float x, float y, float width, float height, float size, Color color, TextAlignmentOptions alignment)
        {
            var label = Rect(parent, text, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        internal static Image Block(RectTransform parent, string name, float x, float y, float width, float height, Color color)
        {
            var image = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static RectTransform Rect(RectTransform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }
    }
}
