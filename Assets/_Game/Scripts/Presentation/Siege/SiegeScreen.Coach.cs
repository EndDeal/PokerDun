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
            if (_run.Phase=="draw")
            {
                int n=_run.Cards.Count(c=>c!=null);
                string line=n switch
                {
                    0=>"금테 카드를 눌러 봐!",
                    1=>"♠는 악마를 불러. 다음 카드도 열어 봐!",
                    2=>"같은 문양을 모으자. 한 장 더!",
                    3=>"숫자가 이어지네! 다음 카드를 열어 봐.",
                    _=>"마지막 카드를 눌러 족보를 완성해 봐!"
                };
                PracticePrompt(_controls,2,line);
            }
            else if (_run.Phase=="prepare")
                PracticePrompt(_controls,_practiced ? 4 : 3,"아래에서 강화를 눌러 봐!");
            else if (_run.Phase=="battle")
                PracticePrompt(_controls,5,_practiceDrank ?
                    "수호 물약을 썼어! 전투를 지켜봐." : "수호 물약을 눌러 아군을 지켜 줘!");
            RefreshCoach();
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
            _coachLine=Pic(parent,null,800,y,width,67,"#160F24F4");
            _coachLine.name="Lesson";
            Pic(_coachLine,null,4,33,4,64,"#FFCB70");
            Label(_coachLine,step+" / 7",60,33,97,46,22,Gold);
            Pic(_coachLine,null,118,33,2,30,"#876184");
            Label(_coachLine,message,429,33,600,53,25,White).name="FirstHint";
            if (skip)
            {
                var stop=Pic(_coachLine,null,827,33,192,62,"#372A4D");
                Click(stop,"안내 건너뛰기",SkipLesson);
                Label(stop,"건너뛰기",96,31,172,49,23,Lilac);
            }
        }

        private void CoachLine()
        {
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
            if (!_coachLine) return;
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
