using System;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using TMPro;
using UnityEngine;

namespace PokerDungeon.Presentation.Dungeon
{
    internal sealed class CampaignHud
    {
        private static readonly Color Ink = new Color32(229, 236, 230, 255);
        private static readonly Color Gold = new Color32(242, 192, 105, 255);
        private static readonly Color Panel = new Color32(28, 47, 46, 255);
        private readonly RectTransform _root;
        private readonly TMP_FontAsset _font;
        private readonly DungeonRun _run;
        private readonly CardCatalog _cards;
        private readonly Action _returnToGrowth;
        private readonly Action _save;
        private RectTransform _board;
        private readonly UnityEngine.UI.Image _backdrop;
        private string _feedback = "";
        private int _serviceRoomIndex;
        private bool _collapsed;
        private bool _showingMerchant;

        public CampaignHud(RectTransform canvas, TMP_FontAsset font, DungeonRun run, CardCatalog cards, Action returnToGrowth, Action save)
        {
            _run = run;
            _font = font;
            _cards = cards;
            _returnToGrowth = returnToGrowth;
            _save = save;
            _backdrop = DungeonHud.Block(canvas, "Campaign Screen", 0, 0, 0, 0, new Color32(13, 24, 25, 220));
            _backdrop.raycastTarget = true;
            _root = _backdrop.rectTransform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            Close();
        }

        public bool PausesCombat => _root.gameObject.activeSelf && (!_showingMerchant || !_collapsed);

        public void Close()
        {
            _collapsed = false;
            _showingMerchant = false;
            _root.gameObject.SetActive(false);
        }
        public void Destroy()
        {
            Close();
            UnityEngine.Object.Destroy(_root.gameObject);
        }

        public void RefreshMerchant()
        {
            if (_showingMerchant && !_collapsed) Open();
        }

        public void Open(bool inventory = false, bool expandMerchant = false)
        {
            _root.gameObject.SetActive(true);
            if (_board != null)
            {
                _board.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_board.gameObject);
            }
            _showingMerchant = !inventory && _run.HasMerchant && _run.RelicChoices.Count == 0;
            if (expandMerchant) _collapsed = false;
            _backdrop.enabled = _backdrop.raycastTarget = !_showingMerchant;
            _board = _showingMerchant
                ? DungeonHud.Rect(_root, "Merchant Board", 0, DungeonHud.ArenaCenterY, DungeonHud.ArenaWidth, DungeonHud.ArenaHeight)
                : DungeonHud.Rect(_root, "Relic Board", 0, 0, 1640, 860);
            if (inventory)
            {
                Label("보유 유물", 0, 300, 900, 56, Ink);
                for (var i = 0; i < _run.OwnedRelics.Count; i++)
                {
                    var relic = _run.OwnedRelics[i];
                    Label($"{relic.Name} · {relic.Description}", i % 2 == 0 ? -350 : 350, 210 - (i / 2) * 58, 650, 26, Ink);
                }
                Button("Leave Relics", "정비로 돌아가기", 0, -225, 260, _returnToGrowth);
                return;
            }
            var choices = _run.RelicChoices;
            if (choices.Count != 0)
            {
                _collapsed = false;
                Label("보스 처치 · 유물 선택", 0, 320, 1200, 56, Ink);
                for (var i = 0; i < choices.Count; i++)
                {
                    var relic = choices[i];
                    var x = (i - (choices.Count - 1) / 2f) * 450;
                    RelicChoice(x, $"{relic.Name} ({GrowthHud.RarityName(relic.Rarity)})", relic.Description,
                        $"Select Relic {i + 1}", "선택", () =>
                    {
                        if (_run.TryChooseRelic(relic) == GrowthResult.Success)
                        {
                            _save();
                            Open();
                        }
                    });
                }
                return;
            }

            if (_collapsed)
            {
                Button("Expand Merchant", "보부상 펼치기", 372, -90, 230, () => Open(expandMerchant: true));
                return;
            }

