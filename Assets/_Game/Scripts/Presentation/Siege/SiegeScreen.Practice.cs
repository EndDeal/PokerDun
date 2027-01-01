using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private RectTransform _practiceCard, _practiceUpgrade, _practiceFight, _practiceRelic;
        private RectTransform _practiceBuy, _practiceSale, _practiceLeave;
        private RectTransform _practiceSkip, _practiceAim, _practicePointers;
        private TextMeshProUGUI _practiceText;
        private SiegePracticeGlove _practiceFinger;
        private bool _skipMove, _skipReserve;
        private int _lessonStep, _practiceAction;

        private static SiegePracticeGlove PracticeGlove(RectTransform parent)
        {
            var glove=Node(parent,"PracticeFinger",0,0,72,80).gameObject.AddComponent<SiegePracticeGlove>();
            glove.raycastTarget=false;
            return glove;
        }

        private void PracticePrompt(RectTransform parent,int step,string message,RectTransform[] choices=null)
        {
            _lessonStep=step;
            _practiceAction=-1;
            _practiceAim=null;
            _practiceSkip=null;
            if (step==1) _skipMove=_skipReserve=false;
            bool market=step>=7;
            int width=market ? 876 : step==5 ? 1080 : 1250;
            int x=market ? 814 : step==5 ? 568 : 800;
            int y=market ? 830 : step==2 ? 819 : step is 3 or 4 ? (_desktop ? 662 : 568) : step==5 ? 824 : 833;
            _coachLine=Node(parent,"Lesson",x,y,width,128);
            SiegeHudInlay.Attach(_coachLine,SiegeHudInlay.Part.Merchant,step);
            string key=step==1 ? "MerchantWave" : "MerchantTalk";
            string portrait="Practice/"+key;
            if (!_sprites.TryGetValue(portrait,out var sprite))
            {
                var pose=Strip(key)[2];
                sprite=Sprite.Create(pose.texture,new Rect(pose.rect.x+7,4,20,20),
                    Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                _sprites.Add(portrait,sprite);
            }
            var cat=Pic(_coachLine,null,73,64,102,102);
            cat.name="PracticeMerchant";
            cat.GetComponent<Image>().sprite=sprite;
            Label(_coachLine,"고양이 보부상",220,42,179,43,26,"#FFD68D");
            Label(_coachLine,step+" / 9",220,86,160,43,27,"#E3D5EB").name="PracticeStep";
            _practiceText=Label(_coachLine,message,(width+313)/2f,64,width-372,98,market ? 34 : 36);
            _practiceText.lineSpacing=4;
            _practiceText.name="FirstHint";
            if (step==4)
            {
                _practiceSkip=ButtonAt(_coachLine,"배치 생략",width-132,64,212,86,SkipPracticeAction,true,Gold,27);
                _practiceSkip.gameObject.SetActive(false);
            }
            _practicePointers=Node(_coachLine,"PracticePointers",width*.5f,64,width,128);
            _practiceFinger=PracticeGlove(_practicePointers);
            // Each opening choice is equally valid. Point at its "선택" label, not its synergy tags.
            if (choices!=null)
            {
                GuideFinger(choices[0],.32f,.5f,-90);
                for (int i=1;i<choices.Length;i++)
                    PracticeGlove(_practicePointers).Follow(choices[i],.32f,.5f,-90);
            }
            RefreshCoach();
        }

        private void PracticeShopPrompt(RectTransform display,RectTransform leave)
        {
            _practiceLeave=leave;
            int step=!_run.BoughtRelic ? 7 : !_run.BoughtPotion ? 8 : 9;
            string line=_practiceSold ? "이제 실전으로 가 보자!" :
                step==9 ? "가방에 든 물약을 눌러서\n팔아 봐!" :
                step==8 ? "이번엔 물약이야!\n병 아래 ‘구매’를 눌러 봐!" :
                "마음에 드는 유물 아래\n‘구매’를 눌러 봐!";
            PracticePrompt(display,step,line);
        }

        private void SkipPracticeAction()
        {
            if (_practiceAction==1) _skipMove=true;
            else if (_practiceAction==2) _skipReserve=true;
            RefreshCoach();
        }

        private void GuideFinger(RectTransform target,float x,float y,float angle)
        {
            if (_practiceAim==target) return;
            _practiceAim=target;
            if (!target) return;
            // Desktop packs the five services next to the Space shortcut. Keep the palm
            // in the narrow gutter so it cannot hide the adjacent heal price.
            if (_desktop && (target==_practiceFight || target==_practiceUpgrade))
            {
                _practiceFinger.rectTransform.sizeDelta=new Vector2(36,40);
                _practiceFinger.Follow(target,target==_practiceFight ? .956f : .91f,.62f,90);
                return;
            }
            _practiceFinger.rectTransform.sizeDelta=new Vector2(72,80);
            _practiceFinger.Follow(target,x,y,angle);
        }

        private void RefreshPracticeTarget()
        {
            if (!_practiceFinger) return;
            switch (_lessonStep)
            {
                case 6: GuideFinger(_practiceRelic,.19f,.17f,-90); break;
                case 7: GuideFinger(_practiceRelic,.08f,.5f,-90); break;
                case 2: GuideFinger(_practiceCard,.52f,.76f,180); break;
                case 3: GuideFinger(_practiceUpgrade,.91f,.63f,113); break;
                case 4: PracticeFormationAction(); break;
                case 5:
                    if (!_practiceDrank) GuideFinger((RectTransform)_bottles[0].transform,.8f,.23f,70);
                    break;
                case 8: GuideFinger(_practiceBuy,.21f,.84f,180); break;
                case 9:
                    if (_practiceSold) GuideFinger(_practiceLeave,.90f,.48f,90);
                    else GuideFinger(_practiceSale,.25f,.5f,-90);
                    break;
            }
            bool show=_practiceAim && _practiceAim.gameObject.activeInHierarchy && _getTip==null;
            if (_practicePointers.gameObject.activeSelf!=show) _practicePointers.gameObject.SetActive(show);
        }

        private void PracticeFormationAction()
        {
            if (_practiceAlly==null || !_actorById.TryGetValue(_practiceAlly.Id,out var actor)) return;
            // The guide is hidden while dragging. Once released, leave the unit and its feet
            // visible and clickable even in the last row of the bridge.
            float lowerY=_desktop ? 662 : 568;
            float feet=PreparationPoint(_practiceAlly.X,_practiceAlly.Y).y;
            float captionY=feet+16>=lowerY-64 ? 195 : lowerY;
            _coachLine.anchoredPosition=new Vector2(0,450-captionY);
            bool safe=!InPracticeBand(_practiceAlly.Y);
            bool reserved=_run.IsPotionReserved(0);
            int action=!safe && !_skipMove ? 1 : !reserved && !_skipReserve ? 2 : 3;
            if (action!=_practiceAction)
            {
                _practiceAction=action;
                _practiceSkip.gameObject.SetActive(action!=3);
                if (action!=3)
                {
                    _practiceSkip.name=action==1 ? "배치 생략" : "예약 생략";
                    _practiceSkip.GetComponentInChildren<TMP_Text>().text=_practiceSkip.name;
                }
                var box=_practiceText.rectTransform;
                box.anchoredPosition=Vector2.right*(action==3 ? 156 : 42);
                box.sizeDelta=new Vector2(action==3 ? 878 : 664,98);
            }
            if (action==1)
            {
                _practiceText.text="붉은 띠를 피해서 유닛을 배치해 봐!";
                GuideFinger(actor.HitArea.rectTransform,.82f,.32f,90);
            }
            else if (action==2)
            {
                _practiceText.text=safe ? "잘 피했어! 이제 안전하다냥!\n수호 물약을 눌러 예약해 봐!" :
                    "수호 물약을 눌러 예약해 봐!";
                GuideFinger((RectTransform)_bottles[0].transform,.8f,.23f,70);
            }
            else
            {
                _practiceText.text=reserved ? "물약 예약 완료! 전투 시작을 눌러 봐." : "이제 전투 시작을 눌러 봐!";
                GuideFinger(_practiceFight,.1f,.56f,-90);
            }
        }
    }
}
