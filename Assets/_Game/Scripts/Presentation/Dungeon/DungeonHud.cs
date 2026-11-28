using System;
using System.Linq;
using PokerDungeon.Application.Combat;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Dungeon
{
    internal sealed class DungeonHud
    {
        internal const float ArenaCenterY = 146;
        internal const float ArenaWidth = 1018;
        internal const float ArenaHeight = 432;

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
        private readonly Func<int, RoomInstance> _getRoom;
        private RoomInstance[] _roomVisuals;
        private readonly RectTransform _arena;
        private readonly Image _roomArtwork;
        private readonly Image _flash;
        private readonly TMP_Text _roomName;
        private readonly TMP_Text _revealedCard;
        private readonly TMP_Text _minimap;
        private readonly TMP_Text _encounterRoom;
        private readonly Dictionary<int, Image> _heroHealth = new Dictionary<int, Image>();
        private readonly Dictionary<int, TMP_Text> _heroHits = new Dictionary<int, TMP_Text>();
        private readonly Dictionary<int, long> _displayedHealth = new Dictionary<int, long>();
        private readonly TMP_Text _core;
        private readonly TMP_Text _gold;
        private readonly TMP_Text _round;
        private readonly TMP_Text _hero;
        private readonly TMP_Text _status;
        private readonly TMP_Text _roomResult;
        private readonly TMP_Text _zoneResult;
        private readonly Image _coreHealth;
        private DungeonDefinition _layout;
        private readonly int _heroCount;
        private readonly string _championName;
        private readonly bool _isGrandChampion;
        private readonly Dictionary<int, long> _maximumHealth = new Dictionary<int, long>();
        private decimal _maxWaveHealth;
        private readonly TMP_Text _impact;
        private readonly TMP_Text _progress;
        private int _visualRoom = -2;
        private decimal _periodicDamage;
        private long _reward;

        public DungeonHud(RectTransform canvas, TMP_FontAsset font, DungeonDefinition definition, DungeonArt art,
            Func<int, RoomInstance> getRoom)
        {
            _font = font;
            _art = art;
            _layout = definition;
            _heroCount = definition.HeroCount;
            _isGrandChampion = definition.Hero.IsGrandChampion;
            if (definition.Hero.IsChampion)
                _championName = _isGrandChampion || definition.Hero.ChampionName == "영웅"
                    ? definition.Hero.ChampionName : $"영웅 · {definition.Hero.ChampionName}";
            _getRoom = getRoom;
            _roomVisuals = Enumerable.Range(0, definition.SlotCount).Select(getRoom).ToArray();

            var background = Block(canvas, "Background", 0, 0, 0, 0, new Color32(13, 24, 25, 255));
            background.rectTransform.anchorMin = Vector2.zero;
            background.rectTransform.anchorMax = Vector2.one;
            background.rectTransform.SetAsFirstSibling();
            _background = background.gameObject;
            _board = Rect(background.rectTransform, "Dungeon HUD", 0, 0, 1920, 1080);

            Block(_board, "Run status bar", 0, 463, 1018, 87, Panel);
            _round = Label(_board, "", -309, 474, 370, 37, 22, Ink, TextAlignmentOptions.MidlineLeft);
            _gold = Label(_board, "골드 0", 61, 474, 298, 42, 25, Gold, TextAlignmentOptions.MidlineLeft);
            _progress = Label(_board, "", 51, 438, 278, 32, 19, Muted, TextAlignmentOptions.MidlineLeft);
            _core = Label(_board, "", 362, 474, 260, 36, 23, Ink);
            var healthTrack = Block(_board, "Core health track", 362, 444, 216, 7, Line);
            _coreHealth = Block(healthTrack.rectTransform, "Core health", 0, 0, 0, 7, Gold);
            _coreHealth.rectTransform.anchorMin = new Vector2(0, 0.5f);
            _coreHealth.rectTransform.anchorMax = new Vector2(1, 0.5f);
            _coreHealth.rectTransform.pivot = new Vector2(0, 0.5f);

            Block(_board, "Map track", 0, 393, 1018, 44, Panel);
            _minimap = Label(_board, "", 0, 393, 975, 36, 21, Muted);
            _minimap.gameObject.name = "Progress Map";
            _arena = Block(_board, "Room Closeup", 0, ArenaCenterY, ArenaWidth, ArenaHeight,
                new Color32(27, 39, 49, 255)).rectTransform;
            Block(_arena, "Upper wall", 0, 69, 1012, 222, new Color32(31, 45, 56, 255));
            for (var column = -4; column <= 4; column++)
                Block(_arena, "Stone pillar", column * 111, 63, 5, 172, new Color32(37, 51, 62, 255));
            Block(_arena, "Floor edge", 0, -73, 1012, 5, Line);
            Block(_arena, "Floor", 0, -113, 1012, 75, new Color32(22, 32, 41, 255));
            Block(_arena, "Room pedestal", -291, -46, 200, 18, new Color32(55, 70, 79, 255));
            _roomArtwork = Block(_arena, "Room artwork", -291, 40, 150, 150, Color.white);
            _roomArtwork.preserveAspect = true;
            _flash = Block(_arena, "Impact flash", 64, 30, 670, 178, Color.clear);
            _roomName = Label(_arena, "", -247, 174, 465, 42, 28, Ink, TextAlignmentOptions.MidlineLeft);
            _encounterRoom = Label(_arena, "", 237, 173, 456, 42, 22, Muted, TextAlignmentOptions.MidlineRight);
            _revealedCard = Label(_arena, "", -287, -86, 208, 55, 33, Gold);
            _revealedCard.gameObject.name = "Room revealed card";

            Block(_arena, "Combat summary", 0, -170, 1012, 73, Panel);
            _hero = Label(_arena, "", -224, -154, 522, 34, 22, Ink, TextAlignmentOptions.MidlineLeft);
            _status = Label(_arena, "", 233, -154, 488, 34, 21, Gold, TextAlignmentOptions.MidlineRight);
            _roomResult = Label(_arena, "", -224, -191, 522, 31, 18, Muted, TextAlignmentOptions.MidlineLeft);
            _zoneResult = Label(_arena, "", 233, -191, 488, 31, 18, Muted, TextAlignmentOptions.MidlineRight);
            _impact = Label(_arena, "", 135, 111, 435, 51, 34, Gold);
            _impact.fontStyle = FontStyles.Bold;
        }

        public void ShowEncounter(int roomIndex)
        {
            if (_visualRoom == roomIndex) return;
            _visualRoom = roomIndex;
            if (roomIndex >= 0 && roomIndex < _layout.RoomSlots.Count)
            {
                var slot = _layout.RoomSlots[roomIndex];
                var definition = _layout.Rooms[roomIndex];
                var room = _roomVisuals[slot];
                ShowRoom(slot, room?.Id.ToString() == definition.Id ? room.Name : "교전 중인 방", definition.Effect.Kind);
            }
            else
            {
                var core = roomIndex >= _layout.RoomSlots.Count;
                _roomName.text = core ? "던전 코어" : "던전 입구";
                _encounterRoom.text = "";
                _revealedCard.text = "";
                _roomArtwork.enabled = core;
                _roomArtwork.sprite = core ? _art.Core : null;
                ShowMap(core ? (_layout.SlotCount - 1) / DungeonDefinition.CompleteZoneSize : 0, core ? 6 : 0);
            }
        }

        public void UseLayout(DungeonDefinition layout)
        {
            if (ReferenceEquals(_layout, layout)) return;
            _layout = layout;
            _roomVisuals = Enumerable.Range(0, layout.SlotCount).Select(_getRoom).ToArray();
            _visualRoom = -2;
        }

        public void PreviewDestination(int slot)
        {
            if (slot >= 0) ShowSlotPreview(slot);
            else ShowEncounter(_layout.RoomSlots.Count);
        }

        public void ShowSlotPreview(int slot)
        {
            var room = _getRoom(slot);
            ShowRoom(slot, room?.Name ?? "빈 슬롯", room?.Effect.Kind);
        }

        private void ShowRoom(int slot, string name, RoomEffectKind? effect)
        {
            var zone = slot / DungeonDefinition.CompleteZoneSize;
            var position = slot % DungeonDefinition.CompleteZoneSize + 1;
            _roomName.text = name;
            _encounterRoom.text = $"{zone + 1}구역 · 방 {position}";
            _roomArtwork.enabled = effect.HasValue;
            _roomArtwork.sprite = effect.HasValue ? _art.Room(effect.Value) : null;
            _revealedCard.text = "";
            ShowMap(zone, position);
        }

        private void ShowMap(int zone, int node)
        {
            var labels = new[] { "입구", "방1", "방2", "방3", "방4", "방5", "코어" };
            labels[node] = $"<color=#F2C069>● {labels[node]}</color>";
            _minimap.text = $"{zone + 1}구역    {string.Join("  —  ", labels)}";
        }

        public void Destroy()
        {
            _background.SetActive(false);
            UnityEngine.Object.Destroy(_background);
        }

        public Vector2 GetHeroPosition(int id, int roomIndex)
        {
            var columns = Mathf.Min(6, _heroCount);
            var row = (id - 1) / columns;
            var rowSize = Mathf.Min(columns, _heroCount - row * columns);
            var column = (id - 1) % columns - (rowSize - 1) * 0.5f;
            var x = roomIndex < 0 ? 314 : 142;
            return new Vector2(x + column * 55, 11 - row * 38);
        }

        public RectTransform AddHero(HeroEncounter hero, bool showCurrentHealth = false)
        {
            var id = hero.Id;
            var position = GetHeroPosition(id, -1);
            var width = _isGrandChampion ? 86 : 49;
            var height = _isGrandChampion ? 76 : 42;
            var token = Block(_arena, $"Hero {id}", position.x, position.y, width, height,
                _isGrandChampion ? new Color32(100, 76, 47, 255) : hero.IsElite ? Red : Line);
            Icon(token.rectTransform, "Hero artwork", _art.Hero, 0, 4, _isGrandChampion ? 58 : hero.IsElite ? 34 : 29);
            var track = Block(token.rectTransform, "Hero health track", 0, -height / 2f + 6, width - 8, 5, Panel);
            var bar = Block(track.rectTransform, "Hero health", 0, 0, 0, 4, Gold);
            bar.rectTransform.anchorMin = new Vector2(0, 0.5f);
            bar.rectTransform.anchorMax = new Vector2(showCurrentHealth ? (float)hero.Health / hero.MaxHealth : 1, 0.5f);
            bar.rectTransform.pivot = new Vector2(0, 0.5f);
            _heroHealth.Add(id, bar);
            var hitLabel = Label(token.rectTransform, "", 0, height / 2f + 12, 120, 30, 22, Red);
            hitLabel.fontStyle = FontStyles.Bold;
            hitLabel.overflowMode = TextOverflowModes.Overflow;
            _heroHits.Add(id, hitLabel);
            if (hero.IsElite)
                Label(token.rectTransform, "정예", 0, -height / 2f - 10, 51, 18, 15, Red);
            _displayedHealth.Add(id, showCurrentHealth ? hero.Health : hero.MaxHealth);
            _maximumHealth.Add(id, hero.MaxHealth);
            _maxWaveHealth += hero.MaxHealth;
            return token.rectTransform;
        }

        private static void Icon(RectTransform parent, string name, Sprite sprite, float x, float y, float size)
        {
            var image = Block(parent, name, x, y, size, size, Color.white);
            image.sprite = sprite;
            image.preserveAspect = true;
        }

        public void BeginStep()
        {
            _impact.text = "";
            _roomResult.text = "";
            _zoneResult.text = "";
            _periodicDamage = 0;
            _reward = 0;
            foreach (var hit in _heroHits.Values) hit.text = "";
        }

        public void Reveal(CombatEvent item)
        {
            if (item.RewardOnly) return;
            ShowEncounter(item.RoomIndex);
            _revealedCard.text = FormatCard(item.Card);
            _status.text = $"방 {_layout.RoomSlots[item.RoomIndex] % 5 + 1} · 카드 공개";
        }

        public void ShowProfile(long stones) => _progress.text = $"초월석 {CombatMath.FormatCompact(stones)}";

        public void ShowHit(CombatEvent item)
        {
            foreach (var hit in item.Hits)
            {
                _heroHealth[hit.HeroId].rectTransform.anchorMax = new Vector2((float)hit.Health / _maximumHealth[hit.HeroId], 0.5f);
                var label = _heroHits[hit.HeroId];
                label.text = $"−{CombatMath.FormatCompact(hit.Damage)}";
                label.color = item.Kind == CombatEventKind.ZoneAttacked ? Paper : item.Kind == CombatEventKind.Explosion ? Gold : Red;
                var parentHeight = ((RectTransform)label.transform.parent).rect.height;
                label.rectTransform.anchoredPosition = new Vector2(0, parentHeight / 2f + 12);
                _displayedHealth[hit.HeroId] = hit.Health;
            }
            ShowHeroHealth(_displayedHealth.Values.Count(health => health > 0), _displayedHealth.Values.Sum(health => (decimal)health));
            switch (item.Kind)
            {
                case CombatEventKind.RoomAttacked:
                    _roomResult.text = $"광역 피해 {CombatMath.FormatCompact(item.Hits.Sum(hit => (decimal)hit.Damage))} · {item.Hits.Count}명";
                    _status.text = $"방 {_layout.RoomSlots[item.RoomIndex] % 5 + 1} · 광역 타격";
                    _impact.text = "광역 타격";
                    break;
                case CombatEventKind.Explosion:
                    _roomResult.text += $"   폭발 {CombatMath.FormatCompact(item.Hits.Sum(hit => (decimal)hit.Damage))}";
                    _status.text = $"폭발 · 생존 {item.Hits.Count}명";
                    _impact.text = "연쇄 폭발";
                    break;
                case CombatEventKind.ZoneAttacked:
                    _zoneResult.text = $"{HandName(item.Hand.Value)} · 구역 피해 {CombatMath.FormatCompact(item.Amount)} · {item.Hits.Count}명";
                    _status.text = "구역 족보 공격";
                    _impact.text = HandName(item.Hand.Value);
                    break;
                case CombatEventKind.PeriodicDamage:
                    _periodicDamage += item.Amount;
                    break;
            }
        }

        public void AnimateImpact(CombatEventKind kind, float strength)
        {
            var flash = kind == CombatEventKind.ZoneAttacked ? Paper : kind == CombatEventKind.Explosion ? Gold : Red;
            _flash.color = new Color(flash.r, flash.g, flash.b, strength * 0.20f);
            _impact.rectTransform.anchoredPosition = new Vector2(135, 111 + 10 * (1 - strength));
            _impact.color = new Color(flash.r, flash.g, flash.b, strength);
            foreach (var label in _heroHits.Values)
            {
                if (string.IsNullOrEmpty(label.text)) continue;
                var parentHeight = ((RectTransform)label.transform.parent).rect.height;
                label.rectTransform.anchoredPosition = new Vector2(0, parentHeight / 2f + 12 + 12 * (1 - strength));
                label.color = new Color(flash.r, flash.g, flash.b, Mathf.Clamp01(strength * 1.4f));
            }
        }

        public void RecordReward(long gold, long total)
        {
            _reward += gold;
            _gold.text = $"골드 {CombatMath.FormatCompact(total)}";
            _status.text = $"처치 +{CombatMath.FormatCompact(_reward)} 골드";
        }

        public void Show(DungeonCombat combat, long gold, int coreHealth,
            int maxCoreHealth, int round, int bestRound)
        {
            ShowIdle(coreHealth, maxCoreHealth, gold,
                round, bestRound);
            _round.text = $"{round}라운드 · 최고 {bestRound}" +
                (_championName != null ? $" · {_championName}" : "");
            var active = 0;
            var health = 0m;
            var coreDamage = 0L;
            foreach (var hero in combat.Heroes)
            {
                if (hero.Outcome != HeroOutcome.Active) continue;
                active++;
                health += hero.Health;
            }
            foreach (var result in combat.Events)
                if (result.Kind == CombatEventKind.CoreHit) coreDamage += result.Amount;
            ShowHeroHealth(active, health);
            _status.text = coreHealth == 0 ? "패배 · 코어 붕괴"
                : coreDamage > 0 ? "코어 도달" : combat.IsFinished ? "전투 종료" : "전투 중";
            if (_reward > 0) _status.text += $"   ·   처치 +{CombatMath.FormatCompact(_reward)} 골드";
            _status.color = coreHealth == 0 ? Red : Gold;
            if (coreDamage > 0) _roomResult.text = $"코어 피해 {CombatMath.FormatCompact(coreDamage)}";
            if (_periodicDamage > 0) _roomResult.text += $"   ·   지속 피해 {CombatMath.FormatCompact(_periodicDamage)}";
        }

        private void ShowHeroHealth(int active, decimal health)
        {
            var name = _championName ?? $"병사 무리 {active}/{_heroCount}";
            _hero.text = $"{name}   ·   체력 {CombatMath.FormatCompact(health)} / {CombatMath.FormatCompact(_maxWaveHealth)}";
        }

        public void ShowIdle(int coreHealth, int maxCoreHealth, long gold, int round, int bestRound)
        {
            ShowResources(coreHealth, maxCoreHealth, gold);
            _round.text = $"{round}라운드 · 최고 {bestRound}";
            _status.text = "정비 중";
        }

        public void ShowResources(int coreHealth, int maxCoreHealth, long gold)
        {
            _core.text = $"코어 {coreHealth} / {maxCoreHealth}";
            _coreHealth.rectTransform.anchorMax = new Vector2((float)coreHealth / maxCoreHealth, 0.5f);
            _gold.text = $"골드 {CombatMath.FormatCompact(gold)}";
        }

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
