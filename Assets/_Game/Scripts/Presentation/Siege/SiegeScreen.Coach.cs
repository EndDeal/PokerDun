using System.Linq;
using UnityEngine;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private const string CoachKey="PokerDungeon.Siege.Tutorial.v2";
        private bool _coach, _learned;
        private RectTransform _coachLine;
        private bool _practiced;

        private const string PracticeKey="PokerDungeon.Siege.Practice.v1";
        private bool _practiceDone, _practiceSold, _practiceDrank;
        private bool Practice => _run?.IsPractice==true;
        private RectTransform _drinkMark;

        private void FinishPractice()
        {
            if (!Practice || !_run.IsMarket || !_run.BoughtRelic || !_run.BoughtPotion || !_practiceSold) return;
            _practiceDone=true;
            if (!UnityEngine.Application.isBatchMode)
            {
                PlayerPrefs.SetInt(PracticeKey,1);
                PlayerPrefs.Save();
            }
            RememberLesson(true);
            OpenDifficulty();
        }

        private RectTransform MarkLesson(RectTransform target)
        {
            var frame=Node(target,"PracticeTarget",0,0,0,0);
            frame.anchorMin=Vector2.zero;
            frame.anchorMax=Vector2.one;
            frame.offsetMin=new Vector2(-3,-3);
            frame.offsetMax=new Vector2(3,3);
            void Edge(float x,float y,float w,float h)
            {
                var side=Pic(frame,null,0,0,w,h,"#FFE284");
                side.anchorMin=new Vector2(x,y);
                side.anchorMax=new Vector2(w==0 ? 1 : x,h==0 ? 1 : y);
                side.anchoredPosition=Vector2.zero;
            }
            Edge(0,0,0,4);
            Edge(0,1,0,4);
            Edge(0,0,4,0);
            Edge(1,0,4,0);
            return frame;
        }

        private void PracticeLine()
        {
            if (_run.HasPendingEvent || _run.AwaitingSummon) return;
            if (_run.Phase=="draw")
            {
                int n=_run.Cards.Count(c=>c!=null);
                string line=n switch
                {
                    0=>"다섯 장의 조합을 ‘족보’라고 해.\n금테가 있는 첫 카드를 눌러 봐!",
                    1=>"♠는 악마를 불러.\n두 번째 카드도 열어 볼까?",
                    2=>"벌써 ♠가 두 장이야.\n세 번째 카드를 열어 봐!",
                    3=>"족보가 높을수록 강한 친구가 와.\n네 번째 카드를 열어 봐!",
                    _=>"♠가 하나 더 나오면 플러시야.\n마지막 카드를 열어 봐!"
                };
                PracticePrompt(_controls,PracticeStage.Draw,line);
            }
            else if (_run.Phase=="prepare")
                PracticePrompt(_controls,_practiced ? PracticeStage.Formation : PracticeStage.Upgrade,
                    "마력을 쓰면 악마가 더 강해져.\n아래에서 ‘강화’를 눌러 봐!");
            else if (_run.Phase=="battle")
                PracticePrompt(_controls,PracticeStage.Battle,_practiceDrank ?
                    "수호 물약을 썼어! 받는 피해가 줄어들어.\n이제 전투를 지켜보자!" :
                    "전투는 알아서 진행돼.\n수호 물약을 눌러 아군을 지켜 줘!");
        }

        private void RememberLesson(bool done)
        {
            if (_learned==done) return;
            _learned=done;
            if (UnityEngine.Application.isBatchMode) return;
            PlayerPrefs.SetInt(CoachKey,done ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void SkipLesson()
        {
            _coach=false;
            RememberLesson(true);
            Redraw();
        }

        private void LessonStep(RectTransform parent,int step,string message,float y,bool skip=true)
        {
            int width=skip ? 932 : 742;
            _coachLine=Node(parent,"Lesson",800,y,width,67);
            SiegeHudInlay.Attach(_coachLine,SiegeHudInlay.Part.Hint);
            Label(_coachLine,step+" / 7",60,33,97,46,22,Gold);
            Label(_coachLine,message,429,33,600,53,25,White).name="FirstHint";
            if (skip)
            {
                var stop=Pic(_coachLine,null,827,33,192,62,"#3B2C4C");
                Click(stop,"안내 건너뛰기",SkipLesson);
                Label(stop,"건너뛰기",96,31,172,49,23,"#E3D5EB");
            }
        }

        private void CoachLine()
        {
            // Those two panels supply their own prompt and selected target.
            if (_run.HasPendingEvent || _run.AwaitingSummon) return;
            if (Practice) { PracticeLine(); return; }
            if (_run.Wave!=1 || _run.Phase is not ("draw" or "prepare" or "battle")) return;
            if (_run.Phase=="draw")
            {
                int count=_run.Cards.Count(c=>c!=null);
                string message=count switch
                {
                    0 => "카드를 눌러 한 장씩 열어 보세요.",
                    1 => "한 장 더 열면 족보가 어떻게 바뀔까요?",
                    2 => "마름모가 붙은 카드의 문양이 종족을 정해요.",
                    3 => "족보가 높을수록 강한 몬스터가 나와요.",
                    _ => "마지막 카드를 열면 소환이 시작돼요."
                };
                LessonStep(_controls,count==0 ? 2 : 3,message,810);
            }
            else if (_run.Phase=="prepare")
            {
                bool spent=_practiced || _run.Levels.Any(l=>l>0);
                LessonStep(_controls,spent ? 5 : 4,spent ?
                    "아군을 끌어 옮기고 물약을 눌러 예약하세요." : "마력을 써서 소환한 종족을 강화해 보세요.",178);
            }
            else
            {
                LessonStep(_controls,6,"자동 전투 중에도 물약을 쓸 수 있어요.",849,false);
                _coachLine.localScale=Vector3.one*.85f;
            }
            RefreshCoach();
        }

        private void RefreshCoach()
        {
            if (!_coachLine || _run==null) return;
            if ((_run.HasPendingEvent || _run.AwaitingSummon) &&
                (!Practice || _lessonStep is not (PracticeStage.Event or PracticeStage.Special)))
            {
                if (_coachLine.gameObject.activeSelf) _coachLine.gameObject.SetActive(false);
                return;
            }
            if (Practice)
            {
                bool active=!DraggingArmy && !ShowingHand && !_announcement && !_paused && !_settings &&
                    !_guide && !_saleConfirm && _focus<0;
                if (_coachLine.gameObject.activeSelf!=active) _coachLine.gameObject.SetActive(active);
                if (active) RefreshPracticeTarget();
                return;
            }
            if (_run.Phase=="offer") return;
            bool visible=!DraggingArmy && _turnSlot<0 && !_announcement && !_paused && _focus<0 && !_settings && !_guide
                && (_run.Phase!="battle" || !_run.CrownActive);
            if (_coachLine.gameObject.activeSelf!=visible) _coachLine.gameObject.SetActive(visible);
        }
    }
}
