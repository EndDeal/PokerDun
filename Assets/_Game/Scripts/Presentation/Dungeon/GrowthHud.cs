using System;
using System.Linq;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Poker;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Dungeon
{
    internal sealed class GrowthHud
    {
        private const int InventoryPageSize = 5;
        private static readonly Color Ink = new Color32(229, 236, 230, 255);
        private static readonly Color Muted = new Color32(163, 185, 176, 255);
        private static readonly Color Gold = new Color32(242, 192, 105, 255);
        private static readonly Color Panel = new Color32(28, 47, 46, 255);
        private static readonly Color ActionFill = new Color32(42, 64, 60, 255);
        private static readonly Color Selected = new Color32(66, 80, 62, 255);

        private readonly RectTransform _root;
        private readonly TMP_FontAsset _font;
        private readonly DungeonRun _run;
        private readonly CardCatalog _cards;
        private readonly Action _beginFight;
        private RectTransform _board;
        private int _selectedRoom = 1;
        private int _selectedSlot;
        private int _inventoryPage;
        private PokerHand _hand;
        private string _feedback = "";

        public GrowthHud(RectTransform canvas, TMP_FontAsset font, DungeonRun run, CardCatalog cards, Action beginFight)
        {
            _font = font;
            _run = run;
            _cards = cards;
            _beginFight = beginFight;
            var background = DungeonHud.Block(canvas, "Growth Screen", 0, 0, 0, 0, new Color32(13, 24, 25, 255));
            background.raycastTarget = true;
            _root = background.rectTransform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            Close();
        }

        public void Open()
        {
            _root.gameObject.SetActive(true);
            Render();
        }

        public void Close() => _root.gameObject.SetActive(false);

        private void Render()
        {
            if (_board != null)
            {
                _board.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_board.gameObject);
            }
            _board = DungeonHud.Rect(_root, "Management Board", 0, 0, 1640, 860);
            Label("던전 정비", -510, 364, 540, 74, 54, Ink, true);
            Label($"골드 {_run.Gold:N0}    코어 {_run.CoreHealth}/{_run.MaxCoreHealth}", 158, 362, 360, 55, 28, Gold);
            Button("Close Management", "닫기", 471, 362, 145, 50, Close);
            Button("Start Battle", "다음 전투", 682, 362, 225, 50, _beginFight, highlight: true);

            RenderShop();
            RenderRooms();
            RenderRoomActions();
            RenderHand();
            Label(_feedback, -292, -346, 1000, 58, 25, Gold, true);
        }

        private void RenderShop()
        {
            Label("방 상점", -610, 276, 340, 48, 32, Ink, true);
            Button("Shop Refresh", $"상점 리롤  {_run.Rules.ShopRefreshPrice:N0} 골드", 100, 276, 224, 50,
                () => Apply(_run.TryRefreshShop(), "상점 진열을 갱신했습니다."),
                _run.Gold >= _run.Rules.ShopRefreshPrice);

            var spacing = 996f / _run.Offers.Count;
            for (var i = 0; i < _run.Offers.Count; i++)
            {
                var slot = i;
                var offer = _run.Offers[slot];
                var x = -780 + spacing * (i + 0.5f);
                var width = spacing - 16;
                DungeonHud.Block(_board, $"Offer Panel {i + 1}", x, 153, width, 162, Panel);
                if (offer == null)
                {
                    Label("판매 완료", x, 153, width - 10, 44, 24, Muted);
                    continue;
                }
                Label(offer.Room.Name, x, 201, width - 10, 36, 25, Ink);
                Label(RoomStats(offer.Room), x, 164, width - 10, 34, 21, RarityColor(offer.Room.Rarity));
                Button($"Buy Offer {i + 1}", $"{offer.Price:N0} 골드 · 구매", x, 111, width - 28, 45,
                    () => Apply(_run.TryBuy(slot, offer), "구매한 방을 보관함에 넣었습니다."), _run.Gold >= offer.Price);
            }
        }

        private void RenderRooms()
        {
            Label("배치", -610, 40, 340, 40, 31, Ink, true);
            var spacing = 996f / _run.SlotCount;
            for (var i = 0; i < _run.SlotCount; i++)
            {
                var slot = i;
                var room = _run.GetRoomAt(i);
                var x = -780 + spacing * (i + 0.5f);
                Button($"Room Slot {i + 1}", $"방 {i + 1}  ·  {RarityName(room.Rarity)}\n{CardName(room)}",
                    x, -34, spacing - 12, 90, () => SelectSlot(slot), highlight: i == _selectedSlot);
            }

            var inventory = _run.Rooms.Where(room => _run.GetSlot(room.Id) < 0).ToArray();
            var lastPage = Math.Max(0, (inventory.Length - 1) / InventoryPageSize);
            _inventoryPage = Math.Min(_inventoryPage, lastPage);
            Label($"보관함  {inventory.Length}", -610, -119, 340, 46, 31, Ink, true);
            if (inventory.Length == 0)
            {
                Label("구매하거나 교체한 방이 여기에 보관됩니다.", -290, -204, 986, 50, 25, Muted, true);
            }
            if (lastPage > 0)
            {
                Button("Previous Inventory", "이전", -5, -119, 94, 43, () => ChangeInventoryPage(-1), _inventoryPage > 0);
                Button("Next Inventory", "다음", 117, -119, 94, 43, () => ChangeInventoryPage(1), _inventoryPage < lastPage);
            }
            const float inventorySpacing = 996f / InventoryPageSize;
            var visible = inventory.Skip(_inventoryPage * InventoryPageSize).Take(InventoryPageSize).ToArray();
            for (var i = 0; i < visible.Length; i++)
            {
                var room = visible[i];
                var x = -780 + inventorySpacing * (i + 0.5f);
                Button($"Inventory Room {room.Id}", $"{RarityName(room.Rarity)} · 방 #{room.Id}\n{CardName(room)}",
                    x, -204, inventorySpacing - 12, 92, () => SelectInventory(room.Id), highlight: room.Id == _selectedRoom);
            }
        }

        private void RenderRoomActions()
        {
            var room = _run.Rooms[_selectedRoom - 1];
            var inInventory = _run.GetSlot(room.Id) < 0;
            DungeonHud.Block(_board, "Selected Room Panel", 519, 144, 547, 306, Panel);
            Label($"{room.Name}  #{room.Id}", 513, 242, 480, 52, 32, Ink);
            Label(RoomStats(room), 513, 199, 480, 38, 24, RarityColor(room.Rarity));
            Label(inInventory ? $"보관 중 · 방 {_selectedSlot + 1} 선택" : $"방 {_run.GetSlot(room.Id) + 1}에 배치 중",
                513, 163, 480, 36, 22, Muted);
            if (room.Pool != null)
            {
                var candidates = room.Pool.GetEntries().Where(entry => entry.Weight > 0).ToArray();
                var preview = string.Join("  ·  ", candidates.Take(5)
                    .Select(entry => $"{DungeonHud.FormatCard(_cards.GetCard(entry.CardId))} {entry.Weight}"));
                var more = candidates.Length > 5 ? $"  외 {candidates.Length - 5}장" : "";
                Label(preview + more, 513, 133, 492, 30, 19, Muted);
            }

            var promotion = _run.GetPromotionPrice(room);
            Button("Promote Room", room.Rarity == RoomRarity.Mythic ? "신화 · 최고 등급" : $"희귀도 승급  {promotion:N0} 골드",
                390, 97, 236, 48, () => Apply(_run.TryPromote(room.Id), "방의 희귀도를 올렸습니다."),
                room.Rarity != RoomRarity.Mythic && _run.Gold >= promotion);
            var reforge = _run.GetReforgePrice(room);
            Button("Reforge Room", $"카드 재부여  {reforge:N0} 골드", 649, 97, 236, 48,
                () => Apply(_run.TryReforge(room.Id), "카드의 숫자와 문양을 재부여했습니다."), _run.Gold >= reforge);
            if (inInventory)
            {
                Button("Place Room", $"방 {_selectedSlot + 1}에 배치", 519, 36, 495, 47,
                    () => Apply(_run.TryPlace(room.Id, _selectedSlot), "교체한 방을 보관함에 넣었습니다."), highlight: true);
            }
        }

        private void RenderHand()
        {
            DungeonHud.Block(_board, "Hand Upgrade Panel", 519, -194, 547, 318, Panel);
            Label("족보 강화", 519, -78, 485, 58, 32, Ink);
            Label($"{DungeonHud.HandName(_hand)}  ·  Lv. {_run.GetHandLevel(_hand)}", 519, -146, 330, 46, 27, Ink);
            Button("Previous Hand", "‹", 303, -146, 60, 45, () => ChangeHand(-1), _hand != PokerHand.HighCard);
            Button("Next Hand", "›", 735, -146, 60, 45, () => ChangeHand(1), _hand != PokerHand.RoyalFlush);
            var multiplier = _run.GetHandMultiplier(_hand);
            var price = _run.GetHandPrice(_hand);
            Label($"×{multiplier:0.###}   →   ×{multiplier * _run.Rules.HandUpgradeFactor:0.###}",
                519, -212, 485, 50, 30, Gold);
            Button("Upgrade Hand", $"족보 강화  {price:N0} 골드", 519, -282, 495, 48,
                () => Apply(_run.TryUpgradeHand(_hand), "선택한 족보의 피해 배율을 높였습니다."), _run.Gold >= price);
        }

        private void SelectSlot(int slot)
        {
            _selectedSlot = slot;
            if (_run.GetSlot(_selectedRoom) >= 0)
            {
                _selectedRoom = _run.GetRoomAt(slot).Id;
            }
            Render();
        }

        private void SelectInventory(int roomId)
        {
            _selectedRoom = roomId;
            Render();
        }

        private void ChangeInventoryPage(int delta)
        {
            _inventoryPage += delta;
            Render();
        }

        private void ChangeHand(int delta)
        {
            _hand = (PokerHand)((int)_hand + delta);
            Render();
        }

        private void Apply(GrowthResult result, string success)
        {
            _feedback = result switch
            {
                GrowthResult.Success => success,
                GrowthResult.InsufficientGold => "골드가 부족합니다.",
                GrowthResult.InvalidLayout => "고정 카드 중복 또는 후보군 소진 가능성이 있는 배치입니다.",
                GrowthResult.NoReforgeCandidate => "재부여할 수 있는 유효 후보가 없습니다.",
                GrowthResult.Limit => "이 항목의 성장 한도에 도달했습니다.",
                _ => "현재 사용할 수 없는 항목입니다."
            };
            Render();
        }

        private string RoomStats(RoomInstance room) => $"{RarityName(room.Rarity)} · 공격력 {_run.GetRoomAttack(room):0.##} · {CardName(room)}";
        private string CardName(RoomInstance room) => room.Pool == null ? DungeonHud.FormatCard(_cards.GetCard(room.FixedCardId)) : "확률 패";
        private static string RarityName(RoomRarity rarity) => rarity switch
        {
            RoomRarity.Common => "일반",
            RoomRarity.Uncommon => "고급",
            RoomRarity.Rare => "희귀",
            RoomRarity.Epic => "영웅",
            RoomRarity.Legendary => "전설",
            _ => "신화"
        };

        private static Color RarityColor(RoomRarity rarity) => rarity switch
        {
            RoomRarity.Common => Muted,
            RoomRarity.Uncommon => new Color32(142, 210, 151, 255),
            RoomRarity.Rare => new Color32(135, 181, 240, 255),
            RoomRarity.Epic => new Color32(196, 156, 234, 255),
            RoomRarity.Legendary => Gold,
            _ => new Color32(241, 134, 128, 255)
        };

        private void Label(string text, float x, float y, float width, float height, float size, Color color, bool left = false)
            => DungeonHud.CreateLabel(_board, _font, text, x, y, width, height, size, color,
                left ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center);

        private void Button(string name, string text, float x, float y, float width, float height, Action action,
            bool enabled = true, bool highlight = false)
        {
            CreateButton(_board, _font, name, text, x, y, width, height, action, enabled, out _, highlight);
        }

        internal static Button CreateButton(RectTransform parent, TMP_FontAsset font, string name, string text,
            float x, float y, float width, float height, Action action, bool enabled, out TMP_Text label, bool highlight = false)
        {
            var image = DungeonHud.Block(parent, name, x, y, width, height, highlight ? Selected : ActionFill);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.interactable = enabled;
            button.onClick.AddListener(() => action());
            var colors = button.colors;
            colors.highlightedColor = new Color32(223, 252, 236, 255);
            colors.pressedColor = new Color32(171, 218, 190, 255);
            colors.disabledColor = new Color32(136, 154, 148, 255);
            button.colors = colors;
            label = DungeonHud.CreateLabel(image.rectTransform, font, text, 0, 0, width - 8, height, 23,
                enabled ? Ink : Muted, TextAlignmentOptions.Center);
            return button;
        }
    }
}
