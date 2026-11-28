using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Application.Combat;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Cards;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Domain.Poker;
using PokerDungeon.Infrastructure.Random;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Dungeon
{
    internal sealed class GrowthHud
    {
        private static readonly Color Ink = new Color32(229, 236, 230, 255);
        private static readonly Color Muted = new Color32(163, 185, 176, 255);
        private static readonly Color Gold = new Color32(242, 192, 105, 255);
        private static readonly Color Panel = new Color32(24, 42, 43, 255);
        private static readonly Color ActionFill = new Color32(42, 64, 60, 255);
        private static readonly Color Selected = new Color32(70, 89, 64, 255);
        private readonly RectTransform _root;
        private readonly TMP_FontAsset _font;
        private readonly DungeonArt _art;
        private readonly DungeonRun _run;
        private readonly CardCatalog _cards;
        private readonly Action _beginFight;
        private readonly Action _openMerchant;
        private readonly Action _restart;
        private readonly Action _changed;
        private readonly Action<int> _selectSlot;
        private readonly AutomationSettings _automation;
        private RectTransform _board;
        private RectTransform _automationPanel;
        private readonly Dictionary<int, CardData> _revealed = new Dictionary<int, CardData>();
        private readonly RoomCardView[] _zoneTiles = new RoomCardView[5];
        private TMP_Text _suitStats;
        private TMP_Text _recentText;
        private string _recent = "";
        private string _suits = "";
        private int _zone;
        private int _combatSlot = -1;
        private int _selectedRoom;
        private int _selectedSlot;
        private int _handPage;
        private bool _movingRoom;
        private bool _confirmSale;
        private int _targetCard;
        private string _feedback = "";

        public GrowthHud(RectTransform canvas, TMP_FontAsset font, DungeonArt art, DungeonRun run, CardCatalog cards,
            Action beginFight, Action openMerchant, Action restart, AutomationSettings automation, Action changed, Action<int> selectSlot)
        {
            _font = font;
            _art = art;
            _run = run;
            _cards = cards;
            _beginFight = beginFight;
            _openMerchant = openMerchant;
            _restart = restart;
            _automation = automation;
            _changed = changed;
            _selectSlot = selectSlot;
            _targetCard = Math.Max(0, Array.FindIndex(cards.Cards.ToArray(), card => card.CardId == automation.TargetCard));
            _root = DungeonHud.Rect(canvas, "Growth Screen", 0, 0, 1920, 1080);
            Close();
        }

        public int SelectedSlot => _selectedSlot;
        private bool ShowFocusedSuits => !string.IsNullOrEmpty(_suits) && _combatSlot >= 0 &&
            _zone == _combatSlot / DungeonDefinition.CompleteZoneSize;

        public void FocusCombat(DungeonCombat combat)
        {
            _revealed.Clear();
            _combatSlot = combat.RoomIndex < 0 ? -1 : combat.Definition.RoomSlots[combat.RoomIndex];
            ShowSuits(combat, combat.Definition);
            Render();
        }

        public void Open(bool clearFeedback = false)
        {
            if (clearFeedback)
            {
                _feedback = _suits = "";
                _revealed.Clear();
                _combatSlot = -1;
            }
            if (_run.ActiveCombat == null)
            {
                _combatSlot = -1;
                _suits = "";
            }
            _root.gameObject.SetActive(true);
            Render();
        }

        public void Close()
        {
            _root.gameObject.SetActive(false);
            CloseAutomation();
        }

        public void Destroy()
        {
            Close();
            UnityEngine.Object.Destroy(_root.gameObject);
        }

        public void SelectSlot(int slot)
        {
            var room = _run.GetRoomAt(slot);
            var selected = _run.GetRoom(_selectedRoom);
            if (!_movingRoom && (selected == null || _run.GetSlot(selected.Id) >= 0 || (_selectedSlot == slot && room != null)))
                _selectedRoom = room?.Id ?? 0;
            _selectedSlot = slot;
            _zone = slot / DungeonDefinition.CompleteZoneSize;
            _confirmSale = false;
            _selectSlot(slot);
            Render();
        }

        public void RevealSlot(int slot, CombatEvent item)
        {
            _revealed[slot] = item.Card;
            if (!item.RewardOnly)
            {
                if (_combatSlot < 0 || _zone == _combatSlot / DungeonDefinition.CompleteZoneSize)
                    _zone = slot / DungeonDefinition.CompleteZoneSize;
                _combatSlot = slot;
                Render();
            }
            else if (slot / DungeonDefinition.CompleteZoneSize == _zone)
                _zoneTiles[slot % DungeonDefinition.CompleteZoneSize]?.Reveal(item.Card);
        }

        public void AnimateSlot(float strength)
        {
            if (_combatSlot >= 0 && _combatSlot / DungeonDefinition.CompleteZoneSize == _zone)
                _zoneTiles[_combatSlot % DungeonDefinition.CompleteZoneSize]?.SetAccent(Gold, 0.70f + 0.30f * strength);
        }

        public void ShowSuits(DungeonCombat combat, DungeonDefinition definition)
        {
            var effects = definition.SuitEffects;
            var cards = combat.ZoneSuits;
            _suits = $"♠ 피해 +{(effects.GetZoneSpadeMultiplier(cards.Spades) - 1):P0}   ♥ 약화 +{(effects.GetWeaknessMultiplier(cards.Hearts) - 1):P0}"
                + $"\n♦ 골드 +{effects.DiamondBonus * cards.Diamonds:P0}   ♣ {combat.ZoneRevealedClovers}장";
            if (_suitStats != null) _suitStats.text = ShowFocusedSuits ? _suits : "♠ 0   ♥ 0   ♦ 0   ♣ 0";
        }

        public void ShowRecent(string recent)
        {
            _recent = recent;
            if (_recentText != null) _recentText.text = _recent;
        }

        private void Render()
        {
            if (_board != null)
            {
                _board.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_board.gameObject);
            }
            _board = DungeonHud.Rect(_root, "Management Board", 0, 0, 1920, 1080);
            var manage = _run.CanManage;
            var layout = _run.InspectLayout();
            var forecast = layout?.PreviewZone(_zone, new SeededRandomSource(42 + _zone));
            RenderBuildPanel(forecast, layout, manage);
            RenderSlots();
            RenderCards(manage);
            RenderActions(forecast, manage);
        }

        private void RenderBuildPanel(ZonePreview? preview, DungeonDefinition layout, bool manage)
        {
            DungeonHud.Block(_board, "Build Panel", -730, 0, 396, 1016, Panel);
            Label($"{_zone + 1}구역 족보", -730, 461, 350, 45, 27, Gold);
            var available = preview.HasValue && preview.Value.Probability > 0;
            var title = available ? preview.Value.Estimated ? "족보        추정 확률     배율" : "족보        확률       배율"
                : "5칸 배치 시 족보 확률 표시";
            Label(title, -730, 417, 360, 27, 18, Muted);
            var hands = (PokerHand[])Enum.GetValues(typeof(PokerHand));
            for (var index = 0; index < hands.Length; index++)
            {
                var hand = hands[index];
                var y = 376 - index * 41;
                var price = _run.GetHandPrice(hand);
                var probability = available ? $"{preview.Value.Probabilities[index]:P0}" : "—";
                var multiplier = layout == null ? _run.GetHandMultiplier(hand) : layout.GetHandMultiplier(hand);
                Label(DungeonHud.HandName(hand), -844, y, 146, 29, 16, Ink);
                Label(probability, -737, y, 64, 29, 16, Muted);
                Label($"×{multiplier:0.##}", -665, y, 65, 29, 16, Gold);
                Button($"Upgrade Hand {hand}", $"강화 {CombatMath.FormatCompact(price)}", -588, y, 95,
                    () => Apply(_run.TryUpgradeHand(hand), $"{DungeonHud.HandName(hand)} 배율을 높였습니다."),
                    manage && _run.SpendableGold >= price);
            }
            Label("현재 구역 문양", -730, -188, 360, 30, 21, Ink);
            _suitStats = DungeonHud.CreateLabel(_board, _font, ShowFocusedSuits ? _suits : "♠ 0   ♥ 0   ♦ 0   ♣ 0",
                -730, -235, 350, 60, 19, Muted, TextAlignmentOptions.Center);
            Label("보유 유물", -730, -298, 360, 31, 21, Ink);
            RenderRelics();
        }

        private void RenderRelics()
        {
            var tip = DungeonHud.CreateLabel(_board, _font, "", -730, -457, 354, 73, 16,
                Gold, TextAlignmentOptions.Center);
            tip.textWrappingMode = TextWrappingModes.Normal;
            for (var i = 0; i < _run.OwnedRelics.Count; i++)
            {
                var relic = _run.OwnedRelics[i];
                var cell = DungeonHud.Block(_board, $"Relic {relic.Id}", -880 + i % 6 * 60, -345 - i / 6 * 51,
                    48, 42, ActionFill);
                cell.raycastTarget = true;
                var icon = DungeonHud.Block(cell.rectTransform, "Icon", 0, 0, 27, 27, Gold);
                icon.sprite = _art.Core;
                var trigger = cell.gameObject.AddComponent<EventTrigger>();
                trigger.triggers.Add(new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter });
                trigger.triggers[0].callback.AddListener(_ => tip.text = $"{relic.Name}\n{relic.Description}");
                trigger.triggers.Add(new EventTrigger.Entry { eventID = EventTriggerType.PointerExit });
                trigger.triggers[1].callback.AddListener(_ => tip.text = "");
            }
            if (_run.OwnedRelics.Count == 0) Label("유물 없음", -730, -348, 350, 33, 17, Muted);
        }

        private void RenderSlots()
        {
            DungeonHud.Block(_board, "Zone Slots", 0, -195, 1018, 241, Panel);
            Button("Previous Zone", "‹", -442, -105, 46, () => ChangeZone(-1), _zone > 0);
            Button("Next Zone", "›", -189, -105, 46, () => ChangeZone(1), _zone + 1 < _run.ZoneCount);
            Label($"{_zone + 1}구역 / {_run.ZoneCount}", -318, -105, 194, 36, 22, Ink);
            Button("Expand Dungeon", $"+슬롯 확장 · {CombatMath.FormatCompact(_run.ExpansionPrice)} G", 350, -105, 266, Expand,
                _run.CanExpand && _run.SlotCount < _run.Rules.MaxSlots && _run.SpendableGold >= _run.ExpansionPrice);
            if (_run.ActiveWaves.Count > 0)
                Label(_run.IsZoneOccupied(_zone) ? "교전 중 · 편집 잠김" : "편집 가능", 0, -105, 230, 30, 18, Muted);
            for (var i = 0; i < _zoneTiles.Length; i++)
            {
                var slot = _zone * DungeonDefinition.CompleteZoneSize + i;
                var x = (i - 2) * 190;
                var open = slot < _run.SlotCount;
                var enemyCount = _run.ActiveWaves.Sum(wave =>
                {
                    var battle = wave.Combat;
                    if (battle.IsFinished || battle.RoomIndex < 0 || battle.RoomIndex >= battle.Definition.RoomSlots.Count)
                        return 0;
                    return battle.Definition.RoomSlots[battle.RoomIndex] == slot
                        ? battle.Heroes.Count(hero => hero.Outcome == HeroOutcome.Active) : 0;
                });
                var slotLabel = !open ? $"방 {i + 1} · 잠김" : enemyCount > 0 ? $"방 {i + 1} · 적 {enemyCount}명" : $"방 {i + 1}";
                Label(slotLabel, x, -146, 161, 28, 18, enemyCount > 0 ? Gold : Muted);
                var room = open ? _run.GetRoomAt(slot) : null;
                var tile = new RoomCardView(_board, _font, _art, _cards, $"Room {slot + 1}",
                    room, x, -223, 155, 121, open ? () => SelectSlot(slot) : null);
                _zoneTiles[i] = tile;
                if (room != null && _run.IsZoneOccupied(_zone) && _revealed.TryGetValue(slot, out var card)) tile.Reveal(card);
                if ((slot == _combatSlot || slot == _selectedSlot && _run.CanEditSlot(slot)) && open) tile.SetAccent(Gold, 0.8f);
            }
        }

        private void RenderCards(bool manage)
        {
            var band = DungeonHud.Block(_board, "Hand Panel", 0, -408, 1018, 167, Panel).rectTransform;
            var canDraw = manage && _run.ActiveWaves.Count == 0;
            band.gameObject.AddComponent<CanvasGroup>().alpha = canDraw ? 1 : 0.55f;
            var hand = _run.Rooms.Where(room => _run.GetSlot(room.Id) < 0).ToArray();
            var lastPage = Math.Max(0, (hand.Length - 1) / DungeonRun.HandCapacity);
            _handPage = Math.Min(_handPage, lastPage);
            DungeonHud.CreateLabel(band, _font, $"핸드 {hand.Length}/{DungeonRun.HandCapacity}", -381, 62, 220, 32, 22,
                Ink, TextAlignmentOptions.Center);
            var handFull = hand.Length >= DungeonRun.HandCapacity;
            var drawPrice = _run.CurrentDrawPrice;
            var drawLabel = handFull ? "핸드 가득 참" : $"카드 뽑기 · {CombatMath.FormatCompact(drawPrice)} G";
            CreateButton(band, _font, "Draw Room", drawLabel, 335, 14, 270, 38, Draw,
                canDraw && !handFull && _run.SpendableGold >= drawPrice, out _, true);
            if (_run.HasMerchant)
                CreateButton(band, _font, "Merchant", "보부상 입장", 335, -37, 270, 38, _openMerchant, manage, out _);
            else if (_run.CloverWeightBonus > 0)
                DungeonHud.CreateLabel(band, _font, $"♣ 행운 +{_run.CloverWeightBonus:P0}", 335, -37,
                    270, 30, 18, Gold, TextAlignmentOptions.Center);
            if (lastPage > 0)
            {
                CreateButton(band, _font, "Previous Cards", "‹", -205, 63, 44, 32, () => TurnPage(-1), _handPage > 0, out _);
                CreateButton(band, _font, "Next Cards", "›", -151, 63, 44, 32, () => TurnPage(1), _handPage < lastPage, out _);
            }
            for (var i = 0; i < DungeonRun.HandCapacity; i++)
            {
                var index = _handPage * DungeonRun.HandCapacity + i;
                var room = index < hand.Length ? hand[index] : null;
                var tile = new RoomCardView(band, _font, _art, _cards,
                    room == null ? $"Hand Slot {i + 1}" : $"Inventory Room {room.Id}", room,
                    -421 + i * 127, -14, 107, 104, room == null ? null : () => SelectCard(room.Id));
                if (room != null && room.Id == _selectedRoom) tile.SetAccent(Gold, 0.75f);
                if (manage && room != null) tile.EnableDrag(drop => DropRoom(room.Id, drop));
            }
        }

        private void RenderActions(ZonePreview? forecast, bool manage)
        {
            DungeonHud.Block(_board, "Actions Panel", 730, 0, 396, 1016, Panel);
            Label("방 상세", 730, 366, 356, 40, 27, Gold);
            var room = _run.GetRoom(_selectedRoom);
            if (room == null) RenderForecast(forecast, manage);
            else RenderSelected(room);

            var context = _feedback;
            if (string.IsNullOrEmpty(context))
            {
                if (_run.RelicChoices.Count > 0) context = "보스 유물을 선택하세요.";
                else if (_run.IsZoneOccupied(_zone)) context = "적이 있는 구역은 편집할 수 없습니다.";
                else if (_run.Gold > _run.SpendableGold) context = $"사용 가능 {CombatMath.FormatCompact(_run.SpendableGold)} G · 처치 골드는 웨이브 종료 후 정산";
                else if (!_run.HasPlacedRooms) context = "방을 뽑아 빈 슬롯에 배치하세요.";
            }
            var info = DungeonHud.CreateLabel(_board, _font, context, 730, -298, 348, 80, 19, Gold,
                TextAlignmentOptions.Center);
            info.textWrappingMode = TextWrappingModes.Normal;
            var stranded = manage && _run.ActiveWaves.Count == 0 && _run.Rooms.Count == 0 && _run.SpendableGold < _run.CurrentDrawPrice;
            if (stranded)
                Button("Restart Empty Run", "정산 없이 새 던전", 730, -340, 325, _restart);
            else
                Button("Clear Selection", "선택 해제", 730, -340, 325, () => SelectCard(0), room != null);
            var autoLabel = !_run.AutomationUnlocked ? "자동 진행 · 초월 해금"
                : _automation.StartNextRound ? "자동 진행 ON" : "자동 진행 OFF";
            Button("Auto Round", autoLabel,
                730, -396, 325, () =>
                {
                    _automation.StartNextRound = !_automation.StartNextRound;
                    _changed();
                    Render();
                }, _run.AutomationUnlocked, highlight: _run.AutomationUnlocked && _automation.StartNextRound);
            var startText = _run.ActiveWaves.Count == 0 ? "전투 시작"
                : $"{_run.NextRound}라운드 시작 · 진행 중 {_run.ActiveWaves.Count}";
            Button("Start Battle", startText, 730, -452, 325, _beginFight, _run.CanStartCombat, highlight: true);
        }

        private void RenderForecast(ZonePreview? forecast, bool manage)
        {
            Label("구역 예상 피해 · 일반 1명", 730, 289, 346, 40, 22, Ink);
            Label("기본·족보 타격 합계", 730, 252, 346, 31, 17, Muted);
            var summary = forecast.HasValue
                ? $"최소 {CombatMath.FormatCompact(forecast.Value.MinimumDamage)}\n평균 {CombatMath.FormatCompact(forecast.Value.AverageDamage)}\n최대 {CombatMath.FormatCompact(forecast.Value.MaximumDamage)}"
                : manage ? "최소 0\n평균 0\n최대 0" : "전투 후 예상치 갱신";
            Label(summary, 730, 153, 346, 128, 25, Gold);
            Label("최근 전투", 730, 30, 351, 34, 24, Ink);
            _recentText = DungeonHud.CreateLabel(_board, _font, _recent, 730, -57, 348, 115, 20,
                Muted, TextAlignmentOptions.Center);
            _recentText.textWrappingMode = TextWrappingModes.Normal;
        }

        private void RenderSelected(RoomInstance room)
        {
            var slot = _run.GetSlot(room.Id);
            var canEditRoom = _run.CanEditSlot(slot);
            Label(room.Name, 730, 305, 350, 40, 26, Ink);
            Label($"{RarityName(room.Rarity)} · 공격 {CombatMath.FormatCompact(_run.GetRoomAttack(room))}", 730, 259, 350, 35, 23, RarityColor(room.Rarity));
            Label($"{EffectLabel(room.Effect.Kind)} · {(room.Pool == null ? "고정 패" : "확률 패")}", 730, 220, 350, 36, 19, Muted);
            Label($"희귀도 판매가 {CombatMath.FormatCompact(_run.GetSalePrice(room))} G", 730, 179, 350, 36, 21, Gold);
            if (room.Pool != null)
            {
                var candidates = room.Pool.GetEntries().Where(entry => entry.Weight > 0).ToArray();
                var labels = candidates.Take(4).Select(entry =>
                    $"{DungeonHud.FormatCard(_cards.GetCard(entry.CardId))} {(decimal)entry.Weight / room.Pool.TotalWeight:P0}").ToArray();
                Label(string.Join("   ", labels.Take(2)) + "\n" + string.Join("   ", labels.Skip(2)),
                    730, 122, 350, 65, 18, Ink);
            }
            else Label(DungeonHud.FormatCard(_cards.GetCard(room.FixedCardId)), 730, 124, 346, 46, 27, Ink);

            if (slot < 0 || _movingRoom)
                Button("Place Room", $"방 {_selectedSlot % 5 + 1}에 배치", 730, 50, 321,
                    () => Place(room.Id), canEditRoom && _run.CanEditSlot(_selectedSlot) && slot != _selectedSlot);
            else
                Button("Move Room", "다른 슬롯으로 이동", 730, 50, 321, Move, canEditRoom);
            Button("Promote Room", room.Rarity == RoomRarity.Mythic ? "최고 희귀도" : $"희귀도 승급 · {CombatMath.FormatCompact(_run.GetPromotionPrice(room))} G",
                730, -1, 321, () => Apply(_run.TryPromote(room.Id), "방 희귀도를 올렸습니다."),
                canEditRoom && room.Rarity != RoomRarity.Mythic && _run.SpendableGold >= _run.GetPromotionPrice(room));
            Button("Reforge Room", $"카드 재부여 · {CombatMath.FormatCompact(_run.GetReforgePrice(room))} G", 730, -52, 321,
                () => Apply(_run.TryReforge(room.Id), "카드를 재부여했습니다."), canEditRoom && _run.SpendableGold >= _run.GetReforgePrice(room));
            Button("Sell Room", $"{(_confirmSale ? "판매 확인" : "판매")} · +{CombatMath.FormatCompact(_run.GetSalePrice(room))} G", 730, -103, 321,
                () => Sell(room), _run.CoreHealth > 0, _confirmSale);
            if (slot >= 0)
                Button("Stow Room", "핸드로 이동", 730, -154, 321,
                    () => Apply(_run.TryStow(room.Id), "방을 핸드로 옮겼습니다."), canEditRoom && _run.HandCount < DungeonRun.HandCapacity);
        }

        public void ToggleAutomation()
        {
            if (!_run.AutomationUnlocked)
            {
                _feedback = "자동화는 코어 붕괴 후 초월 화면에서 해금할 수 있습니다.";
                Render();
                return;
            }
            if (_automationPanel != null)
            {
                CloseAutomation();
                return;
            }
            RenderAutomation();
        }

        private void CloseAutomation()
        {
            if (_automationPanel == null) return;
            _automationPanel.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(_automationPanel.gameObject);
            _automationPanel = null;
        }

        private void RenderAutomation()
        {
            _automationPanel = DungeonHud.Block(_root, "Automation Panel", 406, 307, 610, 240, Panel).rectTransform;
            var room = _run.GetRoom(_selectedRoom);
            AutomationButton("Auto Round", _automation.StartNextRound ? "자동 라운드 켬" : "자동 라운드 끔", -150, 78,
                () => _automation.StartNextRound = !_automation.StartNextRound);
            AutomationButton("Auto Promote", _automation.PromoteRoom == room?.Id ? "선택 방 자동 승급 켬" : "선택 방 자동 승급", 150, 78,
                () => _automation.PromoteRoom = _automation.PromoteRoom == room.Id ? 0 : room.Id, room != null);
            AutomationButton("Auto Reforge", _automation.ReforgeRoom == room?.Id ? "선택 방 자동 재부여 켬" : "선택 방 자동 재부여", -150, 23,
                () =>
                {
                    _automation.TargetCard ??= _cards.Cards[_targetCard].CardId;
                    _automation.ReforgeRoom = _automation.ReforgeRoom == room.Id ? 0 : room.Id;
                }, room?.FixedCardId != null);
            AutomationButton("Reforge Target", $"목표 {DungeonHud.FormatCard(_cards.Cards[_targetCard])} ›", 150, 23, () =>
            {
                _targetCard = (_targetCard + 1) % _cards.Count;
                _automation.TargetCard = _cards.Cards[_targetCard].CardId;
            });
            AutomationButton("Auto Relic", _automation.ChooseRelic ? "자동 유물 선택 켬" : "자동 유물 선택 끔", -150, -32,
                () => _automation.ChooseRelic = !_automation.ChooseRelic);
            AutomationButton("Relic Priority", $"유물 우선 · {RelicLabel(_automation.RelicPriority)} ›", 150, -32,
                () => _automation.RelicPriority = (RelicEffect)(((int)_automation.RelicPriority + 1) % Enum.GetValues(typeof(RelicEffect)).Length));
            CreateButton(_automationPanel, _font, "Close Automation", "닫기", 0, -83, 158, 38, CloseAutomation, true, out _);
        }

        private void AutomationButton(string id, string text, float x, float y, Action apply, bool enabled = true) =>
            CreateButton(_automationPanel, _font, id, text, x, y, 274, 44, () =>
            {
                apply();
                _changed();
                CloseAutomation();
                RenderAutomation();
            }, enabled, out _);

        private void Draw()
        {
            var result = _run.TryDrawRoom(out var room);
            if (result == GrowthResult.Success)
            {
                _selectedRoom = room.Id;
                _movingRoom = false;
                _handPage = (_run.HandCount - 1) / DungeonRun.HandCapacity;
                for (var i = 0; i < _run.SlotCount; i++)
                {
                    if (_run.GetRoomAt(i) == null)
                    {
                        _selectedSlot = i;
                        break;
                    }
                }
                _zone = _selectedSlot / DungeonDefinition.CompleteZoneSize;
            }
            Apply(result, room == null ? "" : $"{room.Name} 카드를 뽑았습니다.");
        }

        private void SelectCard(int roomId)
        {
            _selectedRoom = roomId;
            _movingRoom = false;
            _confirmSale = false;
            Render();
        }

        private void Move()
        {
            _movingRoom = true;
            _confirmSale = false;
            _feedback = "이동할 슬롯을 선택하세요.";
            Render();
        }

        private void Expand()
        {
            var result = _run.TryExpand();
            if (result == GrowthResult.Success) _selectedSlot = _run.SlotCount - 1;
            _zone = _selectedSlot / DungeonDefinition.CompleteZoneSize;
            Apply(result, "새 슬롯을 열었습니다.");
        }

        private void Place(int roomId)
        {
            var result = _run.TryPlace(roomId, _selectedSlot);
            if (result == GrowthResult.Success) _movingRoom = false;
            Apply(result, "방을 배치했습니다.");
        }

        private void Sell(RoomInstance room)
        {
            if (!_confirmSale)
            {
                _confirmSale = true;
                _feedback = $"{room.Name} 판매 · 환급 {CombatMath.FormatCompact(_run.GetSalePrice(room))} 골드";
                Render();
                return;
            }
            var result = _run.TrySell(room.Id, out var refund);
            if (result == GrowthResult.Success)
            {
                _selectedRoom = 0;
                _movingRoom = false;
            }
            Apply(result, $"+{CombatMath.FormatCompact(refund)} 골드를 환급받았습니다.");
        }

        private void TurnPage(int delta)
        {
            _handPage += delta;
            Render();
        }

        private void ChangeZone(int delta)
        {
            _zone += delta;
            if (_run.ActiveCombat == null)
            {
                _selectedSlot = _zone * DungeonDefinition.CompleteZoneSize;
                _selectSlot(_selectedSlot);
            }
            Render();
        }

        private void DropRoom(int id, PointerEventData drop)
        {
            var target = drop.pointerCurrentRaycast.gameObject;
            if (target == null || !target.name.StartsWith("Room ", StringComparison.Ordinal) ||
                !int.TryParse(target.name.Substring(5), out var number) || number < 1 || number > _run.SlotCount)
                return;
            _selectedRoom = id;
            _selectedSlot = number - 1;
            _zone = _selectedSlot / DungeonDefinition.CompleteZoneSize;
            Place(id);
        }

        private void Apply(GrowthResult result, string success)
        {
            _confirmSale = false;
            if (result == GrowthResult.Success) _changed();
            _feedback = result switch
            {
                GrowthResult.Success => success,
                GrowthResult.HandFull => "핸드가 가득 찼습니다.",
                GrowthResult.InsufficientGold => "골드가 부족합니다.",
                GrowthResult.InvalidLayout => "고정 카드가 중복되거나 후보가 부족한 배치입니다.",
                GrowthResult.NoReforgeCandidate => "재부여 가능한 카드가 없습니다.",
                GrowthResult.Limit => "성장 한도에 도달했습니다.",
                _ => "현재 사용할 수 없습니다."
            };
            Render();
        }

        private static string RelicLabel(RelicEffect effect) => effect switch
        {
            RelicEffect.Attack => "방 공격력", RelicEffect.Gold => "골드", RelicEffect.HandDamage => "족보",
            RelicEffect.Spade => "스페이드", RelicEffect.Diamond => "다이아", RelicEffect.Heart => "하트",
            RelicEffect.Clover => "클로버", RelicEffect.CoreGuard => "코어 방어", _ => "코어 회복"
        };

        private static string EffectLabel(PokerDungeon.Domain.Combat.RoomEffectKind kind) => kind switch
        {
            PokerDungeon.Domain.Combat.RoomEffectKind.Burn => "화상 · 3틱",
            PokerDungeon.Domain.Combat.RoomEffectKind.Poison => "중독 · 3틱",
            PokerDungeon.Domain.Combat.RoomEffectKind.Curse => "구역 저주",
            PokerDungeon.Domain.Combat.RoomEffectKind.Explosion => "생존자 수 비례 폭발",
            _ => "즉시 타격"
        };

        internal static string RarityName(RoomRarity rarity) => rarity switch
        {
            RoomRarity.Common => "일반", RoomRarity.Uncommon => "고급", RoomRarity.Rare => "희귀",
            RoomRarity.Epic => "영웅", RoomRarity.Legendary => "전설", _ => "신화"
        };

        internal static Color RarityColor(RoomRarity rarity) => rarity switch
        {
            RoomRarity.Common => Muted, RoomRarity.Uncommon => new Color32(142, 210, 151, 255),
            RoomRarity.Rare => new Color32(135, 181, 240, 255), RoomRarity.Epic => new Color32(196, 156, 234, 255),
            RoomRarity.Legendary => Gold, _ => new Color32(241, 134, 128, 255)
        };

        private void Label(string value, float x, float y, float width, float height, float size, Color color) =>
            DungeonHud.CreateLabel(_board, _font, value, x, y, width, height, size, color, TextAlignmentOptions.Center);

        private void Button(string id, string text, float x, float y, float width, Action action,
            bool enabled = true, bool highlight = false) =>
            CreateButton(_board, _font, id, text, x, y, width, 38, action, enabled, out _, highlight);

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
            label = DungeonHud.CreateLabel(image.rectTransform, font, text, 0, 0, width - 8, height,
                Mathf.Min(23, height * 0.52f), enabled ? Ink : Muted, TextAlignmentOptions.Center);
            return button;
        }
    }
}
