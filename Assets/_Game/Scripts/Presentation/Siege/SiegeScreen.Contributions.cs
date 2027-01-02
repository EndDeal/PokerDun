using System;
using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        // Reuse the same pre-fight snapshot as the round awards. Work only on an
        // explicit inspection while paused, never on the simulation's hot path.
        private readonly struct Contribution
        {
            public readonly SiegeUnit Unit;
            public readonly int Order, Attack, Tank;

            public Contribution(SiegeUnit unit, int order, int attack, int tank)
            {
                Unit=unit;
                Order=order;
                Attack=attack;
                Tank=tank;
            }
        }

        private const int ContributionPageSize=5;
        private readonly List<Contribution> _contributions=new(96);
        private RectTransform _contributionPanel;
        private int _contributionPage;
        private bool _contributionWholeRun, _contributionByTank;

        private void ContributionButton()
        {
            var open=ButtonAt(_controls,"기여도",186,846,246,_desktop ? 76 : 88,()=>
            {
                if (!_paused || _settings || _guide || _run.Phase!="battle") return;
                HideTip();
                _contributionWholeRun=_contributionByTank=false;
                _contributionPage=0;
                _contributionPanel=Node(_modal,"ContributionBoard",800,450,1600,900);
                var backdrop=Pic(_contributionPanel,null,800,450,1600,900,"#0B071BCD");
                CoverView(backdrop);
                backdrop.GetComponent<Image>().raycastTarget=true;
                var board=Pic(_contributionPanel,"Panel",800,450,1350,822);
                Dialog(board,1);
                DrawContributions();
            },true,Gold,27);
            // Miniature three-bar emblem in the same two inks as the ranking.
            for(int i=0;i<3;i++)
            {
                float h=12+9*i;
                Pic(open,null,36+10*i,open.sizeDelta.y/2+15-h/2,7,h,i==2 ? Gold : "#C8EBE6");
            }
            open.localScale=Vector3.one*_uiScale;
        }

        private void CloseContributions(bool resume)
        {
            _contributions.Clear();
            _contributionPanel=null;
            if (resume) _paused=false;
            Redraw();
        }

        private void HandleContributionKeys(Keyboard keys)
        {
            if (keys==null) return;
            if (keys.escapeKey.wasPressedThisFrame) CloseContributions(false);
            else if (_desktop && keys.leftArrowKey.wasPressedThisFrame) TurnContributions(-1);
            else if (_desktop && keys.rightArrowKey.wasPressedThisFrame) TurnContributions(1);
        }

        private int ContributionPages => Math.Max(1,(_contributions.Count+ContributionPageSize-1)/ContributionPageSize);

        private void TurnContributions(int delta)
        {
            int next=_contributionPage+delta;
            if (next<0 || next>=ContributionPages) return;
            _contributionPage=next;
            DrawContributions();
        }

        private void DrawContributions()
        {
            var board=_dialog;
            Clear(board);
            _contributions.Clear();
            var fighters=_run.Participants;
            int bestAttack=0,bestTank=0;
            bool baseline=!_contributionWholeRun && _honorRun==_run && _honorWave==_run.Wave;
            for(int i=0;i<fighters.Count;i++)
            {
                var u=fighters[i];
                var old=baseline && i<_beforeFighters.Count ? _beforeFighters[i] : default;
                int attack=u.DamageDealt-old.Attack;
                int tank=u.DamageTaken+u.DamageBlocked-old.Tank;
                // Include fallen fighters and mid-battle summons. Omit prior casualties
                // from this round unless they took part again.
                if (baseline && i<_beforeFighters.Count && !old.Active && u.Hp<=0 && attack==0 && tank==0) continue;
                _contributions.Add(new Contribution(u,i,attack,tank));
                bestAttack=Math.Max(bestAttack,attack);
                bestTank=Math.Max(bestTank,tank);
            }
            _contributions.Sort((a,b)=>
            {
                int difference=_contributionByTank ? b.Tank.CompareTo(a.Tank) : b.Attack.CompareTo(a.Attack);
                return difference==0 ? a.Order.CompareTo(b.Order) : difference;
            });
            _contributionPage=Math.Min(_contributionPage,ContributionPages-1);
            const string attackInk="#FFAE9D",tankInk="#8BE6D2";
            Label(board,"전투 기여도",185,69,290,66,41,Gold,true);
            Label(board,$"{_run.Wave}라운드",428,71,178,52,26,Lilac);
            void Tab(string title,int x,bool selected,Action action)
            {
                var button=ButtonAt(board,title,x,70,204,78,()=>
                {
                    if (selected) return;
                    action();
                    _contributionPage=0;
                    DrawContributions();
                },true,selected ? Gold : White,26);
                if (selected) Pic(button,null,102,66,146,4,Gold);
            }
            Tab("이번 전투",728,!_contributionWholeRun,()=>_contributionWholeRun=false);
            Tab("이번 판",942,_contributionWholeRun,()=>_contributionWholeRun=true);
            ButtonAt(board,"닫기",1215,70,182,78,()=>CloseContributions(false),true,White);
            ArchiveRule(board,675,130,1262);
            Label(board,"순위",99,178,100,52,23,Lilac);
            Label(board,"몬스터",345,178,335,52,24,Lilac);
            void SortBy(bool tank,int x,string title,string ink)
            {
                var tab=Pic(board,null,x,179,362,68,tank==_contributionByTank ? "#442D49" : "#251C35");
                Click(tab,title,()=>
                {
                    if (_contributionByTank==tank) return;
                    _contributionByTank=tank;
                    _contributionPage=0;
                    DrawContributions();
                });
                Label(tab,title,181,33,352,54,25,ink,true);
                if (_contributionByTank==tank) Pic(tab,null,181,65,354,4,ink);
            }
            SortBy(false,726,"준 피해",attackInk);
            SortBy(true,1115,"받은 피해 + 막은 피해",tankInk);
            int start=_contributionPage*ContributionPageSize;
            for(int i=start;i<Math.Min(_contributions.Count,start+ContributionPageSize);i++)
            {
                var r=_contributions[i];
                var unit=r.Unit;
                var line=Pic(board,null,675,272+(i-start)*91,1260,86,i%2==0 ? "#352843" : "#2B2139");
                line.name="ContributionRow"+i;
                var color=i switch {0=>Gold,1=>"#DDEAFF",2=>"#EAA983",_=>Lilac};
                Label(line,(i+1).ToString(),54,43,86,56,30,color,true);
                Pic(line,"Units/"+unit.Key,148,43,78,78,unit.Hp>0 ? "#FFFFFF" : "#C3A9CA",0);
                Label(line,UnitName(unit.Key),342,27,296,42,26,White,true).name="Contributor";
                string status=unit.Hp>0 ? "생존" : "전사";
                Label(line,$"{unit.SummonWave}라운드 소환   {status}",342,62,296,34,21,unit.Hp>0 ? Lilac : attackInk);
                void Meter(float x,int value,int best,string id,string ink)
                {
                    Pic(line,null,x,60,326,10,ArchiveInk);
                    if (value>0)
                    {
                        float width=Mathf.Max(3,326f*value/best);
                        Pic(line,null,x-163+width/2,60,width,10,ink);
                    }
                    Label(line,$"{value:N0}",x,28,324,47,27,ink,true).name=id;
                }
                Meter(681,r.Attack,bestAttack,"AttackValue",attackInk);
                Meter(1070,r.Tank,bestTank,"TankValue",tankInk);
            }
            if (_contributions.Count==0) Label(board,"참여한 아군 없음",675,444,920,72,28,Lilac);
            ArchiveRule(board,675,694,1262);
            ButtonAt(board,"이전",410,750,162,79,()=>TurnContributions(-1),_contributionPage>0,White);
            Label(board,$"{_contributionPage+1} / {ContributionPages}",675,750,308,58,27,Gold);
            ButtonAt(board,"다음",940,750,162,79,()=>TurnContributions(1),_contributionPage+1<ContributionPages,White);
            ButtonAt(board,"전투 재개",1184,750,236,79,()=>CloseContributions(true),true,Gold).name="기여도에서 전투 재개";
        }
    }
}
