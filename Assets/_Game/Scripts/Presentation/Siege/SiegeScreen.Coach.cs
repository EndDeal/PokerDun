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
            if (_run.Wave!=1 || _run.Phase is not ("draw" or "prepare" or "battle")) return;
            if (_run.Phase=="draw")
            {
                int count=_run.Cards.Count(c=>c!=null);
                string message=count switch
                {
                    0 => "뒷면을 눌러 카드 한 장 공개",
                    1 => "한 장 더 열어 족보 변화 확인",
                    2 => "금색 카드의 문양으로 소환 종족 결정",
                    3 => "높은 족보일수록 강한 몬스터 소환",
                    _ => "마지막 카드를 열면 소환 시작"
                };
                LessonStep(_controls,count==0 ? 2 : 3,message,810);
            }
            else if (_run.Phase=="prepare")
            {
                bool spent=_practiced || _run.Levels.Any(l=>l>0);
                LessonStep(_controls,spent ? 5 : 4,spent ?
                    "아군을 끌어 배치하고 전투 시작" : "소환한 종족의 강화 비용을 눌러 마력 사용",178);
            }
            else
            {
                LessonStep(_controls,6,"자동 전투 중 마왕성 체력 옆 물약을 눌러 사용",849,false);
                _coachLine.localScale=Vector3.one*.85f;
            }
            RefreshCoach();
        }

        private void RefreshCoach()
        {
            if (!_coachLine || _run.Phase=="offer") return;
            bool visible=!DraggingArmy && !_announcement && !_paused && _focus<0 && !_settings && !_guide
                && (_run.Phase!="battle" || !_run.CrownActive);
            if (_coachLine.gameObject.activeSelf!=visible) _coachLine.gameObject.SetActive(visible);
        }
    }
}
