using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private readonly List<RectTransform> _practiceBuys = new(BeltSize);
        private readonly List<RectTransform> _practiceSales = new(BeltSize);
        private int _specialSlot = -1, _specialTarget = -1, _jokerSuit = -1;
        private SiegeRun _specialRun;
        private int _specialWave;
        private RectTransform _specialAfter, _specialCursor;
        private int _forecastChoice;

        private static string SpecialName(SiegePotion item) => item switch
        {
            SiegePotion.Glove => "마술사의 장갑",
            SiegePotion.Copy => "위조 카드",
            SiegePotion.Redraw => "도둑의 손",
            SiegePotion.RedInk => "붉은 잉크",
            SiegePotion.BlackInk => "검은 잉크",
            SiegePotion.Stone => "숫돌",
            SiegePotion.Oracle => "예언자의 눈",
            SiegePotion.Joker => "조커",
            _ => ""
        };

        private static string SpecialShortName(SiegePotion item) => item switch
        {
            SiegePotion.Glove => "장갑",
            SiegePotion.Copy => "위조",
            SiegePotion.Redraw => "도둑",
            SiegePotion.RedInk => "붉은잉크",
            SiegePotion.BlackInk => "검은잉크",
            SiegePotion.Oracle => "예언",
            _ => SpecialName(item)
        };

        private static string SpecialTint(SiegePotion item) => item switch
        {
            SiegePotion.Glove => "#E7CEFF", SiegePotion.Copy => "#ABF4E0",
            SiegePotion.Redraw => "#FFC49B", SiegePotion.RedInk => "#FFA0A8",
            SiegePotion.BlackInk => "#BAC8FF", SiegePotion.Stone => "#B3E1FF",
            SiegePotion.Oracle => "#ECA7FF", _ => Gold
        };

        private static string SpecialEffect(SiegePotion item) => item switch
        {
            SiegePotion.Glove => "카드 두 장의 자리 바꾸기",
            SiegePotion.Copy => "다른 카드의 숫자 복사",
            SiegePotion.Redraw => "한 장을 새 카드로 교체",
            SiegePotion.RedInk => "하트나 다이아로 변경",
            SiegePotion.BlackInk => "클로버나 스페이드로 변경",
            SiegePotion.Stone => "숫자를 1 올리거나 내림",
            SiegePotion.Oracle => "마지막 카드를 두 후보 중 하나로 교체",
            SiegePotion.Joker => "문양과 숫자 선택",
            _ => ""
        };

        private bool EditingHand => _run?.AwaitingSummon == true && !_run.HasPendingEvent &&
            _turnSlot < 0 && !_guide && !_settings && !_confirmQuit && !_screenRecovery;

        private void ResetSpecialSelection()
        {
            _specialSlot = _specialTarget = _jokerSuit = -1;
            _specialRun = null;
        }

        private bool CancelSpecialSelection()
        {
            if (!EditingHand || _specialSlot < 0) return false;
            ResetSpecialSelection();
            RefreshHand();
            return true;
        }

        private void ConfirmSpecialSummon()
        {
            if (!EditingHand || _specialSlot >= 0 || (Practice && _run.SpecialUsed != SiegePotion.Stone)) return;
            ResetSpecialSelection();
            FinishSpecialReveal();
        }

        private void PickSpecial(int slot)
        {
            if (!EditingHand || _specialSlot >= 0 || _run.SpecialsBlocked || _run.SpecialUsed != SiegePotion.None) return;
            var item = _run.PotionAt(slot);
            if (!SiegeRun.IsSpecial(item) || (Practice && item != SiegePotion.Stone)) return;
            _specialRun = _run;
            _specialWave = _run.Wave;
            _specialSlot = slot;
            _specialTarget = item == SiegePotion.Oracle ? 4 : -1;
            RefreshHand();
        }

        private void ApplySpecial(int choice)
        {
            if (!EditingHand || _specialRun != _run || _specialWave != _run.Wave || _specialTarget < 0) return;
            if (!_run.UseSpecial(_specialSlot, _specialTarget, choice)) return;
            ResetSpecialSelection();
            SaveProgress();
            PlayCardMagic(false);
            _protectUntil = Time.unscaledTime + (Practice ? .46f : .18f);
            _lessonCard=Practice ? 0 : -1;
            try { Redraw(); }
            finally { _lessonCard=-1; }
        }

        private static string SpecialFace(string card) =>
            Symbols[Suits.IndexOf(card[1])] + (card[0] == 'T' ? "10" : card[0].ToString());

        private bool SpecialTargetValid(SiegePotion item, int target)
        {
            if (Practice && target != 0) return false;
            if (item == SiegePotion.Stone)
                return _run.CanUseSpecial(_specialSlot, target, 1) || _run.CanUseSpecial(_specialSlot, target, -1);
            int choices = item switch
            {
                SiegePotion.Copy or SiegePotion.Glove => 5,
                SiegePotion.Redraw => 1,
                SiegePotion.Joker => 52,
                _ => 2
            };
            for (int choice = 0; choice < choices; choice++)
                if (_run.CanUseSpecial(_specialSlot, target, choice)) return true;
            return false;
        }

        private void DrawSpecialHand(RectTransform tray)
        {
            if (_specialRun != _run || _specialWave != _run.Wave || _run.SpecialUsed != SiegePotion.None)
                ResetSpecialSelection();
            _primary = null;
            _table = Node(tray, "Hand", 800, 450, 1600, 900);
            AlignDeal();
            var panel = Pic(_table, "Panel", 800, 448, 1320, 572, "#E6D7FA");
            panel.name = "SpecialHand";
            panel.GetComponent<Image>().raycastTarget = true;
            Pic(panel, null, 660, 286, 1268, 520, "#211833");
            SiegeInlay.Place(panel, SiegeInlay.Motif.Table, 660, 193, 950, 254, Color.white);
            // Leave the rank clear of the centre jewel and its horizontal rule.
            Pic(panel, null, 660, 59, 410, 24, "#211833");
            int rank = _run.Rank;
            Label(_table, Ranks[rank], 800, 218, 650, 58, 38, RankColor(rank), true);
            Label(_table, "5 / 5", 1341, 218, 135, 55, 25, Lilac);
            var item = _specialSlot < 0 ? SiegePotion.None : _run.PotionAt(_specialSlot);
            var used = _run.SpecialUsed;
            _specialAfter = _specialCursor = null;
            bool comparing = _specialTarget >= 0 && (item != SiegePotion.Joker || _jokerSuit >= 0);
            if (comparing && !Practice) DrawSpecialComparison(tray);
            RectTransform aim = null;
            for (int i = 0; i < 5; i++)
                DrawSpecialTarget(item, i, ref aim);

            bool selecting = item != SiegePotion.None;
            bool ready = used != SiegePotion.None;
            string instruction;
            if (ready || _run.SpecialsBlocked)
            {
                instruction = ready ? Practice ? "숫돌    ♠9  →  ♠10" : SpecialName(used) + " 사용 완료" :
                    "이번 라운드 특수 카드 봉인";
                Label(_table, _run.Summons.Count > 1 ? "소환 예정    " + UnitName(_run.Summons[0]) + " · " + UnitName(_run.Summons[1]) :
                    _run.Summons.Count > 0 ? "소환 예정    " + UnitName(_run.Summons[0]) : "",
                    800, 628, 1100, 68, 30);
            }
            else if (!selecting)
            {
                instruction = Practice ? "특수 카드" : "특수 카드 1장 사용 또는 바로 소환";
                DrawSpecialSlots(ref aim);
            }
            else
            {
                instruction = SpecialName(item) + "    " + SpecialEffect(item);
                DrawSpecialChoices(item, ref aim);
            }
            if (comparing && Practice)
                DrawPracticeForecast();
            else
            {
                if (comparing)
                    instruction = SpecialName(item) + (_desktop ? "    마우스를 올리면 비교 · 클릭하면 사용" :
                        "    길게 누르면 비교 · 탭하면 사용");
                Label(_table, instruction, 800, 532, 1190, 58, 29, Gold, true).name = "SpecialStatus";
            }

            if (!Practice)
            {
                if (selecting)
                    ButtonAt(tray, "선택 취소", 229, 816, 278, 98, () => CancelSpecialSelection());
                else ButtonAt(tray, "족보", 229, 816, 232, 98, ShowGuide, true, Gold, 27);
                if (comparing) return;
            }
            if (Practice && !ready)
            {
                SpecialLesson(tray, aim, false);
                return;
            }
            bool confirm = !selecting;
            var submit = _desktop
                ? ButtonAt(tray, "소환 확정", 1432, 825, 263, 101, ConfirmSpecialSummon, confirm, White, 28)
                : TouchAction("소환 확정", ConfirmSpecialSummon, confirm);
            if (confirm)
            {
                SiegeInlay.ActionFace(submit, Ink("#FFB355"), Ink("#FFE393"), Ink("#DA7332"));
                submit.Find("ActionFace").SetAsFirstSibling();
                submit.GetComponentInChildren<TMPro.TMP_Text>().color = Ink("#401C23");
                _primary = submit.GetComponent<SiegeButton>();
                if (_desktop) DealShortcut(submit, 207, 82, "Space");
                if (Practice) aim = submit;
            }
            if (Practice) SpecialLesson(tray, aim, ready);
        }

        private void DrawSpecialTarget(SiegePotion item, int index, ref RectTransform aim)
        {
            float x = 800 + (index - 2) * 183;
            bool selected = index == _specialTarget;
            bool choosingOther = _specialTarget >= 0 && (item is SiegePotion.Copy or SiegePotion.Glove);
            bool targeting = _specialSlot >= 0 && _specialTarget < 0;
            string result = choosingOther ? _run.SpecialPreview(_specialSlot, _specialTarget, index) : null;
            bool valid = targeting ? SpecialTargetValid(item, index) : result != null;
            string card = _run.Cards[index];
            int clan = Suits.IndexOf(card[1]);
            bool mark = Highlight(card);
            int y = selected ? 350 : 361;
            RectTransform border=null;
            if (selected || valid || (_specialSlot < 0 && mark))
            {
                border=Pic(_table, null, x, y, 159, 215, selected ? "#86F1CD" : Gold);
                border.name="RankBorder";
            }
            var face = Pic(_table, "Face", x, y, 148, 204, (targeting || choosingOther) && !valid && !selected ? "#A89CB5" : White);
            if (valid)
            {
                Click(face, (choosingOther ? "SpecialChoice" : "SpecialTarget") + index, () =>
                {
                    if (!EditingHand) return;
                    if (choosingOther) { ApplySpecial(index); return; }
                    _specialTarget = index;
                    RefreshHand();
                });
                if (choosingOther) BindSpecialForecast(face, index, result);
                if (Practice) aim = face;
            }
            string ink = clan is 0 or 2 ? "#A72746" : "#21172E";
            Label(face, card[0] == 'T' ? "10" : card[0].ToString(), 74, 56, 128, 80, 56, ink);
            Label(face, Symbols[clan].ToString(), 74, 144, 127, 87, 67, ink);
            if (result != null)
                Label(_table, SpecialFace(result), x, 487, 168, 38, 24, Gold).name = "SpecialPreview";
            else if (selected) Label(_table, "선택", x, 484, 154, 37, 23, "#86F1CD");
            else if (_specialSlot < 0)
                foreach (var source in _run.SummonCards)
                    if (card == source) { SummonMark(face, 15); break; }
            if (_lessonCard==index) BeginLessonFlip(face,border,true);
        }

        private void DrawSpecialSlots(ref RectTransform aim)
        {
            int count = 0;
            for (int i = 0; i < BeltSize; i++)
                if (SiegeRun.IsSpecial(_run.PotionAt(i))) count++;
            int shown = 0;
            for (int i = 0; i < BeltSize; i++)
            {
                int slot = i;
                var item = _run.PotionAt(i);
                if (!SiegeRun.IsSpecial(item)) continue;
                float x = 800 + (shown++ - (count - 1) * .5f) * 407;
                var box = Pic(_table, "Button", x, 630, 395, 125);
                Click(box, "SpecialSlot" + i, () => PickSpecial(slot), !Practice || item == SiegePotion.Stone);
                Bottle(box, item, 60, 62, 88);
                Label(box, SpecialName(item), 237, 43, 282, 51, 28, SpecialTint(item), true);
                Label(box, SpecialEffect(item), 237, 84, 290, 43, 21, White);
                if (Practice && item == SiegePotion.Stone) aim = box;
            }
            if (count == 0)
                Label(_table, "보유한 특수 카드 없음", 800, 629, 1100, 70, 30, Lilac);
        }

        private void DrawSpecialChoices(SiegePotion item, ref RectTransform aim)
        {
            if (_specialTarget < 0 || item is SiegePotion.Glove or SiegePotion.Copy)
            {
                string prompt = _specialTarget < 0 ? "바꿀 카드를 고르세요." :
                    item == SiegePotion.Glove ? "두 번째 카드를 고르세요." :
                    "숫자를 복사할 카드를 고르세요.";
                if (!Practice) Label(_table, prompt, 800, 629, 1150, 81, 30);
                return;
            }
            if (item == SiegePotion.Joker)
            {
                if (_jokerSuit < 0)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        int suit = i, clan = Suits.IndexOf("hdcs"[i]);
                        var pick = ButtonAt(_table, Symbols[clan].ToString(), 470 + 220*i, 630, 202, 108,
                            () => { _jokerSuit = suit; RefreshHand(); }, true, Tints[clan], 44);
                        pick.name = "JokerSuit" + i;
                    }
                    return;
                }
                for (int i = 0; i < 13; i++)
                {
                    int choice = 13 * _jokerSuit + i;
                    string value = _run.SpecialPreview(_specialSlot, _specialTarget, choice);
                    int clan = Suits.IndexOf("hdcs"[_jokerSuit]);
                    string face = value == null ? SpecialFace("23456789TJQKA"[i].ToString() + "hdcs"[_jokerSuit]) : SpecialFace(value);
                    var pick = Pic(_table, "Button", 800 + (i-6)*95, 630, 91, 110);
                    Click(pick, "SpecialChoice" + choice, () => ApplySpecial(choice), value != null);
                    Label(pick, face, 45, 55, 86, 76, 29, value == null ? "#998BAA" : Tints[clan]);
                    if (value != null) BindSpecialForecast(pick, choice, value);
                }
                return;
            }
            bool single = item == SiegePotion.Redraw || Practice;
            for (int i = 0; i < (single ? 1 : 2); i++)
            {
                int choice = item == SiegePotion.Stone ? (Practice || i == 1 ? 1 : -1) : i;
                string result = _run.SpecialPreview(_specialSlot, _specialTarget, choice);
                string operation = item switch
                {
                    SiegePotion.Stone => choice == 1 ? "+1" : "-1",
                    SiegePotion.Redraw => "교체",
                    SiegePotion.RedInk => i == 0 ? "하트" : "다이아",
                    SiegePotion.BlackInk => i == 0 ? "클로버" : "스페이드",
                    _ => "후보 " + (i+1)
                };
                string preview = result == null ? "사용 불가" : SpecialFace(_run.Cards[_specialTarget]) + " → " + SpecialFace(result);
                var button = ButtonAt(_table, operation + "     " + preview, single ? 800 : 596 + 408*i,
                    630, 384, 108, () => ApplySpecial(choice), result != null, result == null ? Lilac : White, 30);
                button.name = "SpecialChoice" + choice;
                if (Practice) aim = button;
                else if (result != null) BindSpecialForecast(button, choice, result);
            }
        }

        private void DrawPracticeForecast()
        {
            if (!_run.TryPreviewSummons(_specialSlot, _specialTarget, 1, out int rank, out var plan)) return;
            string before = Ranks[_run.Rank] + "   " + UnitName(_run.Summons[0]);
            string after = Ranks[rank] + "   " + UnitName(plan[0]);
            Label(_table, before + "    →    " + after, 800, 532, 1190, 58, 28, Gold).name = "SpecialStatus";
        }

        private void DrawSpecialComparison(RectTransform tray)
        {
            var row = Pic(tray, null, 966, 815, 1152, 140, "#161026F8");
            row.name = "SpecialComparison";
            var before = Node(row, "Before", 278, 70, 540, 136);
            DrawSummonPlan(before, "현재", _run.Rank, _run.Summons, Lilac);
            Label(row, "→", 576, 70, 52, 64, 39, Gold);
            _specialAfter = Node(row, "After", 874, 70, 540, 136);
        }

        private void DrawSummonPlan(RectTransform side, string caption, int rank, IReadOnlyList<string> plan, string tint)
        {
            Label(side, caption + "    " + Ranks[rank], 270, 25, 536, 47, 27, tint, true).name = "ForecastRank";
            // Up to two hand summons plus four distinct bonus monsters. Group copies in first-spawn order.
            var groups = new Dictionary<string, int>();
            foreach (var unit in plan)
                groups[unit] = groups.TryGetValue(unit, out int count) ? count + 1 : 1;
            bool dense = groups.Count > 2;
            int columns = groups.Count > 4 ? 3 : Mathf.Min(2, groups.Count);
            int width = 540 / columns, icon = dense ? 42 : 69;
            int index = 0;
            foreach (var group in groups)
            {
                float x = (index % columns + .5f) * width;
                float y = dense ? 66 + 44 * (index / columns) : 87;
                int offset = columns == 1 ? 120 : width / 2 - icon / 2 - 3;
                Pic(side, "Units/" + group.Key, x - offset, y, icon, icon, White, 0).name = "ForecastIcon";
                string title = UnitName(group.Key) + (group.Value > 1 ? " ×" + group.Value : "");
                Label(side, title, x + icon / 2, y, width - icon - 4, dense ? 43 : 68,
                    columns == 3 ? 19 : dense ? 22 : 25, White).name = "ForecastUnit";
                index++;
            }
        }

        private void BindSpecialForecast(RectTransform pick, int choice, string value)
        {
            var button = pick.GetComponent<SiegeButton>();
            // SiegeButton suppresses a long press on release. A short tap still commits in one action.
            button.InspectOnHold = !_desktop;
            button.Hover = entered => { if (entered && EditingHand) ShowChoice(); };
            if (!_specialCursor) ShowChoice();

            void ShowChoice()
            {
                if (!_specialAfter || (_specialCursor && choice == _forecastChoice)) return;
                if (!_run.TryPreviewSummons(_specialSlot, _specialTarget, choice, out int rank, out var plan)) return;
                _forecastChoice = choice;
                if (!_specialCursor)
                    _specialCursor = Pic(pick, null, 0, 0, 1, 6, "#81F3C0");
                else _specialCursor.SetParent(pick, false);
                _specialCursor.name = "ForecastCursor";
                _specialCursor.sizeDelta = new Vector2(pick.sizeDelta.x - 24, 6);
                _specialCursor.anchoredPosition = Vector2.down * (pick.sizeDelta.y / 2 - 10);
                Clear(_specialAfter);
                string change = SpecialFace(_run.Cards[_specialTarget]) + " → " + SpecialFace(value);
                DrawSummonPlan(_specialAfter, change, rank, plan, "#81F3C0");
            }
        }

        private void SpecialLesson(RectTransform tray, RectTransform aim, bool ready)
        {
            string line = ready ? "로열 플러시 완성!\n‘소환 확정’으로 심연의 군주를 불러 봐!" :
                _specialSlot < 0 ? "♠10만 있으면 로열 플러시야!\n아까 받은 숫돌을 눌러 봐." :
                _specialTarget < 0 ? "맨 왼쪽 ♠9를 골라 봐." : "‘+1’을 눌러 9를 10으로 바꿔 봐!";
            if (!aim) return;
            MarkLesson(aim);
            PracticePrompt(tray, PracticeStage.Special, line, new[] { aim });
        }
    }
}