            DungeonHud.Block(_board, "Merchant Center Frame", 0, 0, DungeonHud.ArenaWidth, DungeonHud.ArenaHeight,
                new Color32(18, 33, 34, 255)).raycastTarget = true;
            Label("보부상", -366, 171, 230, 35, Ink);
            Button("Collapse Merchant", "접기", 397, 174, 140, () =>
            {
                _collapsed = true;
                Open();
            });
            Label($"골드 {CombatMath.FormatCompact(_run.Gold)}   ·   ♣ 행운 +{_run.CloverWeightBonus:P0}", 0, 171, 455, 24, Gold);
            var room = _run.MerchantRoom;
            var stockRelic = _run.MerchantRelic;
            if (room != null)
            {
                var cardLabel = room.Room.FixedCardId != null
                    ? $"카드 {DungeonHud.FormatCard(_cards.GetCard(room.Room.FixedCardId))}"
                    : "확률 " + string.Join(" · ", RoomCardView.FormatPoolPreview(room.Room.Pool));
                MerchantOffer(-240, room.Room.Name,
                    $"공격력 {CombatMath.FormatCompact(_run.GetRoomAttack(room.Room))} · {GrowthHud.RarityName(room.Room.Rarity)}",
                    "Buy Merchant Room", $"{CombatMath.FormatCompact(room.Price)} 골드 · 구매", () => Buy(_run.TryBuyMerchantRoom(room)),
                    _run.SpendableGold >= room.Price && _run.HandCount < DungeonRun.HandCapacity, cardLabel);
            }
            if (stockRelic != null)
            {
                MerchantOffer(240, $"{stockRelic.Name} ({GrowthHud.RarityName(stockRelic.Rarity)})", stockRelic.Description,
                    "Buy Merchant Relic", $"{CombatMath.FormatCompact(stockRelic.Price)} 골드 · 구매",
                    () => Buy(_run.TryBuyMerchantRelic(stockRelic)), _run.SpendableGold >= stockRelic.Price);
            }
            if (room == null && stockRelic == null) Label("남은 방과 유물이 없습니다.", 0, 54, 680, 30, Ink);
            if (room != null && _run.HandCount >= DungeonRun.HandCapacity)
                Label("핸드가 가득 찼습니다.", -240, -35, 390, 19, Gold);
            RenderServices();
            Label(_feedback, -110, -180, 650, 20, Gold);
            Button("Leave Merchant", "닫기", 397, -178, 140, _returnToGrowth);
            if (_run.HasPendingBossReward)
                Button("Next Boss Reward", "다음 보스 보상", -385, -178, 196, () =>
                {
                    if (!_run.TryAdvanceBossReward()) return;
                    _save();
                    Open();
                });
        }

        private void RenderServices()
        {
            if (_run.Rooms.Count == 0) return;
            _serviceRoomIndex = Math.Clamp(_serviceRoomIndex, 0, _run.Rooms.Count - 1);
            var target = _run.Rooms[_serviceRoomIndex];
            Label($"{target.Name} #{target.Id} · {GrowthHud.RarityName(target.Rarity)}", 0, -76, 560, 23, Ink);
            Button("Previous Service Room", "‹", -276, -76, 52, () => ChooseServiceRoom(-1), _serviceRoomIndex > 0);
            Button("Next Service Room", "›", 276, -76, 52, () => ChooseServiceRoom(1), _serviceRoomIndex + 1 < _run.Rooms.Count);
            var promotion = _run.GetMerchantPromotionPrice(target);
            Button("Merchant Reforge", _run.HasMerchantReforge ? $"문양만 재부여 · {_run.MerchantReforgePrice} 골드" : "문양 재부여 이용 완료",
                -196, -127, 354, () => Buy(_run.TryMerchantReforge(target.Id)),
                _run.HasMerchantReforge && target.FixedCardId != null && _run.CanEditSlot(_run.GetSlot(target.Id)) &&
                _run.SpendableGold >= _run.MerchantReforgePrice);
            Button("Merchant Promote", _run.HasMerchantPromotion ? $"할인 승급 · {promotion} 골드" : "할인 승급 이용 완료",
                196, -127, 354, () => Buy(_run.TryMerchantPromote(target.Id)),
                _run.HasMerchantPromotion && target.Rarity != RoomRarity.Mythic && _run.CanEditSlot(_run.GetSlot(target.Id)) &&
                _run.SpendableGold >= promotion);
        }

        private void ChooseServiceRoom(int delta)
        {
            _serviceRoomIndex += delta;
            Open();
        }

        private void Buy(GrowthResult result)
        {
            _feedback = result switch
            {
                GrowthResult.Success => "보부상 거래를 완료했습니다.",
                GrowthResult.HandFull => "핸드가 가득 찼습니다.",
                GrowthResult.NoReforgeCandidate => "재부여 가능한 문양이 없습니다.",
                _ => "현재 이용할 수 없습니다."
            };
            if (result == GrowthResult.Success) _save();
            else Open();
        }

        private void MerchantOffer(float x, string title, string description, string id, string actionText,
            Action action, bool enabled, string cardPreview = null)
        {
            DungeonHud.Block(_board, title + " Panel", x, 64, 446, 160, Panel);
            Label(title, x, 118, 410, 28, Gold);
            Label(description, x, cardPreview == null ? 76 : 84, 410, 20, Ink);
            if (cardPreview != null)
                Label(cardPreview, x, 58, 410, 18, Ink).gameObject.name = "Merchant Card Preview";
            Button(id, actionText, x, 24, 288, action, enabled);
        }

        private void RelicChoice(float x, string title, string description, string id, string actionText, Action action)
        {
            DungeonHud.Block(_board, title + " Panel", x, 45, 420, 260, Panel);
            Label(title, x, 126, 410, 33, Gold);
            Label(description, x, 60, 410, 24, Ink);
            Button(id, actionText, x, -39, 288, action);
        }

        private TMP_Text Label(string value, float x, float y, float width, float size, Color color) =>
            DungeonHud.CreateLabel(_board, _font, value, x, y, width, size * 1.5f, size, color, TextAlignmentOptions.Center);

        private void Button(string id, string text, float x, float y, float width, Action action, bool enabled = true) =>
            GrowthHud.CreateButton(_board, _font, id, text, x, y, width, _showingMerchant ? 39 : 53, action, enabled, out _);
    }
}
