using System;
using PokerDungeon.Domain.Combat;
using TMPro;
using UnityEngine;

namespace PokerDungeon.Presentation.Dungeon
{
    internal static class DungeonGuideHud
    {
        private static readonly Color Ink = new Color32(229, 236, 230, 255);
        private static readonly Color Gold = new Color32(242, 192, 105, 255);
        private static readonly Color Muted = new Color32(170, 189, 182, 255);

        public static GameObject Open(RectTransform canvas, TMP_FontAsset font, DungeonArt art, bool codex,
            Action close, Action relics)
        {
            var overlay = DungeonHud.Block(canvas, codex ? "Codex Screen" : "Help Screen", 0, 0, 0, 0,
                new Color32(10, 19, 21, 220));
            overlay.rectTransform.anchorMin = Vector2.zero;
            overlay.rectTransform.anchorMax = Vector2.one;
            overlay.raycastTarget = true;
            var panel = DungeonHud.Block(overlay.rectTransform, "Guide", 0, 50, 1010, 600,
                new Color32(28, 46, 48, 255)).rectTransform;
            void Write(string text, float x, float y, float width, float size, Color color) =>
                DungeonHud.CreateLabel(panel, font, text, x, y, width, size * 1.6f, size, color,
                    TextAlignmentOptions.MidlineLeft);

            Write(codex ? "방 도감" : "던전 도움말", -12, 245, 876, 42, Ink);
            if (codex)
            {
                var kinds = new[] { RoomEffectKind.Direct, RoomEffectKind.Burn, RoomEffectKind.Poison, RoomEffectKind.Curse, RoomEffectKind.Explosion };
                var names = new[] { "가시의 방", "화염의 방", "독거미 둥지", "리치의 서재", "폭발의 방" };
                var rules = new[] { "즉시 피해", "화상 피해 · 이후 최대 3틱", "중독 피해 · 이후 최대 3틱",
                    "저주 · 구역 내 받는 피해 증가", "기본 타격 후 살아 있는 적 수만큼 폭발 피해 증가" };
                for (var i = 0; i < names.Length; i++)
                {
                    var y = 162 - i * 64;
                    var icon = DungeonHud.Block(panel, $"Room icon {i + 1}", -409, y, 44, 44, Color.white);
                    icon.sprite = art.Room(kinds[i]);
                    Write(names[i], -245, y, 235, 25, Gold);
                    Write(rules[i], 196, y, 580, 23, Muted);
                }
                GrowthHud.CreateButton(panel, font, "Owned Relics", "보유 유물", -128, -242, 205, 48, relics, true, out _);
            }
            else
            {
                var lines = new[]
                {
                    "카드를 뽑고 핸드의 방을 선택한 뒤 빈 슬롯에 배치하세요.",
                    "방 하나부터 시작할 수 있습니다. 한 구역을 5칸 채우면 족보 공격이 열립니다.",
                    "병사 무리는 방마다 카드 한 장을 공개하고 광역 공격을 한 번 받습니다.",
                    "♠ 피해 증가   ♥ 약화   ♦ 처치 골드   ♣ 다음 정비 희귀도",
                    "방 판매가와 카드 재부여 기본 비용은 방 희귀도에 따라 달라집니다.",
                    "5라운드마다 영웅, 25라운드마다 용사가 등장합니다. 처치하면 유물과 보부상을 만납니다."
                };
                for (var i = 0; i < lines.Length; i++) Write(lines[i], -12, 165 - i * 63, 876, 23, Muted);
            }
            GrowthHud.CreateButton(panel, font, "Close Guide", "닫기", codex ? 128 : 0, -242, 205, 48, close, true, out _);
            return overlay.gameObject;
        }
    }
}
