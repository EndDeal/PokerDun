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
        private readonly RectTransform[] _backs=new RectTransform[5];
        private float _dealStart;
        private bool _dealing;

        private void DealHand(RectTransform tray)
        {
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
            Pic(felt,null,566,123,942,2,"#95724F");
            int rank=_run.Rank;
            string accent=rank<0 ? Gold : RankColor(rank);
            string title=rank<0 ? "카드를 열어 소환" : Ranks[rank];
            Label(felt,title,566,77,550,66,38,accent,true);
            Label(felt,$"{open} / 5",971,79,164,52,28,Lilac);
            int priority=_run.Relics.FirstOrDefault(id=>id>=40);
            if (priority>0)
            {
                int c=priority%4;
                Label(felt,$"{Symbols[c]} {Tribes[c]}   {_run.SuitFavoritePercent(priority)}%",170,79,249,54,25,Tints[c]);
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
                    var hit=Pic(felt,null,x,y,w,h,"#140F22");
                    Click(hit,"Card"+i,()=>Reveal(slot));
                    _backs[i]=Pic(hit,"Back",w/2,h/2,w,h,"#DCD8DF");
                    continue;
                }
                int clan=Suits.IndexOf(card[1]);
                int source=Array.IndexOf(chosen,card);
                if (source>=0)
                {
                    y-=9;
                    Pic(felt,null,x,y,w+10,h+10,"#FFD069");
                    Pic(felt,null,x,y+h/2+5,15,15,Gold).localRotation=Quaternion.Euler(0,0,45);
                }
                var face=Pic(felt,"Face",x,y,w,h,Highlight(card) ? "#FFFFFF" : "#BFB1CA");
                string ink=clan is 0 or 2 ? "#A72746" : "#21172E";
                Label(face,card[0]=='T' ? "10" : card[0].ToString(),w/2,60,119,80,57,ink);
                Label(face,Symbols[clan].ToString(),w/2,147,119,84,67,ink);
                string tip=$"{Symbols[clan]}  {Tribes[clan]}";
                if (source>=0)
                {
                    string key=_run.Summons[source];
                    int grade=UnitGrade(key);
                    tip+=$"\n<color={GradeColors[grade]}>{Grades[grade]}  {UnitName(key)}</color>";
                }
                Tip(face,()=>tip);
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
                if (line.Length>32) line=$"{groups[0]}   외 {groups.Length-1}종   총 {_run.Summons.Count}마리";
                Label(preview,line,462,32,908,59,27,White);
                Tip(preview,()=>string.Join("\n",groups));
            }
            var guide=ButtonAt(felt,"족보",360,487,230,86,ShowGuide,true,Gold,26);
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

        private void AnimateDeal()
        {
            if (!_dealing || !_table || !_table.gameObject.activeInHierarchy) return;
            float time=Time.unscaledTime-_dealStart;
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
                    if (_sound && time<i*.069f+.34f) _audio.PlayOneShot(_clickSound,.31f);
                }
            }
            if (_landing>=5) _dealing=false;
        }
    }
}
