using PokerDungeon.Application.Combat;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Poker;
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
        private readonly TMP_FontAsset _font;
        private readonly TMP_Text[] _cards;
        private readonly Image[] _roomFrames;
        private readonly TMP_Text _core;
        private readonly TMP_Text _gold;
        private readonly TMP_Text _hero;
        private readonly TMP_Text _status;
        private readonly TMP_Text _roomResult;
        private readonly TMP_Text _zoneResult;
        private readonly TMP_Text _suitSummary;
        private readonly Image _coreHealth;
        private readonly int _roomCount;

        public DungeonHud(RectTransform canvas, TMP_FontAsset font, int roomCount)
        {
            _font = font;
            _roomCount = roomCount;
            _cards = new TMP_Text[roomCount];
            _roomFrames = new Image[roomCount];

            var background = Block(canvas, "Background", 0, 0, 0, 0, new Color32(13, 24, 25, 255));
            background.rectTransform.anchorMin = Vector2.zero;
            background.rectTransform.anchorMax = Vector2.one;
            _board = Rect(background.rectTransform, "Dungeon HUD", 0, 0, 1640, 860);

            var title = Label(_board, "PokerDungeon", -430, 367, 740, 76, 64, Ink, TextAlignmentOptions.MidlineLeft);
            title.fontStyle = FontStyles.Bold;
            _gold = Label(_board, "골드 0", 630, 368, 320, 54, 33, Gold, TextAlignmentOptions.MidlineRight);

            Block(_board, "Corridor", 0, -128, 1490, 4, Line);
            Label(_board, "입구", EntryX, -200, 110, 42, 24, Muted);
            for (var i = 0; i < roomCount; i++)
            {
                var room = GetPosition(i);
                _roomFrames[i] = Block(_board, $"Room {i + 1}", room, 70, 190, 228, Line);
                var body = Block(_roomFrames[i].rectTransform, "Room panel", 0, 0, 186, 224, Panel);
                Label(body.rectTransform, $"방 {i + 1}", 0, 78, 160, 48, 24, Muted);
                _cards[i] = Label(body.rectTransform, "·", 0, -18, 138, 120, 54, Muted);
            }

            Block(_board, "Core panel", CoreX, 70, 185, 228, Panel);
            Label(_board, "던전 코어", CoreX, 129, 180, 40, 24, Muted);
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
            return roomIndex >= _roomCount ? CoreX : FirstRoomX + roomIndex * RoomSpacing;
        }

        public static float GetHeroLane(int id) => -116 - (id - 1) % 3 * 23;

        public RectTransform AddHero(int id)
        {
            var token = Block(_board, $"Hero {id}", EntryX, GetHeroLane(id), 48, 36, Gold);
            Label(token.rectTransform, id.ToString(), 0, 0, 44, 34, 24, new Color32(32, 33, 24, 255));
            return token.rectTransform;
        }

        public void Show(DungeonCombat combat, DungeonDefinition definition, HeroEncounter focused, long bankedGold, int maxCoreHealth)
        {
            _core.text = $"{combat.CoreHealth} / {maxCoreHealth}";
            _coreHealth.rectTransform.anchorMax = new Vector2((float)combat.CoreHealth / maxCoreHealth, 0.5f);
            _gold.text = $"골드 {bankedGold + System.Math.Min(long.MaxValue - bankedGold, combat.Gold):N0}";
            if (focused == null)
            {
                return;
            }

            _hero.text = $"용사 {focused.Id}   ·   체력 {focused.Health} / {definition.Hero.Health}";
            _status.text = combat.IsDefeated ? "패배 · 코어 붕괴"
                : combat.IsFinished ? "전투 종료"
                : focused.Outcome == HeroOutcome.Active ? "전투 중" : "다음 용사 접근 중";
            _status.color = combat.IsDefeated ? Red : Gold;
            var suits = definition.SuitEffects;
            var zone = focused.ZoneSuits;
            _suitSummary.text = $"♠ 구역 피해 +{(suits.GetZoneSpadeMultiplier(zone.Spades) - 1) * 100:0.##}%"
                + $"    ♥ 받는 피해 +{(suits.GetWeaknessMultiplier(zone.Hearts) - 1) * 100:0.##}%"
                + $"    ♦ 처치 골드 +{suits.DiamondBonus * focused.DiamondCount * 100:0.##}%"
                + $"    ♣ 추가 공격 확률 {suits.GetCloverChance(zone.Clovers) / 100m:0.##}%";
            for (var i = 0; i < _cards.Length; i++)
            {
                var revealed = i < focused.Cards.Count;
                _roomFrames[i].color = i == focused.RoomIndex ? Gold : Line;
                _cards[i].text = revealed ? FormatCard(focused.Cards[i]) : "·";
                _cards[i].color = revealed ? CardColor(focused.Cards[i].Suit) : Muted;
            }

            _roomResult.text = "";
            _zoneResult.text = "";
            foreach (var result in combat.Events)
            {
                if (result.HeroId != focused.Id)
                {
                    continue;
                }
                switch (result.Kind)
                {
                    case CombatEventKind.RoomAttacked:
                        _roomResult.text = $"방 {result.RoomIndex + 1} 공격   {result.Amount}";
                        break;
                    case CombatEventKind.ZoneAttacked:
                        _zoneResult.text = $"{HandName(result.Hand.Value)}   ·   구역 공격 {result.Amount}";
                        break;
                    case CombatEventKind.ZoneRetriggered:
                        _zoneResult.text += $"   ·   클로버 추가 {result.Amount}";
                        break;
                    case CombatEventKind.GoldGranted:
                        _status.text += $"   ·   처치 +{result.Amount} 골드";
                        break;
                    case CombatEventKind.CoreHit:
                        _roomResult.text = $"코어 피해   {result.Amount}";
                        break;
                }
            }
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
