using System;
using System.Linq;
using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private SiegeRun _dealtRun;
        private int _dealtWave, _landing;
        private RectTransform _table;
        private TMPro.TMP_Text _dealOdds, _dealCount, _dealTitle;
        private readonly RectTransform[] _backs=new RectTransform[5];
        private float _dealStart;
        private bool _dealing;

        private int _openingAsset;
        private int _turnSlot=-1;
        private const float OpenFaceSeconds=.16f, FullHandSeconds=1.05f;
        private int _firstTurnUnit;
        private float _turnTime;
        private RectTransform _turnCard, _holdBar;
        private Image _beatFrame;

        private void TurnCard(int slot)
        {
            if (_turnSlot>=0 || _run.Phase!="draw" || _run.Cards[slot]!=null) return;
            if (_run.Cards.Count(c=>c!=null)!=4)
            {
                _lessonCard=Practice ? slot : -1;
                try { Reveal(slot); }
                finally { _lessonCard=-1; }
                return;
            }

            // Leave the hand face down until the turn ends. Never peek at the next rank.
            HideTip();
            _turnSlot=slot;
            RefreshCoach();
            _turnTime=0;
            _turnCard=(RectTransform)_backs[slot].parent;
            var rim=Pic(_turnCard,null,74,104,158,218,Gold);
            rim.name="Heartbeat";
            rim.SetAsFirstSibling();
            _beatFrame=rim.GetComponent<Image>();
            _turnCard.SetAsLastSibling();
            Duck(.8f);
            Fx("Heartbeat", .26f, true);
        }

        private void AdvanceLastCard()
        {
            // Never let a long frame or app resume consume both beats or the reading interval.
            float step=Mathf.Min(.1f,Time.unscaledDeltaTime);
            if (_run.Phase=="prepare" || _run.AwaitingSummon)
            {
                _turnTime+=step;
                if (_turnCard)
                {
                    float t=Mathf.SmoothStep(0,1,_turnTime/OpenFaceSeconds);
                    _turnCard.localScale=new Vector3(t,1+.075f*(1-t),1);
                    if (_turnTime>=OpenFaceSeconds)
                    {
                        _turnCard.localScale=Vector3.one;
                        _turnCard=null;
                        _turnTime=0;
                    }
                    return;
                }
                // Only count time after the full-width face has appeared. Keep the input
                // lock until the hand is replaced, including on the frame of the transition.
                if (_turnTime<FullHandSeconds)
                {
                    _holdBar.localScale=new Vector3(1-_turnTime/FullHandSeconds,1,1);
                    return;
                }
                _turnSlot=-1;
                _holdBar=null;
                if (_run.AwaitingSummon) RefreshHand();
                else PresentSummon(_firstTurnUnit);
                return;
            }
            float before=_turnTime;
            _turnTime+=step;
            if (before<.24f && _turnTime>=.24f) Fx("Heartbeat", .32f, true);
            if (_turnTime>=.68f || !_turnCard)
            {
                _turnTime=0;
                _turnCard=null;
                _beatFrame=null;
                Reveal(_turnSlot);
                return;
            }

            float Beat(float start) => Mathf.Sin(Mathf.PI*Mathf.Clamp01((_turnTime-start)/.19f));
            float pulse=.72f*Beat(0)+Beat(.24f);
            float flip=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,.68f,_turnTime));
            float size=1+.09f*pulse+.075f*flip;
            _turnCard.localScale=new Vector3(size*Mathf.Cos(flip*Mathf.PI*.5f),size,1);
            _turnCard.anchoredPosition=new Vector2(_turnCard.anchoredPosition.x,28+9*pulse+18*flip);
            Opacity(_beatFrame,.32f+.68f*pulse);
        }

        // A normal first wave starts with two pair. Populate only the shared card
        // glyphs and its four possible base sprites, without dealing or disclosing a hand.
        private void WarmFirstHand()
        {
            int step=_openingAsset++;
            if (step==0)
            {
                _font.TryAddCharacters("A23456789TJQK×%+Lv.Space"+Symbols+Ranks[2]+Grades[1]+"족보 소환 마리 외종 닫기");
                Art("Face");
            }
            else if (step==1)
            {
                _font.TryAddCharacters("공격력속체력전체회복가득강화전투시작자동배치유물"+string.Concat(Tribes));
                Strip("Seal");
            }
            else
            {
                string key=Suits[step-2].ToString()+"2";
                _font.TryAddCharacters(UnitName(key));
                Strip("Units/"+key);
                Strip("Idle/"+key);
            }
        }

        private void DealHand(RectTransform tray)
        {
            if (_run.AwaitingSummon && _turnSlot<0)
            {
                // Only enter the editor after the last flip and full-hand reading interval.
                _turnCard=_holdBar=null;
                _beatFrame=null;
                _dealing=false;
                _dealOdds=_dealCount=_dealTitle=null;
                DrawSpecialHand(tray);
                return;
            }
            ResetSpecialSelection();
            // The hitboxes remain at their destinations even before the last back arrives.
            int open=_run.Cards.Count(c=>c!=null);
            _dealing=open==0 && (_dealtRun!=_run || _dealtWave!=_run.Wave);
            _dealtRun=_run;
            _dealtWave=_run.Wave;
            _landing=0;
            _dealStart=Time.unscaledTime;
            _table=Node(tray,"Hand",800,450,1600,900);
            AlignDeal();
            Pic(_table,null,800,450,1140,578,"#110B1DD8");
            var felt=Pic(_table,"Panel",800,450,1132,570,"#E6D7FA");
            felt.GetComponent<Image>().raycastTarget=true;
            Pic(felt,null,566,285,1078,515,"#211833");
            // Draw all five wells below every moving card, including the neighbouring ones.
            SiegeInlay.Place(felt,SiegeInlay.Motif.Table,566,257,954,300,Color.white);
            int rank=_run.Rank;
            string accent=rank<0 ? Gold : RankColor(rank);
            string title=rank<0 ? "카드를 열어 소환" : Ranks[rank];
            _dealTitle=Label(felt,title,566,77,550,66,38,accent,true);
            if (_dealing) _dealTitle.alpha=0;
            _dealCount=Label(felt,$"{open} / 5",971,79,164,52,28,Lilac);
            _dealOdds=null;
            int priority=_run.Relics.FirstOrDefault(id=>id is >=40 and <=47);
            if (priority>0)
            {
                int c=priority%4;
                _dealOdds=Label(felt,$"{Symbols[c]} {Tribes[c]}   {_run.SuitFavoritePercent(priority)}%",170,79,249,54,25,Tints[c]);
            }
            const int w=148,h=208;
            var chosen=_run.SummonCards.ToArray();
            for(int i=0;i<5;i++)
            {
                int slot=i;
                string card=_run.Cards[i];
                float x=566+183*(i-2), y=257;
                if (card==null)
                {
                    // A nearly transparent target stays clickable while its back is in flight.
                    var hit=Pic(felt,null,x,y,w,h,"#00000001");
                    Click(hit,"Card"+i,()=>TurnCard(slot),!Practice || i==open);
                    _backs[i]=CosmeticBack(hit,EquippedBack,w/2,h/2,w,h);
                    if (Practice && i==open) MarkLesson(_practiceCard=hit);
                    continue;
                }
                int clan=Suits.IndexOf(card[1]);
                int source=Array.IndexOf(chosen,card);
                bool used=Highlight(card);
                if (used) y-=9;
                var parent=felt;
                if (open==5 && i==_turnSlot)
                {
                    _turnCard=parent=Node(felt,"LastFace",x,y,w,h);
                    parent.localScale=new Vector3(0,1.075f,1);
                    x=w/2;
                    y=h/2;
                }
                var border=used ? Pic(parent,null,x,y,w+10,h+10,"#FFD069") : null;
                if (border) border.name="RankBorder";
                var face=Pic(parent,"Face",x,y,w,h,used ? "#FFFFFF" : "#BFB1CA");
                if (source>=0) SummonMark(face,15);
                string ink=clan is 0 or 2 ? "#A72746" : "#21172E";
                Label(face,card[0]=='T' ? "10" : card[0].ToString(),w/2,60,119,80,57,ink);
                Label(face,Symbols[clan].ToString(),w/2,147,119,84,67,ink);
                if (_lessonCard==i) BeginLessonFlip(face,border,false);
                // A stationary mouse or touch should never cover the newly revealed face.
            }

            if (open==5)
            {
                _primary=null;
                Pic(felt,null,566,466,510,5,"#554465");
                _holdBar=Pic(felt,null,566,466,510,5,accent);
                return;
            }
            if (open==0)
            {
                for (int c=0;c<4;c++) Label(felt,$"{Symbols[c]} {Tribes[c]}",275+c*194,406,184,58,26,Tints[c]);
            }
            else
            {
                var groups=_run.Summons.GroupBy(k=>k).Select(g=>$"{UnitName(g.Key)} ×{g.Count()}").ToArray();
                var preview=Pic(felt,null,566,401,924,64,"#00000001");
                string line=string.Join("     ",groups);
                bool collapsed=line.Length>32;
                if (collapsed) line=$"{groups[0]}   외 {groups.Length-1}종   총 {_run.Summons.Count}마리";
                Label(preview,line,462,32,908,59,27,White);
                if (collapsed) Tip(preview,()=>string.Join("\n",groups));
            }
            var guide=ButtonAt(felt,"족보",Practice ? 566 : 360,487,230,86,ShowGuide,true,Gold,26);
            if (Practice)
            {
                _primary=null;
                if (_dealing) AnimateDeal();
                return;
            }
            var action=ButtonAt(felt,"한 번에 공개",684,487,375,86,()=>Reveal(-1),true,White,28);
            _primary=action.GetComponent<SiegeButton>();
            if (_desktop)
            {
                DealShortcut(guide,186,56,"Tab");
                DealShortcut(action,312,90,"Space");
            }
            if (_dealing) AnimateDeal();
        }

        private void DealShortcut(RectTransform box,float x,float width,string text)
        {
            box.GetComponentInChildren<TMPro.TMP_Text>().rectTransform.anchoredPosition=Vector2.left*(width*.5f);
            var key=Pic(box,null,x,43,width,37,"#191127");
            Label(key,text,width/2,19,width,36,19,Lilac);
        }

        private void AlignDeal()
        {
            float scale=_desktop ? _uiScale : HandScale;
            _table.anchoredPosition=Vector2.up*(450*(1-scale)/scale);
        }

        // Never leave a detached percent sign or half a count beside a pinned tooltip.
        private void FitDealCaption(TMPro.TMP_Text caption,bool showingTip)
        {
            if (!caption || !caption.gameObject.activeInHierarchy) return;
            bool visible=true;
            if (showingTip)
            {
                var rect=caption.rectTransform;
                var box=rect.rect;
                var lower=_tipBox.InverseTransformPoint(rect.TransformPoint(box.min));
                var upper=_tipBox.InverseTransformPoint(rect.TransformPoint(box.max));
                visible=!_tipBox.rect.Overlaps(Rect.MinMaxRect(lower.x,lower.y,upper.x,upper.y));
            }
            if (caption.enabled!=visible) caption.enabled=visible;
        }

        private void FitDealCaptions(bool showingTip)
        {
            if (!_table || !_table.gameObject.activeInHierarchy) return;
            FitDealCaption(_dealOdds,showingTip);
            FitDealCaption(_dealCount,showingTip);
            FitDealCaption(_dealTitle,showingTip);
        }

        private void AnimateDeal()
        {
            if (!_dealing || !_table || !_table.gameObject.activeInHierarchy) return;
            float time=Time.unscaledTime-_dealStart;
            // The last flying back crosses the heading. Fade it in during landing,
            // without changing the deal duration or the static card hitboxes.
            _dealTitle.alpha=Mathf.SmoothStep(0,1,(time-.46f)/.09f);
            for(int i=0;i<5;i++)
            {
                var back=_backs[i];
                float t=Mathf.Clamp01((time-i*.069f)/.276f);
                float remaining=(1-t)*(1-t);
                float arc=Mathf.Sin(t*Mathf.PI);
                back.anchoredPosition=new Vector2((274-(i-2)*183)*remaining,232*remaining+45*arc);
                back.localRotation=Quaternion.Euler(0,0,-18*remaining+(2-i)*arc*4);
                back.localScale=Vector3.one*(1-.73f*remaining+.028f*Mathf.Sin(t*Mathf.PI*3));
                if (t>=1 && _landing<=i)
                {
                    _landing=i+1;
                    if (time<i*.069f+.34f) Fx(Deals[i%3], .087f);
                }
            }
            if (_landing>=5) _dealing=false;
        }
    }
}
