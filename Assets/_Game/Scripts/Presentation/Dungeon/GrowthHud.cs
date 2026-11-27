using System;
using System.Linq;
using PokerDungeon.Application.Growth;
using PokerDungeon.Application.Combat;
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
        private readonly Action<bool> _openCampaign;
        private readonly AutomationSettings _automation;
        private readonly Action _save;
        private RectTransform _board;
        private int _selectedRoom = 1;
        private int _selectedSlot;
        private int _inventoryPage;
        private int _zonePage;
        private bool _movingRoom;
        private PokerHand _hand;
        private int _targetCard;
        private string _feedback = "";

        public GrowthHud(RectTransform canvas, TMP_FontAsset font, DungeonRun run, CardCatalog cards, Action beginFight,
            Action<bool> openCampaign, AutomationSettings automation, Action save)
        {
            _font = font;
            _run = run;
            _cards = cards;
            _beginFight = beginFight;
            _openCampaign = openCampaign;
            _automation = automation;
            _save = save;
            _targetCard = Math.Max(0, Array.FindIndex(cards.Cards.ToArray(), card => card.CardId == automation.TargetCard));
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
        public void Destroy()
        {
            Close();
            UnityEngine.Object.Destroy(_root.gameObject);
        }

        private void Render()
        {
            if (_board != null)
            {
                _board.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_board.gameObject);
            }
            _board = DungeonHud.Rect(_root, "Management Board", 0, 0, 1640, 860);
            Label($"던전 정비 · {_run.Round}라운드", -510, 364, 540, 74, 42, Ink, true);
            Label($"골드 {_run.Gold:N0}    코어 {_run.CoreHealth}/{_run.MaxCoreHealth}", 158, 362, 360, 55, 28, Gold);
            Button("Close Management", "닫기", 471, 362, 145, 50, Close);
            Button("Start Battle", "다음 전투", 682, 362, 225, 50, _beginFight, highlight: true);
            if (_run.HasMerchant) Button("Merchant", "보부상", 460, 276, 134, 46, () => _openCampaign(false));
            if (_run.OwnedRelics.Count > 0) Button("Relics", $"보유 유물 {_run.OwnedRelics.Count}", 644, 276, 178, 46, () => _openCampaign(true));

            RenderShop();
            RenderRooms();
            RenderRoomActions();
            RenderHand();
            RenderAutomation();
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
            Label($"배치 · 구역 {_zonePage + 1}/{_run.ZoneCount}", -610, 40, 340, 40, 31, Ink, true);
            Button("Previous Zone", "‹", -263, 40, 56, 40, () => SelectZone(_zonePage - 1), _zonePage > 0);
            Button("Next Zone", "›", -197, 40, 56, 40, () => SelectZone(_zonePage + 1), _zonePage + 1 < _run.ZoneCount);
            Button("Expand Dungeon", $"슬롯 확장  {_run.ExpansionPrice:N0} 골드", 100, 40, 224, 40, Expand,
                _run.SlotCount < _run.Rules.MaxSlots && _run.Gold >= _run.ExpansionPrice);
            const float spacing = 996f / DungeonDefinition.CompleteZoneSize;
            var start = _zonePage * DungeonDefinition.CompleteZoneSize;
            var end = Math.Min(start + DungeonDefinition.CompleteZoneSize, _run.SlotCount);
            for (var i = start; i < end; i++)
            {
                var slot = i;
                var room = _run.GetRoomAt(i);
                var x = -780 + spacing * (i - start + 0.5f);
                var roomText = room == null ? "빈 슬롯" : $"{RarityName(room.Rarity)}\n{CardName(room)}";
                Button($"Room Slot {i + 1}", $"방 {i + 1}  ·  {roomText}",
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
            else if (room.Effect.Kind != PokerDungeon.Domain.Combat.RoomEffectKind.Direct)
            {
                Label(EffectLabel(room.Effect.Kind), 513, 133, 492, 30, 20, Muted);
            }

            var promotion = _run.GetPromotionPrice(room);
            Button("Promote Room", room.Rarity == RoomRarity.Mythic ? "신화 · 최고 등급" : $"희귀도 승급  {promotion:N0} 골드",
                390, 97, 236, 48, () => Apply(_run.TryPromote(room.Id), "방의 희귀도를 올렸습니다."),
                room.Rarity != RoomRarity.Mythic && _run.Gold >= promotion);
            var reforge = _run.GetReforgePrice(room);
            Button("Reforge Room", $"카드 재부여  {reforge:N0} 골드", 649, 97, 236, 48,
                () => Apply(_run.TryReforge(room.Id), "카드의 숫자와 문양을 재부여했습니다."), _run.Gold >= reforge);
            if (inInventory || _movingRoom)
            {
                Button("Place Room", $"방 {_selectedSlot + 1}에 배치", 519, 36, 495, 47,
                    () => Place(room.Id), _run.GetSlot(room.Id) != _selectedSlot, highlight: true);
            }
            else
            {
                Button("Move Room", "다른 슬롯으로 이동", 519, 36, 495, 47, () =>
                {
                    _movingRoom = true;
                    _feedback = "이동할 슬롯을 선택하세요.";
                    Render();
                });
            }
        }

        private void RenderAutomation()
        {
            var room = _run.Rooms[_selectedRoom - 1];
            Button("Auto Round", _automation.StartNextRound ? "자동 라운드 켬" : "자동 라운드", -674, -405, 206, 46, () =>
            {
                _automation.StartNextRound = !_automation.StartNextRound;
                Render();
            }, highlight: _automation.StartNextRound);
            Button("Auto Promote", _automation.PromoteRoom == room.Id ? $"자동 승급 #{room.Id} 켬" : $"자동 승급 #{room.Id}",
                -447, -405, 220, 46, () =>
                {
                    _automation.PromoteRoom = _automation.PromoteRoom == room.Id ? 0 : room.Id;
                    Render();
                }, highlight: _automation.PromoteRoom == room.Id);
            Button("Auto Reforge", _automation.ReforgeRoom == room.Id ? $"자동 재부여 #{room.Id} 켬" : $"자동 재부여 #{room.Id}",
                -219, -405, 222, 46, () =>
                {
                    _automation.TargetCard ??= _cards.Cards[_targetCard].CardId;
                    _automation.ReforgeRoom = _automation.ReforgeRoom == room.Id ? 0 : room.Id;
                    Render();
                }, room.FixedCardId != null, _automation.ReforgeRoom == room.Id);
            Button("Reforge Target", $"목표 {DungeonHud.FormatCard(_cards.Cards[_targetCard])} ›", -25, -405, 154, 46, () =>
            {
                _targetCard = (_targetCard + 1) % _cards.Count;
                _automation.TargetCard = _cards.Cards[_targetCard].CardId;
                Render();
            });
            Button("Auto Relic", _automation.ChooseRelic ? "자동 유물 선택 켬" : "자동 유물 선택", 171, -405, 218, 46, () =>
            {
                _automation.ChooseRelic = !_automation.ChooseRelic;
                Render();
            }, highlight: _automation.ChooseRelic);
            Button("Relic Priority", $"유물 우선 · {RelicLabel(_automation.RelicPriority)} ›", 436, -405, 296, 46, () =>
            {
                _automation.RelicPriority = (RelicEffect)(((int)_automation.RelicPriority + 1) % Enum.GetValues(typeof(RelicEffect)).Length);
                Render();
            });
        }

        private static string RelicLabel(RelicEffect effect) => effect switch
        {
            RelicEffect.Attack => "방 공격력", RelicEffect.Gold => "골드", RelicEffect.HandDamage => "족보",
            RelicEffect.Spade => "스페이드", RelicEffect.Diamond => "다이아", RelicEffect.Heart => "하트",
            RelicEffect.Clover => "클로버", RelicEffect.CoreGuard => "코어 방어", _ => "코어 회복"
        };

        private static string EffectLabel(PokerDungeon.Domain.Combat.RoomEffectKind effect) => effect switch
        {
            PokerDungeon.Domain.Combat.RoomEffectKind.Burn => "화상 · 최대 3틱",
            PokerDungeon.Domain.Combat.RoomEffectKind.Poison => "중독 · 최대 3틱",
            PokerDungeon.Domain.Combat.RoomEffectKind.Curse => "저주 · 받는 피해 증가",
            _ => "직전 카드 복제"
        };

        private void RenderHand()
        {
            DungeonHud.Block(_board, "Hand Upgrade Panel", 519, -194, 547, 318, Panel);
            Label("족보 강화", 519, -78, 485, 58, 32, Ink);
            Label($"{DungeonHud.HandName(_hand)}  ·  Lv. {_run.GetHandLevel(_hand)}", 519, -146, 330, 46, 27, Ink);
            Button("Previous Hand", "‹", 303, -146, 60, 45, () => ChangeHand(-1), _hand != PokerHand.HighCard);
            Button("Next Hand", "›", 735, -146, 60, 45, () => ChangeHand(1), _hand != PokerHand.FlushFive);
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
            var room = _run.GetRoomAt(slot);
            if (!_movingRoom && _run.GetSlot(_selectedRoom) >= 0 && room != null)
            {
                _selectedRoom = room.Id;
            }
            Render();
        }

        private void SelectInventory(int roomId)
        {
            _selectedRoom = roomId;
            _movingRoom = false;
            Render();
        }

        private void SelectZone(int zone)
        {
            _zonePage = zone;
            SelectSlot(zone * DungeonDefinition.CompleteZoneSize);
        }

        private void Expand()
        {
            var result = _run.TryExpand();
            if (result == GrowthResult.Success)
            {
                _zonePage = _run.ZoneCount - 1;
                _selectedSlot = _run.SlotCount - 1;
            }
            Apply(result, "새 슬롯을 열었습니다.");
        }

        private void Place(int roomId)
        {
            var result = _run.TryPlace(roomId, _selectedSlot);
            if (result == GrowthResult.Success) _movingRoom = false;
            Apply(result, "방 배치를 변경했습니다.");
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
            if (result == GrowthResult.Success) _save();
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
        internal static string RarityName(RoomRarity rarity) => rarity switch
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
