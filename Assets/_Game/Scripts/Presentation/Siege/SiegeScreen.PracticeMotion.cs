using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private CanvasGroup _lessonWords, _lessonHands, _lessonExit;
        private SiegePracticeSpotlight _lessonSpot;
        private float _wordsAt, _handsAt, _exitTime;
        private IReadOnlyList<RectTransform> _lessonChoices;
        private RectTransform _lessonFront, _lessonBack;
        private float _flipTime;
        private int _lessonCard=-1;

        // These three small controls are easy to miss. Leave all alternatives and the battlefield
        // equally visible during the other steps, especially while moving a unit.
        private bool SpotlightStep => _lessonStep switch
        {
            PracticeStage.Special => _specialSlot<0 && _run.SpecialUsed==SiegePotion.None,
            PracticeStage.Upgrade => true,
            PracticeStage.Sell => !_practiceSold,
            _ => false
        };

        private void IntroduceLesson(IReadOnlyList<RectTransform> choices)
        {
            _lessonChoices=choices;
            _lessonWords=_practiceText.gameObject.AddComponent<CanvasGroup>();
            _lessonHands=_practicePointers.gameObject.AddComponent<CanvasGroup>();
            _lessonSpot=null;
            if (SpotlightStep && _practiceAim)
            {
                var shade=Node(_coachLine,"LessonShade",_coachLine.sizeDelta.x*.5f,64,5600,3600);
                shade.SetAsFirstSibling();
                _lessonSpot=shade.gameObject.AddComponent<SiegePracticeSpotlight>();
                _lessonSpot.Follow(_practiceAim);
            }
            CueLesson();
        }

        private void CueLesson()
        {
            float lead=_lessonStep switch
            {
                PracticeStage.Buy when _turningCount>0 => ShopTurnSeconds,
                PracticeStage.Draw when _dealing => .32f,
                PracticeStage.Sell => .22f,
                _ when _lessonFront => .26f,
                _ => 0
            };
            _wordsAt=Time.unscaledTime+lead;
            _handsAt=_wordsAt+.20f;
            // Only the new action has a guard. Back, settings, tips and the skip options keep working.
            if (_lessonChoices!=null)
            {
                for (int i=0;i<_lessonChoices.Count;i++) GuardNextHint(_lessonChoices[i]);
            }
            else GuardNextHint(_practiceAim);
            AnimateLessonHint();
        }

        private void GuardNextHint(RectTransform target)
        {
            if (!target || _lessonStep==PracticeStage.Battle) return;
            var button=target.GetComponentInParent<SiegeButton>();
            if (button) button.EarliestPress=Mathf.Max(button.EarliestPress,_handsAt);
        }

        private void AnimateLessonHint()
        {
            if (!_lessonWords || !_lessonHands || !_coachLine || !_coachLine.gameObject.activeInHierarchy) return;
            float now=Time.unscaledTime;
            float words=Mathf.SmoothStep(0,1,(now-_wordsAt)/.16f);
            float hands=Mathf.SmoothStep(0,1,(now-_handsAt)/.14f);
            if (_lessonWords.alpha!=words) _lessonWords.alpha=words;
            if (_lessonHands.alpha!=hands) _lessonHands.alpha=hands;
            if (_lessonSpot)
            {
                // The owner's dialogue and pointers are later siblings and stay bright.
                float alpha=_getTip==null ? .48f*words : 0;
                if (_lessonSpot.color.a!=alpha) _lessonSpot.color=new Color(.018f,.011f,.039f,alpha);
            }
        }

        // The run has already accepted the choice. Keep its original art briefly, then redraw once.
        // No delayed inventory action can fire if the player leaves or opens settings.
        private bool ShowLessonPickup(int relic=-1,int picked=0)
        {
            if (!Practice || !_dialog || !_practiceText || _lessonChoices==null || _lessonExit) return false;
            bool gift=relic<0;
            if (gift ? _lessonStep!=PracticeStage.Event :
                _lessonStep is not (PracticeStage.Opening or PracticeStage.Reward)) return false;
            HideTip();
            _lessonExit=_dialog.gameObject.AddComponent<CanvasGroup>();
            _lessonExit.blocksRaycasts=false;
            _exitTime=0;
            _lessonHands.alpha=0;
            _lessonWords.alpha=1;
            _practiceText.text=gift ? "숫돌은 가방에 넣어 뒀어!" : Names[relic]+" 획득!";
            _practiceText.color=Ink(Gold);
            for (int i=0;i<_lessonChoices.Count;i++)
            {
                var target=_lessonChoices[i];
                if (!target) continue;
                if (i!=picked)
                {
                    target.parent.gameObject.AddComponent<CanvasGroup>().alpha=.48f;
                    continue;
                }
                var label=target.GetComponentInChildren<TMP_Text>();
                if (label) label.text="획득 완료";
            }
            return true;
        }

        private bool AdvanceLesson()
        {
            if (_lessonExit)
            {
                _exitTime+=Mathf.Min(.075f,Time.unscaledDeltaTime);
                _lessonExit.alpha=1-Mathf.SmoothStep(0,1,(_exitTime-.40f)/.18f);
                if (_exitTime>=.58f) Redraw();
                return true;
            }
            if (_lessonFront) AdvanceLessonFlip();
            AnimateLessonHint();
            return false;
        }

        private void BeginLessonFlip(RectTransform face,RectTransform border,bool stone)
        {
            var parent=(RectTransform)face.parent;
            var size=face.sizeDelta;
            _lessonFront=Node(parent,"LessonFace",0,0,size.x,size.y);
            _lessonFront.anchoredPosition=face.anchoredPosition;
            if (border)
            {
                border.SetParent(_lessonFront,false);
                border.anchoredPosition=Vector2.zero;
            }
            face.SetParent(_lessonFront,false);
            face.anchoredPosition=Vector2.zero;
            _lessonFront.localScale=new Vector3(0,1,1);
            _lessonBack=Node(parent,"LessonCover",0,0,size.x,size.y);
            _lessonBack.anchoredPosition=_lessonFront.anchoredPosition;
            if (stone)
            {
                var nine=Pic(_lessonBack,"Face",74,102,148,204);
                Label(nine,"9",74,56,128,80,56,"#21172E");
                Label(nine,"♠",74,144,127,87,67,"#21172E");
            }
            else CosmeticBack(_lessonBack,EquippedBack,74,104,148,208);
            _flipTime=0;
        }

        private void AdvanceLessonFlip()
        {
            _flipTime+=Mathf.Min(.07f,Time.unscaledDeltaTime);
            if (_lessonBack)
            {
                float close=Mathf.SmoothStep(0,1,_flipTime/.12f);
                _lessonBack.localScale=new Vector3(1-close,1,1);
                if (close<1) return;
                Destroy(_lessonBack.gameObject);
                _lessonBack=null;
            }
            float open=Mathf.SmoothStep(0,1,(_flipTime-.12f)/.18f);
            _lessonFront.localScale=new Vector3(open,1+.05f*(1-open),1);
            if (open>=1) _lessonFront=null;
        }
    }
}
