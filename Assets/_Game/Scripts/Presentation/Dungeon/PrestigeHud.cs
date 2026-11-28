using System;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Combat;
using TMPro;
using UnityEngine;

namespace PokerDungeon.Presentation.Dungeon
{
    internal sealed class PrestigeHud
    {
        private static readonly Color Ink = new Color32(229, 236, 230, 255);
        private static readonly Color Gold = new Color32(242, 192, 105, 255);
        private static readonly Color Panel = new Color32(28, 47, 46, 255);
        private static readonly string[] Names = { "시작 골드", "기본 방 공격력", "문양 효과", "시작 슬롯", "영구 족보 배율", "자동화" };
        private readonly RectTransform _root;
        private readonly TMP_FontAsset _font;
        private readonly PrestigeProgress _profile;
        private readonly PrestigeRules _rules;
        private readonly Action _newRun;
        private readonly Action _save;
        private RectTransform _board;
        private long _reward;
        private int _slotCapacity;

        public PrestigeHud(RectTransform canvas, TMP_FontAsset font, PrestigeProgress profile, PrestigeRules rules,
            Action newRun, Action save)
        {
            _font = font;
            _profile = profile;
            _rules = rules;
            _newRun = newRun;
            _save = save;
            var image = DungeonHud.Block(canvas, "Prestige Screen", 0, 0, 0, 0, new Color32(13, 24, 25, 255));
            image.raycastTarget = true;
            _root = image.rectTransform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            Close();
        }

        public void Close() => _root.gameObject.SetActive(false);

        public void Open(long reward, int slotCapacity)
        {
            _reward = reward;
            _slotCapacity = slotCapacity;
            _root.gameObject.SetActive(true);
            Render();
        }

        private void Render()
        {
            if (_board != null)
            {
                _board.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_board.gameObject);
            }
            _board = DungeonHud.Rect(_root, "Prestige Board", 0, 0, 1640, 860);
            Label("코어 붕괴 · 초월", 0, 327, 980, 60, Ink);
            Label($"이번 런 +{CombatMath.FormatCompact(_reward)} 초월석    ·    보유 {CombatMath.FormatCompact(_profile.Stones)}    ·    최고 {_profile.BestRound}라운드",
                0, 242, 1350, 32, Gold);
            for (var index = 0; index < Names.Length; index++)
            {
                var upgrade = (PermanentUpgrade)index;
                var level = _profile.GetLevel(upgrade);
                var price = upgrade == PermanentUpgrade.Automation ? _rules.AutomationUnlockPrice : _rules.Price(level);
                var y = 145 - 68 * index;
                DungeonHud.Block(_board, Names[index] + " Panel", 0, y, 1120, 60, Panel);
                Label(Names[index], -350, y, 350, 28, Ink);
                Label($"{Describe(upgrade)}   ·   Lv. {level}", -7, y, 410, 26, Ink);
                var atLimit = upgrade == PermanentUpgrade.StartingSlot && level >= _slotCapacity ||
                    upgrade == PermanentUpgrade.Automation && _profile.AutomationUnlocked;
                var priceLabel = $"{CombatMath.FormatCompact(price)} 초월석";
                if (atLimit) priceLabel = upgrade == PermanentUpgrade.Automation ? "해금 완료" : "최대 슬롯";
                GrowthHud.CreateButton(_board, _font, $"Prestige Upgrade {index}", priceLabel,
                    387, y, 240, 48, () => Upgrade(upgrade), !atLimit && _profile.Stones >= price, out _);
            }
            GrowthHud.CreateButton(_board, _font, "Start New Run", "새 런 시작", 0, -288, 310, 64, _newRun, true, out _, true);
        }

        private string Describe(PermanentUpgrade upgrade) => upgrade switch
        {
            PermanentUpgrade.StartingGold => $"+{_rules.GoldStep} 골드",
            PermanentUpgrade.RoomAttack => $"+{_rules.AttackStep} 공격력",
            PermanentUpgrade.SuitBonus => $"+{_rules.SuitStep:P0} 문양 효과",
            PermanentUpgrade.StartingSlot => "+1 시작 슬롯",
            PermanentUpgrade.Automation => "자동 라운드·승급·재부여·유물",
            _ => $"+{_rules.HandStep:P0} 족보 피해"
        };

        private void Upgrade(PermanentUpgrade upgrade)
        {
            if (_profile.TryUpgrade(upgrade, _rules, _slotCapacity))
            {
                _save();
                Render();
            }
        }

        private void Label(string value, float x, float y, float width, float size, Color color) =>
            DungeonHud.CreateLabel(_board, _font, value, x, y, width, size * 1.5f, size, color, TextAlignmentOptions.Center);
    }
}
