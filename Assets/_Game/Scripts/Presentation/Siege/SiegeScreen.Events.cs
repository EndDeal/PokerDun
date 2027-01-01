using System.Collections;
using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;
using Token = PokerDungeon.Presentation.Siege.SiegeEventToken;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        // Only the illustration survives a redraw. Costs, outcomes and rewards belong to SiegeRun.
        private string _encounterCaption;
        private int _encounterChoice, _brewSlot;
        private SiegePotion _encounterCard;

        private void DrawAdventureEvent()
        {
            Shade();
            var page=Node(_modal,"AdventureEvent",800,450,1600,900);
            Dialog(page,1);
            if (_desktop || !Practice) Gear(_modal,1535,56);
            bool resolved=_eventResult!=null;
            int id=resolved ? _eventShownId : _run.PendingEvent;
            string accent=id<7 ? "#98EBC1" : id<13 ? "#FF9E94" : "#E0B4FF";
            if (!resolved)
            {
                _encounterCaption=_run.EventTitle;
                _encounterChoice=-1;
                _encounterCard=SiegePotion.None;
                _brewSlot=-1;
                if (id==17)
                {
                    for (int i=0;i<BeltSize;i++)
                    {
                        var item=_run.PotionAt(i);
                        if (item==SiegePotion.None || SiegeRun.IsSpecial(item)) continue;
                        _brewSlot=i;
                        break;
                    }
                }
            }
            if (Practice)
            {
                EventLesson(page);
                return;
            }

            // A full three-card offer keeps the same amount of space per description.
            // Only the visitor's stage shortens to make room for the way out.
            bool gifts=!resolved && _run.EventChoices==4 && id is 1 or 2;
            int header=gifts ? 94 : 108;
            Pic(page,"Panel",800,450,1390,824);
            var ribbon=Node(page,"EventType",292,header,236,64);
            SiegeInlay.Ribbon(ribbon,Ink(id<7 ? "#174535" : id<13 ? "#58283D" : "#452953"),Ink(accent));
            Token.Put(ribbon,Token.Shape.Coin,50,32,34);
            Label(ribbon,"운 시험",139,32,146,52,29,accent,true);
            Label(page,_encounterCaption ?? "특별 이벤트",800,header,740,74,46,Gold,true).name="EventTitle";
            _mana=ManaLabel(page,1307,header,_run.Mana);
            EventVisitor(page,id,accent,resolved,gifts);
            if (resolved)
            {
                EventOutcome(page,id);
                return;
            }

            int count=_run.EventChoices;
            bool separateExit=count==4;
            int columns=separateExit ? 3 : count;
            float width=columns==3 ? 406 : 536;
            for (int i=0;i<columns;i++)
                EventOffer(page,id,i,800+(i-(columns-1)*.5f)*(width+38),width,separateExit && !gifts,gifts,accent);
            if (separateExit)
                EventButton(page,"EventChoice3",_run.EventChoiceTitle(3),800,gifts ? 791 : 765,416,100,
                    ()=>PickEncounter(3),_run.CanResolveEvent(3),true);
        }

        private void EventLesson(RectTransform page)
        {
            Label(page,"첫 번째 이벤트",800,91,1050,88,46,Gold,true).name="EventTitle";
            var card=Pic(page,"RelicFrame",800,427,474,566);
            Label(card,"특수 카드",237,85,380,60,34,Lilac,true);
            Halo(card,237,238,414,302,"#DAADFF9A");
            SiegeInlay.Place(card,SiegeInlay.Motif.Relic,237,236,300,96,Ink(Gold));
            Bottle(card,SiegePotion.Stone,237,236,175);
            Label(card,"숫돌",237,379,358,68,42,Gold,true);
            var button=EventButton(card,"EventChoice0",_run.EventChoiceTitle(0),237,475,376,110,
                ()=>PickEncounter(0),_run.CanResolveEvent(0));
            PracticePrompt(page,PracticeStage.Event,
                _run.EventPrompt,new[]{button});
        }

        private void PickEncounter(int choice)
        {
            if (!ShowingAdventure || _eventResult!=null || !_run.CanResolveEvent(choice)) return;
            _encounterChoice=choice;
            if (Practice || choice < _run.EventChoices-1) _encounterCard=_run.EventCard(choice);
            _protectUntil=Time.unscaledTime+.20f;
            ChooseAdventureEvent(choice);
        }

        private RectTransform EventButton(RectTransform parent,string key,string text,float x,float y,
            float width,float height,System.Action action,bool can,bool secondary=false)
        {
            var face=Pic(parent,"Button",x,y,width,height);
            Click(face,key,action,can);
            var press=face.GetComponent<SiegeButton>();
            // Do not arm a second finger that was still pressing the previous overlay.
            press.EarliestPress=Mathf.Max(press.EarliestPress,Time.unscaledTime+.18f);
            bool gold=can && !secondary;
            if (gold)
            {
                SiegeInlay.ActionFace(face,Ink("#FFB355"),Ink("#FFE393"),Ink("#DA7332"));
                press.targetGraphic=face.GetComponentInChildren<SiegeInlay>();
            }
            var label=Label(face,text,width*.5f,height*.5f,width-46,height-25,
                text.Length>10 ? 27 : 32,gold ? "#3C1D24" : can ? White : "#C5AFCA",true);
            label.name="EventAction";
            label.lineSpacing=1;
            label.textWrappingMode=TextWrappingModes.Normal;
            return face;
        }

        private void EventVisitor(RectTransform page,int id,string accent,bool resolved,bool gifts)
        {
            // Crop the imported texture itself, also when a platform downsamples the skyline.
            int cy=gifts ? 207 : 258, span=gifts ? 141 : 194;
            string key=gifts ? "VisitorSkyLow" : "VisitorSky";
            if (!_sprites.TryGetValue(key,out var sky))
            {
                var court=Art("BattleCourt").texture;
                int height=Mathf.Clamp(Mathf.RoundToInt(court.width*span/1270f),1,court.height);
                sky=Sprite.Create(court,new Rect(0,court.height-height,court.width,height),Vector2.one*.5f,
                    100,0,SpriteMeshType.FullRect);
                _sprites.Add(key,sky);
            }
            Pic(page,null,800,cy,1276,span+6,"#BC815C");
            Pic(page,key,800,cy,1270,span,"#B69DC1");
            var quote=Node(page,"EventSpeech",922,cy,1002,gifts ? 133 : 170);
            SiegeInlay.Ribbon(quote,Ink("#20182FF9"),Ink(accent));
            (string name,Token.Shape? role)=id switch
            {
                1 or 4 or 11 or 14=>("고양이 보부상",(Token.Shape?)null),
                7 or 13 or 15 or 20=>("고블린 도박사",Token.Shape.Goblin),
                5 or 8 or 12 or 17 or 19=>("까마귀 마녀",Token.Shape.Witch),
                0 or 3 or 9=>("해골 집사",Token.Shape.Steward),
                _=>("가면 쓴 마술사",Token.Shape.Magician)
            };
            int side=gifts ? 132 : 180;
            Halo(page,296,cy,244,side,accent+"9F");
            RectTransform portrait;
            if (role.HasValue) portrait=Token.Put(page,role.Value,296,cy+3,side);
            else
            {
                // Same crop as the merchant's lesson portrait, also available before any practice run.
                if (!_sprites.TryGetValue("Practice/MerchantTalk",out var cat))
                {
                    var pose=Strip("MerchantTalk")[2];
                    cat=Sprite.Create(pose.texture,new Rect(pose.rect.x+7,4,20,20),
                        Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                    _sprites.Add("Practice/MerchantTalk",cat);
                }
                portrait=Pic(page,"Practice/MerchantTalk",296,cy,side,side);
            }
            portrait.name="EventVisitor";
            Label(quote,name,501,gifts ? 27 : 39,620,gifts ? 38 : 48,gifts ? 25 : 27,accent).name="VisitorName";
            var words=Label(quote,resolved ? _eventResult : _run.EventPrompt,501,gifts ? 83 : 103,948,gifts ? 84 : 102,
                resolved ? 34 : gifts ? 30 : 32,resolved && _eventPositive ? Gold : White);
            words.textWrappingMode=TextWrappingModes.Normal;
            words.lineSpacing=4;
            words.name=resolved ? "EventResult" : "EventPrompt";
        }

        private void EventOffer(RectTransform page,int id,int index,float x,float width,bool compact,bool gifts,string accent)
        {
            int relic=_run.EventRelic(index);
            SiegePotion item=_run.EventCard(index);
            bool can=_run.CanResolveEvent(index);
            bool decline=index==_run.EventChoices-1;
            float h=compact ? 318 : 438;
            float mid=width*.5f;
            var frame=Pic(page,"RelicFrame",x,(gifts ? 293 : 378)+h*.5f,width,h,can ? "#FFFFFF" : "#BFB6C6");
            frame.name="EventOffer"+index;
            string title=_run.EventChoiceTitle(index);
            string detail=_run.EventChoiceDetail(index);
            bool reward=relic>=0 || item!=SiegePotion.None;
            string tint=relic>=0 ? GradeColors[RelicGrade(relic)] :
                item!=SiegePotion.None ? PotionTint(item) : decline ? Lilac : accent;
            float iy=compact ? 83 : reward ? 87 : 115;
            Halo(frame,mid,iy,318,iy*2,tint+"75");
            SiegeInlay.Place(frame,SiegeInlay.Motif.Relic,mid,iy,272,96,Ink(tint));
            var art=Node(frame,"EventIllustration",mid,iy,120,120);
            if (reward)
            {
                bool special=SiegeRun.IsSpecial(item);
                string name=relic>=0 ? Names[relic] : PotionName(item);
                if (relic>=0) Pic(art,Icon(relic),60,60,100,100);
                else Bottle(art,item,60,60,106);
                Label(frame,name,mid,164,width-48,55,32,tint,true).name="GiftName";
                if (string.IsNullOrEmpty(detail))
                    detail=relic>=0 ? RelicCopy(relic) : special ? SpecialEffect(item) : PotionSummary(item);
            }
            else EventEmblem(art,id,index,decline,false);
            if (!can && id is 13 or 16) title="마력 부족";
            var copy=Label(frame,detail,mid,compact ? 160 : reward ? 252 : 241,
                width-50,compact ? 66 : reward ? 128 : 134,compact ? 24 : reward ? 25 : width<430 ? 27 : 30,
                can ? White : "#FFAEA6");
            copy.name="EventDetail";
            copy.lineSpacing=3;
            copy.textWrappingMode=TextWrappingModes.Normal;
            var button=EventButton(frame,"EventChoice"+index,title,mid,h-76,width-62,100,
                ()=>PickEncounter(index),can,decline);
            if (_desktop && can)
                button.GetComponent<SiegeButton>().Hover=over=>
                {
                    if (art) art.localScale=Vector3.one*(over ? 1.1f : 1);
                };
        }

        private void EventEmblem(RectTransform at,int id,int choice,bool declined,bool result)
        {
            if (declined)
            {
                Token.Put(at,Token.Shape.Exit,60,60,100);
                return;
            }
            if (result && id<7 && !_eventPositive)
            {
                // Never display a gift as received when its roll failed.
                Label(at,"꽝",60,60,152,102,54,Lilac,true).name="NoPrize";
                return;
            }
            if (result && id is >=7 and <=12 && _eventPositive)
            {
                Pic(at,"Mana",60,60,108,108);
                return;
            }
            if (result && _run.EventRewardRelic>=0)
            {
                Pic(at,Icon(_run.EventRewardRelic),60,60,120,120);
                return;
            }
            if (result && _run.EventRewardUnit!=null)
            {
                Pic(at,"Units/"+_run.EventRewardUnit,60,60,160,160,"#FFFFFF",0);
                return;
            }
            if (result && _encounterCard!=SiegePotion.None)
            {
                Bottle(at,_encounterCard,60,60,122);
                return;
            }
            if (id==20)
            {
                if (!result) Token.Put(at,Token.Shape.Cup,60,60,94);
                else if (_eventPositive) Pic(at,"Mana",60,60,96,96);
                else Label(at,"텅!",60,60,142,90,44,Lilac,true);
            }
            else if (id is 6 or 19)
                Token.Put(at,Token.Shape.Egg,60,60,110);
            else if (id==14 && !result)
                Pic(at,null,60,60,156,156).GetComponent<Image>().sprite=Strip("RewardChest")[0];
            else if ((id==14 && !_eventPositive) || id==7)
                Pic(at,"Units/knight",60,60,142,142,"#FFFFFF",0);
            else if (id==21 && !result)
                DrawCosmeticBack(at,EquippedBack,60,60,82,116);
            else if (id==17)
            {
                if (_brewSlot>=0) Bottle(at,_run.PotionAt(_brewSlot),60,60,104);
                else Pic(at,"MerchantSeal",60,60,104,104,"#968796");
            }
            else if ((id==0 && choice==0) || id is 8 or 9 || (id==10 && choice==1))
                Token.Put(at,Token.Shape.Heart,60,60,100);
            else if (id is 13 or 15 or 18)
                Token.Put(at,Token.Shape.Coin,60,60,104);
            else if (id is 4 or 11)
                Pic(at,"MerchantSeal",60,60,102,102);
            else if (id is 5 or 10 || (id==21 && !_eventPositive))
                Token.Put(at,Token.Shape.Blades,60,60,104);
            else if (id is 12 or 16)
                Pic(at,"CodexBook",60,60,110,110);
            else Pic(at,"Mana",60,60,108,108);
        }

        private void EventOutcome(RectTransform page,int id)
        {
            string tint=_eventPositive ? Gold : id<7 ? Lilac : "#FFA89C";
            bool brew=id==17 && _brewSlot>=0;
            int relic=_run.EventRewardRelic;
            bool details=brew || relic>=0 || (_eventPositive && _encounterCard!=SiegePotion.None);
            var arts=Node(page,"EventOutcome",800,details ? 461 : 524,120,120);
            var halo=Halo(arts,60,60,594,280,tint+"94");
            SiegeInlay.Place(arts,SiegeInlay.Motif.Relic,60,60,268,94,Ink(tint));
            var item=Node(arts,"EventReward",60,60,120,120);
            EventEmblem(item,id,_encounterChoice,false,true);
            bool cup=id==20;
            var cover=cup ? Token.Put(arts,Token.Shape.Cup,60,60,130) : null;
            StartCoroutine(RevealEventItem(item,cover,halo));
            if (details)
            {
                string summary=relic>=0 ? RelicCopy(relic) :
                    brew ? PotionName(_run.PotionAt(_brewSlot))+"\n"+PotionSummary(_run.PotionAt(_brewSlot)) :
                    SpecialName(_encounterCard)+"\n"+SpecialEffect(_encounterCard);
                var copy=Label(page,summary,800,603,968,142,30,White);
                copy.name="EventRewardDescription";
                copy.lineSpacing=3;
            }
            EventButton(page,"EventContinue","계속하기",800,details ? 748 : 721,454,120,()=>
            {
                _protectUntil=Time.unscaledTime+.20f;
                CloseAdventureEvent();
            },true);
        }

        private static IEnumerator RevealEventItem(RectTransform item,RectTransform cover,Image halo)
        {
            // Settle only the art. Neither the button nor the checkpoint waits for this animation.
            float age=0;
            var color=halo.color;
            while (item && item.gameObject.activeInHierarchy)
            {
                float t=Mathf.Clamp01(age/.46f);
                float ease=t*(2-t);
                float lift=Mathf.Sin(t*Mathf.PI);
                float side=.48f+.52f*ease+.19f*lift;
                item.localScale=new Vector3(side*Mathf.Abs(Mathf.Cos(t*Mathf.PI)),side,1);
                halo.color=new Color(color.r,color.g,color.b,color.a+.38f*lift);
                if (cover)
                {
                    cover.anchoredPosition=new Vector2(174*ease,93*lift);
                    cover.localRotation=Quaternion.Euler(0,0,-26*lift);
                }
                if (t>=1) yield break;
                yield return null;
                age+=Mathf.Min(Time.unscaledDeltaTime,.06f);
            }
        }
    }
}
