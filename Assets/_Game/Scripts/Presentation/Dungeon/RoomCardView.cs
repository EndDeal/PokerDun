using System;
using System.Linq;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Cards;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Dungeon
{
    internal sealed class RoomCardView
    {
        private const int MaxPreviewCards = 4;
        private static readonly Color CardFace = new Color32(35, 48, 51, 255);
        private static readonly Color EmptyFace = new Color32(22, 36, 40, 255);
        private static readonly Color Paper = new Color32(226, 233, 226, 255);
        private static readonly Color RedSuit = new Color32(255, 150, 146, 255);
        private readonly Image _frame;
        private readonly TMP_Text _top;
        private readonly TMP_Text _bottom;
        private readonly Color _border;

        public RoomCardView(RectTransform parent, TMP_FontAsset font, DungeonArt art, CardCatalog cards,
            string id, RoomInstance room, float x, float y, float width, float height, Action select = null)
        {
            _border = room == null ? new Color32(58, 82, 82, 255) : GrowthHud.RarityColor(room.Rarity);
            _frame = DungeonHud.Block(parent, id, x, y, width, height, _border);
            var face = DungeonHud.Block(_frame.rectTransform, "Room panel", 0, 0, width - 4, height - 4,
                room == null ? EmptyFace : CardFace).rectTransform;
            if (select != null)
            {
                _frame.raycastTarget = true;
                var button = _frame.gameObject.AddComponent<Button>();
                button.targetGraphic = _frame;
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => select());
            }
            if (room == null)
            {
                DungeonHud.CreateLabel(face, font, "빈 슬롯", 0, 0, width - 8, 24, Mathf.Min(21, width / 4),
                    Paper, TextAlignmentOptions.Center);
                return;
            }

            var size = Mathf.Min(24, width * 0.25f, height * 0.22f);
            var corner = Mathf.Min(38, width * 0.27f);
            _top = DungeonHud.CreateLabel(face, font, "?", -width / 2 + corner, height / 2 - size * 0.91f,
                corner * 1.7f, size * 1.9f, size, Paper, TextAlignmentOptions.TopLeft);
            _top.gameObject.name = "Top Rank";
            _bottom = DungeonHud.CreateLabel(face, font, "?", width / 2 - corner, -height / 2 + size * 0.91f,
                corner * 1.7f, size * 1.9f, size, Paper, TextAlignmentOptions.BottomRight);
            _bottom.gameObject.name = "Bottom Rank";
            _bottom.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
            _bottom.alignment = TextAlignmentOptions.TopLeft;
            var showName = height >= 120 && width >= 100;
            var artworkSize = Mathf.Min(height * (showName ? 0.43f : 0.46f), width * 0.58f);
            var icon = DungeonHud.Block(face, "Room artwork", 0, showName ? height * 0.075f : 0,
                artworkSize, artworkSize, Color.white);
            icon.sprite = art.Room(room.Effect.Kind);
            icon.preserveAspect = true;
            if (showName)
            {
                DungeonHud.CreateLabel(face, font, room.Name, 0, -height * 0.22f, width * 0.74f, 24, 16, Paper,
                    TextAlignmentOptions.Center);
            }
            if (room.FixedCardId != null)
            {
                Reveal(cards.GetCard(room.FixedCardId));
            }
            else if (room.Pool != null)
            {
                var candidates = FormatPoolPreview(room.Pool);
                var poolFont = Mathf.Clamp(height * 0.135f, 12f, 16f);
                var half = (Math.Min(candidates.Length, MaxPreviewCards) + 1) / 2;
                _top.text = string.Join(" ", candidates.Take(half));
                _top.fontSize = poolFont;
                _top.rectTransform.sizeDelta = new Vector2(width - 12, poolFont * 1.5f);
                _top.rectTransform.anchoredPosition = new Vector2(-2, height / 2 - poolFont * 0.9f);

                _bottom.text = string.Join(" ", candidates.Skip(half));
                _bottom.fontSize = poolFont;
                _bottom.rectTransform.localRotation = Quaternion.identity;
                _bottom.alignment = TextAlignmentOptions.BottomRight;
                _bottom.rectTransform.sizeDelta = new Vector2(width - 12, poolFont * 1.5f);
                _bottom.rectTransform.anchoredPosition = new Vector2(2, -height / 2 + poolFont * 0.9f);
            }
        }

        public void Reveal(CardData card)
        {
            if (_top == null) return;
            var label = DungeonHud.FormatCard(card);
            var color = card.Suit == CardSuit.Hearts || card.Suit == CardSuit.Diamonds ? RedSuit : Paper;
            var width = _frame.rectTransform.rect.width;
            var height = _frame.rectTransform.rect.height;
            var size = Mathf.Min(24, width * 0.25f, height * 0.22f);
            var corner = Mathf.Min(38, width * 0.27f);
            _top.fontSize = _bottom.fontSize = size;
            _top.rectTransform.sizeDelta = _bottom.rectTransform.sizeDelta = new Vector2(corner * 1.7f, size * 1.9f);
            _top.rectTransform.anchoredPosition = new Vector2(-width / 2 + corner, height / 2 - size * 0.91f);
            _bottom.rectTransform.anchoredPosition = new Vector2(width / 2 - corner, -height / 2 + size * 0.91f);
            _bottom.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
            _bottom.alignment = TextAlignmentOptions.TopLeft;
            _top.text = _bottom.text = label;
            _top.color = _bottom.color = color;
        }

        public static string[] FormatPoolPreview(WeightedCardPool pool)
        {
            var candidates = pool.GetPositiveCandidates().Take(MaxPreviewCards + 1)
                .Select(card => DungeonHud.FormatCard(card).Replace(" ", "")).ToArray();
            if (candidates.Length > MaxPreviewCards) candidates[MaxPreviewCards] = "…";
            return candidates;
        }

        public void SetAccent(Color accent, float strength) => _frame.color = Color.Lerp(_border, accent, strength);

        public void EnableDrag(Action<PointerEventData> drop)
        {
            var trigger = _frame.gameObject.AddComponent<EventTrigger>();
            var begin = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
            begin.callback.AddListener(_ => _frame.color = Paper);
            trigger.triggers.Add(begin);
            var end = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
            end.callback.AddListener(data =>
            {
                _frame.color = _border;
                drop((PointerEventData)data);
            });
            trigger.triggers.Add(end);
        }
    }
}
