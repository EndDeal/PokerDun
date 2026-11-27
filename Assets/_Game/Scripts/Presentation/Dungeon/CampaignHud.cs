using System;
using PokerDungeon.Application.Growth;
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
        private readonly Action _returnToGrowth;
        private readonly Action _save;
        private RectTransform _board;
        private string _feedback = "";

        public CampaignHud(RectTransform canvas, TMP_FontAsset font, DungeonRun run, Action returnToGrowth, Action save)
        {
            _run = run;
            _font = font;
            _returnToGrowth = returnToGrowth;
            _save = save;
            var image = DungeonHud.Block(canvas, "Campaign Screen", 0, 0, 0, 0, new Color32(13, 24, 25, 255));
            image.raycastTarget = true;
            _root = image.rectTransform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            Close();
        }

        public void Close() => _root.gameObject.SetActive(false);
        public void Destroy()
        {
            Close();
            UnityEngine.Object.Destroy(_root.gameObject);
        }

        public void Open(bool inventory = false)
        {
            _root.gameObject.SetActive(true);
            if (_board != null)
            {
                _board.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_board.gameObject);
            }
            _board = DungeonHud.Rect(_root, "Relic Board", 0, 0, 1640, 860);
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
                Label("영웅 처치 · 유물 선택", 0, 320, 1200, 56, Ink);
                for (var i = 0; i < choices.Count; i++)
                {
                    var relic = choices[i];
                    var x = (i - (choices.Count - 1) / 2f) * 450;
                    Offer(x, relic.Name, relic.Description, $"Select Relic {i + 1}", "선택", () =>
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

            Label("보부상", 0, 320, 900, 56, Ink);
            Label($"골드 {_run.Gold:N0}", 0, 250, 600, 29, Gold);
            var room = _run.MerchantRoom;
            var stockRelic = _run.MerchantRelic;
            if (room != null)
            {
                Offer(-240, room.Room.Name, $"공격력 {_run.GetRoomAttack(room.Room):0.##} · {GrowthHud.RarityName(room.Room.Rarity)}",
                    "Buy Merchant Room", $"{room.Price:N0} 골드 · 구매", () => Buy(_run.TryBuyMerchantRoom(room)),
                    _run.Gold >= room.Price);
            }
            if (stockRelic != null)
            {
                Offer(240, stockRelic.Name, stockRelic.Description, "Buy Merchant Relic", $"{stockRelic.Price} 골드 · 구매",
                    () => Buy(_run.TryBuyMerchantRelic(stockRelic)), _run.Gold >= stockRelic.Price);
            }
            if (room == null && stockRelic == null) Label("남은 상품이 없습니다.", 0, 54, 680, 30, Ink);
            Label(_feedback, 0, -172, 800, 24, Gold);
            Button("Leave Merchant", "정비로 이동", 0, -248, 260, _returnToGrowth);
        }

        private void Buy(GrowthResult result)
        {
            _feedback = result == GrowthResult.Success ? "구매했습니다." : "현재 구매할 수 없습니다.";
            if (result == GrowthResult.Success) _save();
            Open();
        }

        private void Offer(float x, string title, string description, string id, string actionText, Action action, bool enabled = true)
        {
            DungeonHud.Block(_board, title + " Panel", x, 45, 420, 260, Panel);
            Label(title, x, 126, 410, 33, Gold);
            Label(description, x, 60, 410, 24, Ink);
            Button(id, actionText, x, -39, 288, action, enabled);
        }

        private void Label(string value, float x, float y, float width, float size, Color color) =>
            DungeonHud.CreateLabel(_board, _font, value, x, y, width, size * 1.5f, size, color, TextAlignmentOptions.Center);

        private void Button(string id, string text, float x, float y, float width, Action action, bool enabled = true) =>
            GrowthHud.CreateButton(_board, _font, id, text, x, y, width, 53, action, enabled, out _);
    }
}
