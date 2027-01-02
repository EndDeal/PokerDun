using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        // The event and the special-card tray draw their own, single-action prompts.
        private enum PracticeStage
        {
            Opening=1, Event, Draw, Special, Upgrade, Formation, Battle, Reward, ShopRelic, Buy, Sell
        }

        private RectTransform _practiceCard, _practiceUpgrade, _practiceFight;
        private RectTransform _practiceBuy, _practiceSale, _practiceLeave;
        private RectTransform _practiceSkip, _practiceAim, _practicePointers;
        private TextMeshProUGUI _practiceText;
        private SiegePracticeGlove _practiceFinger;
        private bool _skipMove, _skipReserve;
        private PracticeStage _lessonStep;
        private int _practiceAction;

        private static SiegePracticeGlove PracticeGlove(RectTransform parent)
        {
            var glove=Node(parent,"PracticeFinger",0,0,72,80).gameObject.AddComponent<SiegePracticeGlove>();
            glove.raycastTarget=false;
            return glove;
        }

        private void PracticePrompt(RectTransform parent,PracticeStage step,string message,
            IReadOnlyList<RectTransform> choices=null)
        {
            _lessonStep=step;
            _practiceAction=-1;
            _practiceAim=null;
            _practiceSkip=null;
            if (step==PracticeStage.Opening) _skipMove=_skipReserve=false;
            bool market=step is PracticeStage.ShopRelic or PracticeStage.Buy or PracticeStage.Sell;
            int width=market ? 876 : step==PracticeStage.Battle ? 1080 : step==PracticeStage.Special ? 1140 : 1250;
            int x=market ? 814 : step==PracticeStage.Battle ? 568 : step==PracticeStage.Special ? 670 : 800;
            int y=market ? 830 : step switch
            {
                PracticeStage.Draw=>819,
                PracticeStage.Special=>815,
                PracticeStage.Upgrade or PracticeStage.Formation=>_desktop ? 662 : 568,
                PracticeStage.Battle=>824,
                _=>833
            };
            _coachLine=Node(parent,"Lesson",x,y,width,128);
            int number=(int)step, total=(int)PracticeStage.Sell;
            if (!_run.Adventures)
            {
                number-=step==PracticeStage.Opening ? 0 : step==PracticeStage.Draw ? 1 : 2;
                total-=2;
            }
            SiegeHudInlay.Attach(_coachLine,SiegeHudInlay.Part.Merchant,number,total);
            string key=step==PracticeStage.Opening ? "MerchantWave" : "MerchantTalk";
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
            Label(_coachLine,$"{number} / {total}",220,86,160,43,27,"#E3D5EB").name="PracticeStep";
            _practiceText=Label(_coachLine,message,(width+313)/2f,64,width-372,98,market ? 34 : 36);
            _practiceText.lineSpacing=4;
            _practiceText.name="FirstHint";
            if (step==PracticeStage.Formation)
            {
                _practiceSkip=ButtonAt(_coachLine,"배치 생략",width-132,64,212,86,SkipPracticeAction,true,Gold,27);
                _practiceSkip.gameObject.SetActive(false);
            }
            _practicePointers=Node(_coachLine,"PracticePointers",width*.5f,64,width,128);
            _practiceFinger=PracticeGlove(_practicePointers);
            // Only action areas from this step participate. A disabled or sold item
            // must never inherit another item's glove after the dialog is rebuilt.
            if (choices!=null) PointToPracticeChoices(choices);
            _lessonWords=null;
            RefreshCoach();
            IntroduceLesson(choices);
        }

        private void PointToPracticeChoices(IReadOnlyList<RectTransform> choices)
        {
            for (int i=0;i<choices.Count;i++)
            {
                var target=choices[i];
                if (!target) continue;
                var glove=_practiceAim ? PracticeGlove(_practicePointers) : _practiceFinger;
                if (!_practiceAim) _practiceAim=target;
                // The market is denser. Leave room for the price, discount and
                // neighbouring items, including when a desktop card grows on hover.
                if (_lessonStep==PracticeStage.Buy)
                {
                    glove.rectTransform.sizeDelta=new Vector2(50,56);
                    glove.Follow(target,.14f,.85f,180);
                }
                else if (_lessonStep is PracticeStage.ShopRelic or PracticeStage.Sell)
                {
                    glove.rectTransform.sizeDelta=new Vector2(50,56);
                    glove.Follow(target,_lessonStep==PracticeStage.Sell ? .24f : .05f,.5f,-90);
                }
                else if (_lessonStep==PracticeStage.Special)
                {
                    // Keep the palm off the selected number and the next card.
                    if (_run.SpecialUsed!=SiegePotion.None)
                    {
                        glove.rectTransform.sizeDelta=new Vector2(50,56);
                        glove.Follow(target,.86f,.5f,90);
                    }
                    else glove.Follow(target,.07f,.5f,-90);
                }
                else glove.Follow(target,_lessonStep==PracticeStage.Event ? .12f : .32f,.5f,-90);
            }
        }

        private void PracticeShopPrompt(RectTransform display,RectTransform leave,RectTransform[] relics)
        {
            _practiceLeave=leave;
            if (!_run.BoughtRelic)
                PracticePrompt(display,PracticeStage.ShopRelic,"다섯 라운드마다 찾아올게.\n마력으로 유물을 하나 사 봐!",relics);
            else if (!_run.BoughtPotion)
                PracticePrompt(display,PracticeStage.Buy,"유물은 하나만 살 수 있어.\n이번엔 물약 한 병 사 볼까?",_practiceBuys);
            else if (!_practiceSold)
                PracticePrompt(display,PracticeStage.Sell,"방금 산 물약을 팔아 보자.\n가방에서 물약을 눌러 봐!",_practiceSales);
            else PracticePrompt(display,PracticeStage.Sell,"이제 실전으로 가 보자!");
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
                case PracticeStage.Draw: GuideFinger(_practiceCard,.52f,.76f,180); break;
                case PracticeStage.Upgrade: GuideFinger(_practiceUpgrade,.91f,.63f,113); break;
                case PracticeStage.Formation: PracticeFormationAction(); break;
                case PracticeStage.Battle:
                    if (!_practiceDrank) GuideFinger((RectTransform)_bottles[0].transform,.8f,.23f,70);
                    break;
                case PracticeStage.Sell:
                    if (_practiceSold) GuideFinger(_practiceLeave,.90f,.48f,90);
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
            bool changed=action!=_practiceAction;
            if (changed)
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
                _practiceText.text="검기가 날아와!\n아군을 끌어 붉은 띠 밖에 배치해 봐.";
                GuideFinger(actor.HitArea.rectTransform,.82f,.32f,90);
            }
            else if (action==2)
            {
                _practiceText.text=safe ? "여긴 안전해!\n위쪽 수호 물약을 눌러 예약해 봐." :
                    "위쪽 수호 물약을 눌러 예약해 봐.";
                GuideFinger((RectTransform)_bottles[0].transform,.8f,.23f,70);
            }
            else
            {
                _practiceText.text=reserved ? "예약 완료! 시작하자마자 쓸게.\n‘전투 시작’을 눌러 봐!" :
                    "물약은 싸우는 중에도 쓸 수 있어.\n‘전투 시작’을 눌러 봐!";
                GuideFinger(_practiceFight,.1f,.56f,-90);
            }
            if (changed && _lessonWords) CueLesson();
        }
    }
}
