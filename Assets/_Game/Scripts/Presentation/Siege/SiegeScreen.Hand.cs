using System;
using System.Linq;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private bool Highlight(string card)
        {
            if (card == null) return false;
            if (_run.Rank == 0)
                return _run.Cards.Where(c=>c!=null).Max(c=>"23456789TJQKA".IndexOf(c[0])) == "23456789TJQKA".IndexOf(card[0]);
            if (_run.Rank == 7 || _run.Rank < 4) return _run.Cards.Count(c=>c!=null && c[0]==card[0])>1;
            return true;
        }

        // Touch targets keep their two-row layout. Desktop uses one bottom strip.
        private const float ServiceScale=.75f;
        private const float HandScale=.88f;

        private void Hand()
        {
            bool draw = _run.Phase != "prepare";
            float scale=_desktop ? 1 : HandScale;
            var tray=Node(_controls,"HandTray",800,900-450*scale,1600,900);
            tray.localScale=Vector3.one*scale;
            _tray=tray;
            if (draw) { DealHand(tray); return; }
            _dealing=false;
            var panel=_desktop ? DesktopPanel(tray) : TouchPanel(tray);
            int w=_desktop ? 42 : 56;
            float h=w*1.4f;
            var sources=_run.SummonCards.ToArray();
            for (int i=0; i<5; ++i)
            {
                string card=_run.Cards[i];
                bool active=Highlight(card);
                int source=card==null ? -1 : Array.IndexOf(sources,card);
                float x=_desktop ? 80+i*57 : 64+i*72;
                float y=(_desktop ? 781 : 55)-(active ? 4 : 0);
                if (source>=0)
                {
                    Pic(panel,null,x,y,w+7,h+7,"#FFDE75");
                    const float marker=11;
                    var diamond = Pic(panel,null,x,y+h/2+3,marker,marker,"#FFCA50");
                    diamond.localRotation = Quaternion.Euler(0,0,45);
                }
                var b=Pic(panel,"Face",x,y,w,h);
                _playedCards[i]=b;
                if(!active && _run.Rank>=0) b.GetComponent<UnityEngine.UI.Image>().color=Ink("#B7ACC0");
                int c=Suits.IndexOf(card[1]);
                string ink=c==0 || c==2 ? "#A72746" : "#21172E";
                Label(b,card[0]=='T' ? "10" : card[0].ToString(),w/2f,h*.29f,w-10,h*.42f,_desktop ? 19 : 25,ink);
                Label(b,Symbols[c].ToString(),w/2f,h*.69f,w-10,h*.48f,_desktop ? 22 : 29,ink);
                if(source>=0)
                {
                    string key=_run.Summons[source];
                    int grade=UnitGrade(key);
                    Tip(b,()=>$"{Symbols[c]}  {Tribes[c]}\n<color={GradeColors[grade]}>{Grades[grade]}  {UnitName(key)}</color>");
                }
                else Tip(b,()=>$"{Symbols[c]}  {Tribes[c]}");
            }
            string rank=_run.Rank < 0 ? "" : Ranks[_run.Rank];
            var results=SummonGroups();
            var groups=results.Where(g=>g.Id<0).ToArray();
            string roster=SummonBreakdown(results);
            // A single summary replaces the repeated roster. Inspect it for the individual counts.
            var summary=Pic(panel,null,_desktop ? 196 : 822,_desktop ? 849 : 55,484,106,"#00000001");
            if (_desktop) summary.localScale=Vector3.one*.66f;
            _summaryFade=summary.gameObject.AddComponent<CanvasGroup>();
            string headline="기본 소환 없음";
            if (groups.Length>0)
            {
                var first=groups[0];
                Pic(summary,"Units/"+first.Key,54,54,85,85,"#FFFFFF",0).name="SummonPreview";
                headline=SummonLine(first.Key,first.Count);
                if (groups.Length>1) headline+=$"   외 {groups.Length-1}종";
            }
            int center=groups.Length>0 ? 279 : 242;
            Label(summary,rank,center,33,361,48,28,RankColor(_run.Rank),true);
            Label(summary,headline,center,77,361,44,23);
            Tip(summary,()=>roster);
            FormationControls(tray);
            bool wounded=_run.Units.Any(u=>u.Ally && u.Hp>0 && u.Hp<u.MaxHp);
            if (_desktop)
            {
                var services=Node(tray,"Services",833,812,1250,172);
                services.localScale=Vector3.one*ServiceScale;
                for (int i=0;i<5;i++) ServiceTile(services,i,wounded);
                DesktopActions(tray);
            }
            else
            {
                ButtonAt(tray,"족보",1348,664,130,89,ShowGuide,true,White,27);
                Pic(tray,null,800,809,1600/HandScale,182,"#181224");
                for (int i=0;i<5;i++) ServiceTile(tray,i,wounded);
                ButtonAt(tray,"전투 시작",1418,814,272,143,BeginBattle,true,Gold,30);
            }
        }

        private void ShowGuide() { _guide=true; Redraw(); }

        private void BeginBattle()
        {
            ClearEffects(); _battleStart=_run.Mana; _run.Fight(); RecordDiscoveries(); Redraw();
        }

        private RectTransform TouchPanel(RectTransform tray)
        {
            var panel=Node(tray,"Hand",800,664,1600,110);
            Pic(panel,null,800,panel.sizeDelta.y*.5f,1600/HandScale,panel.sizeDelta.y,"#211931");
            Pic(panel,null,800,1,1600/HandScale,2,"#715485");
            return panel;
        }

        private RectTransform DesktopPanel(RectTransform tray)
        {
            var panel=Node(tray,"Hand",800,450,1600,900);
            const int w=1544;
            Pic(panel,null,800,816,w+10,156,"#0D0918AC");
            Pic(panel,null,800,812,w,152,"#926748");
            Pic(panel,null,800,812,w-4,148,"#171126");
            Pic(panel,null,800,812,w-12,140,"#251C36");
            Pic(panel,null,350,812,2,120,"#7C608C");
            for(int i=-1;i<=1;i+=2)
            {
                float x=800+i*(w/2-8);
                Pic(panel,null,x,812,3,120,"#51364A");
                for(int j=-1;j<=1;j+=2)
                    Pic(panel,null,x,812+j*68,8,8,Gold).localRotation=Quaternion.Euler(0,0,45);
            }
            return panel;
        }

        private void DesktopActions(RectTransform tray)
        {
            const int x=1432;
            ButtonAt(tray,"족보",1370,777,112,66,ShowGuide,true,White,23);
            var action=ButtonAt(tray,"전투 시작",x,847,237,66,
                BeginBattle,true,White,23);
            _primary=action.GetComponent<SiegeButton>();
            void Shortcut(RectTransform button,string key)
            {
                var label=button.GetComponentInChildren<TMPro.TMP_Text>().rectTransform;
                label.anchoredPosition=Vector2.left*38;
                label.sizeDelta=new Vector2(140,35);
                var cap=Pic(button,null,193,33,59,26,"#1D132FD9");
                Label(cap,key,29,13,55,24,15);
            }
            Shortcut(action,"Space");
        }

        private void ServiceTile(RectTransform tray,int c,bool wounded)
        {
            bool heal=c==4;
            string tint=heal ? "#8DE6DD" : Tints[c];
            string name=heal ? "전체 회복" : $"{Symbols[c]} {Tribes[c]}";
            int cost=heal ? _run.HealCost : _run.UpgradeCost(c);
            bool can=_run.Mana>=cost && (!heal || wounded);
            int amount=Percent(_run.Relics.Contains(31) ? _data.SalveHeal : _data.Heal);
            float x=(_desktop ? 125 : 137)+250*c;
            float y=_desktop ? 86 : 809;
            int height=_desktop ? 166 : 176;
            float payY=(85+height)*.5f;
            _focusTiles[c]=Pic(tray,null,x,y,246,height+6,tint);
            _focusTiles[c].gameObject.SetActive(false);
            var box=Pic(tray,null,x,y,240,height,heal ? "#1F3B43" : "#31263F");
            Click(box,name,()=>{
                int oldHp=_run.Units.Where(u=>u.Ally).Sum(u=>u.Hp);
                if(heal) _run.Heal(); else _run.Upgrade(c);
                _practiced=true;
                Redraw();
                string result = heal ? $"회복  +{_run.Units.Where(u=>u.Ally).Sum(u=>u.Hp)-oldHp} HP" :
                    $"{Tribes[c]}  Lv. {_run.Levels[c]}";
                float center=_desktop ? 800+(33+(x-625)*ServiceScale)*_uiScale : 800+(x-800)*HandScale;
                var pulse=Pic(_effects,null,Mathf.Max(center,319),_desktop ? 900-208*_uiScale : 601,252,57,"#171024EB");
                pulse.localScale=Vector3.one*(HandScale*_uiScale);
                Label(pulse,result,126,28,228,47,25,tint);
                Float(pulse,.82f,34);
            },can);

            string primary;
            string detail;
            if (heal)
            {
                Label(box,name,120,27,209,39,25);
                primary=wounded ? $"체력 +{amount}%" : "체력 가득";
                detail=$"부상자 전체    최대 체력의 {amount}% 회복";
            }
            else
            {
                Label(box,Symbols[c].ToString(),31,27,46,39,32,tint);
                Label(box,Tribes[c],101,27,95,40,25);
                Label(box,$"Lv. {_run.Levels[c]}",191,27,86,40,24,"#DBD0EE");
                string[] attributes = { "체력", "공격력", "공속" };
                int[] values = { _data.HpGrowth[c], _data.AttackGrowth[c], _data.SpeedGrowth[c] };
                int strongest=Array.IndexOf(values,values.Max());
                string Stat(int j) => $"{attributes[j]} +{values[j]}%";
                primary=Stat(strongest);
                detail=string.Join("   ",Enumerable.Range(0,3).Select(j=>j==strongest ?
                    $"<color={tint}>{Stat(j)}</color>" : Stat(j)))+$"      <color={tint}>{Trait(c)}</color>";
            }
            if (!heal && _run.Relics.Contains(44+c))
            {
                int now=_run.SuitFavoritePercent(44+c), next=_data.FavoritePercent(44+c,_run.Levels[c]+1);
                detail+=$"    <color={tint}>첫 소환 {now}%"+(next>now ? $" → {next}%" : " 최대")+"</color>";
            }
            _bars[c]=Gauge(box,120,48,201,tint);
            Label(box,primary,120,69,213,37,23,tint);
            Pic(box,null,120,payY,218,height-99,can ? "#604099" : "#211B2D");
            Label(box,heal ? "회복" : "강화",58,payY,79,46,26,can ? White : "#CEC3DA");
            ManaLabel(box,167,payY,cost,true,can);
            string info=null;
            string Info() => info ??= $"<color={tint}>{name}</color>     HP {_current[c]} / {_maximum[c]}      {detail}\n{FocusRoster(c)}";
            Tip(box,Info,c);
            var inspect=Pic(box,null,120,42.5f,240,85,"#00000001");
            Tip(inspect,Info,c);
        }

        private string Trait(int c) => c switch
        {
            0 => $"연타마다 공속 +{Percent(_run.Relics.Contains(33) ? _data.ClawSpeed : _data.StreakSpeed)}%",
            1 => $"{Percent(_run.Relics.Contains(34) ? _data.NeedleChance : _data.ReviveChance)}% 확률로 부활",
            2 => $"받는 피해 {Percent(1-(_run.Relics.Contains(36) ? _data.ArmorDamage : _data.GolemDamage))}% 감소",
            _ => $"{Percent(_data.CritChance)}% 확률로 {(_run.Relics.Contains(35) ? _data.EyeDamage : _data.CritDamage)}배 피해"
        };

        // Before card five only the hand, preview and tutorial change. The roster and HUD stay intact.
        private void RefreshHand()
        {
            HideTip();
            _tray.gameObject.SetActive(false);
            Destroy(_tray.gameObject);
            Hand();
            if (_coachLine)
            {
                _coachLine.gameObject.SetActive(false);
                Destroy(_coachLine.gameObject);
                CoachLine();
            }
            LayoutControls(new Vector2(Screen.width,Screen.height));
        }

        private void Reveal(int slot)
        {
            if (_run.Phase!="draw") return;
            int firstNew=_run.Units.Count;
            _run.Reveal(slot);
            if (_run.Phase=="draw") { RefreshHand(); return; }
            RecordDiscoveries();
            _readySince=Time.unscaledTime;
            Redraw();
            BeginSummon(firstNew);
            RefreshCoach();
        }
    }
}
