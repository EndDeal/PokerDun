using System;
using System.Linq;
using PokerDungeon.Application.Siege;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private bool _reviewOpen;

        private static string FirstLoss(SiegeBattleReview battle)
        {
            if (battle.FirstDeathKey==null) return "먼저 쓰러진 아군 기록 없음";
            string name=UnitName(battle.FirstDeathKey);
            return battle.AttackerKey==null ? $"{name}부터 쓰러졌어요" :
                $"{name}{Subject(name)} {UnitName(EnemyEntry(battle.AttackerKey,battle.Wave))}에게 먼저 쓰러졌어요";
        }

        private static string Subject(string name)
        {
            char last=name[name.Length-1];
            return last>='가' && last<='힣' && (last-'가')%28!=0 ? "이" : "가";
        }

        private static string ReviewAttack(SiegeBattleReview battle) => battle.VeteranPattern switch
        {
            20 => "부채꼴 검기", 30 => "후열 기습", 40 => "낙뢰",
            _ => battle.VolleyActive ? "후열 사격" : "선제 검기"
        };

        private static string ReviewAdvice(SiegeBattleReview battle)
        {
            if (battle.DangerHits>0)
            {
                string tip=battle.VeteranPattern switch
                {
                    20 => "중앙을 비우세요.",
                    30 => "후열을 위아래로 나누세요.",
                    40 => "붉은 원 밖으로 옮기세요.",
                    _ => "붉은 띠 밖으로 옮기세요."
                };
                return $"{ReviewAttack(battle)}   {battle.DangerHits}마리 피격     {tip}";
            }
            if (battle.CanHeal)
                return $"정비 중 전체 회복   마력 {battle.HealCost}";
            if (battle.Potions>0) return $"남은 물약 {battle.Potions}병   정비 중에도 사용 가능";
            if (battle.FirstDeathKey!=null)
                return $"{UnitName(battle.FirstDeathKey)}의 위치를 바꿔 보세요.";
            return "체력이 높은 아군을 앞줄에 두세요.";
        }

        // Mark the actual starting foot of a fallen ally until the player moves it.
        private void RetryMarker()
        {
            if (_desktop || !_run.MobileReviveUsed) return;
            var prev=_controls.Find("RetryFoot");
            if (prev) { prev.gameObject.SetActive(false); Destroy(prev.gameObject); }
            var battle=_run.LastBattle;
            if (battle==null || battle.Wave!=_run.Wave || battle.Won) return;
            var selected=battle.Allies.FirstOrDefault(u=>u.Id==battle.FirstDeathId);
            if (selected.Id==0) return;
            var current=_run.Units.FirstOrDefault(u=>u.Id==selected.Id);
            if (current==null || Math.Abs(current.X-selected.X)>.05 || Math.Abs(current.Y-selected.Y)>.05) return;
            var p=PreparationPoint(current.X,current.Y);
            var mark=Node(_controls,"RetryFoot",p.x,p.y,76,34);
            // The four corners leave the HP bar and the drag target clear.
            foreach (int side in new[]{-1,1})
            {
                float x=38+side*35;
                Pic(mark,null,x,17,5,30,"#FCD46E");
                Pic(mark,null,x-side*5,3,15,4,Gold);
                Pic(mark,null,x-side*5,31,15,4,Gold);
            }
        }

        private void ReportExtras(RectTransform panel,SiegeRecord record)
        {
            if (record.LastBattle!=null)
            {
                var button=ButtonAt(panel,"마지막 전투",212,765,288,86,()=>
                {
                    _reviewOpen=true;
                    Redraw();
                },true,Gold,27);
                button.name="마지막 전투";
            }
            if (record.BackId>=0) DrawCosmeticBack(panel,record.BackId,1236,765,54,76);
            if (record.TitleId>=0)
                Label(panel,CosmeticTitle(record.TitleId),1377,765,220,58,24,Gold).name="ReportTitle";
        }

        private void ReviewPage()
        {
            var b=_report.LastBattle;
            var panel=ArchivePanel("마지막 전투",
                $"{DifficultyName(_report.Difficulty)}    {b.Wave}라운드    {(_report.Won ? "승리" : "패배")}      {_report.Ended:yyyy.MM.dd  HH:mm}");
            Label(panel,"전투 시작 배치",245,203,354,58,31,Gold,true);
            Label(panel,$"아군 {b.Allies.Length}마리     적 {b.Enemies.Length}명",730,203,468,52,25,Lilac);
            DrawReviewMap(panel,b);

            var notes=Pic(panel,null,1254,421,464,504,"#30203E");
            Pic(notes,null,232,4,464,5,ArchiveBrass);
            Label(notes,"가장 먼저 쓰러진 아군",232,51,420,52,27,Gold);
            if (b.FirstDeathKey!=null)
            {
                Pic(notes,"Units/"+b.FirstDeathKey,88,128,104,104,"#FFFFFF",0);
                Label(notes,UnitName(b.FirstDeathKey),292,121,285,57,28,White,true);
                string source=b.AttackerKey==null ? "공격자 기록 없음" :
                    UnitName(EnemyEntry(b.AttackerKey,b.Wave))+"의 공격";
                Label(notes,source,232,209,432,55,24,"#FFB39E");
            }
            else Label(notes,"쓰러진 아군 없음",232,149,405,65,29,Lilac);
            ArchiveRule(notes,232,267,400);
            Label(notes,"전투 종료",232,312,416,49,26,Gold);
            Label(notes,$"마력  {b.Mana:N0}     물약  {b.Potions}병",232,375,445,65,28,White,true);
            Label(notes,$"전투 시작   마력 {b.StartMana:N0}  ·  물약 {b.StartPotions}병",232,452,425,54,22,Lilac);
            var strip=Pic(panel,null,774,752,1428,94,"#20162E");
            Label(strip,_report.Won ? $"생존 아군   {SurvivorsText(_report)}" :
                ReviewAdvice(b),714,47,1360,68,28,Gold).name="ReviewSummary";
        }

        private void DrawReviewMap(RectTransform panel,SiegeBattleReview b)
        {
            var map=Pic(panel,null,526,418,938,370,"#20172E");
            map.name="ReviewFormation";
            // A fixed overhead projection keeps the saved foot positions and warning edges aligned.
            float X(double x) => 52+1.98f*((float)x-44);
            float Y(double y) => 61+2.36f*((float)y-10);
            for (int i=1;i<6;i++) Pic(map,null,469,i*61,900,2,"#382946");
            for (int i=1;i<15;i++) Pic(map,null,19+i*60,185,2,340,"#382946");
            Pic(map,null,517,185,3,350,"#846479");
            void Zone(double x1,double y1,double x2,double y2)
            {
                var area=Pic(map,null,(X(x1)+X(x2))/2,(Y(y1)+Y(y2))/2,X(x2)-X(x1),Y(y2)-Y(y1),"#BF42486B");
                area.name="ReviewWarning";
                float w=area.sizeDelta.x,h=area.sizeDelta.y;
                Pic(area,null,w/2,1,w,2,"#FA8578");
                Pic(area,null,w/2,h-1,w,2,"#FA8578");
                Pic(area,null,1,h/2,2,h,"#FA8578");
                Pic(area,null,w-1,h/2,2,h,"#FA8578");
            }
            const double radius=SiegeRun.EliteHalfWidth;
            void Row(double y,int end=240) => Zone(44,y-radius,end,y+radius);
            if (b.VolleyActive) Row(SiegeRun.EliteCenterY,SiegeRun.VolleyFront);
            else if (b.VeteranPattern is 20 or 40)
            {
                var zone=Node(map,"ReviewWarning",469,185,938,370).gameObject.AddComponent<SiegeVeteranZone>();
                zone.raycastTarget=false;
                zone.Configure(this,b.VeteranPattern,0,true);
            }
            else if (b.VeteranPattern==30)
                Zone(SiegeRun.AmbushBack,SiegeRun.EliteCenterY-b.AmbushHalfWidth,
                    SiegeRun.AmbushFront,SiegeRun.EliteCenterY+b.AmbushHalfWidth);
            else if (b.ElitePattern==20) { Row(SiegeRun.EliteUpperY); Row(SiegeRun.EliteLowerY); }
            else if (b.ElitePattern is 10 or 40)
            {
                Row(SiegeRun.EliteCenterY);
                if (b.ElitePattern==40) Zone(SiegeRun.EliteFrontX-radius,10,SiegeRun.EliteFrontX+radius,126);
            }
            void Piece(SiegeReviewUnit u,bool ally)
            {
                float x=X(u.X),y=Y(u.Y);
                string key=u.Id==b.VolleyShieldId ? "bastion" : EnemyEntry(u.Key,b.Wave);
                bool first=u.Id==b.FirstDeathId;
                if (first) Pic(map,null,x,y-14,45,48,"#99622D");
                float side=u.Key=="king" ? 74 : first ? 58 : 46;
                var token=Pic(map,"Units/"+key,x,y-side*.43f,side,side,"#FFFFFF",0);
                token.name=first ? "ReviewFirstDeath" : "ReviewUnit";
                Pic(map,null,x,y,31,5,first ? Gold : ally ? "#7EDCC6" : "#FF8474");
                Tip(token,()=>$"{UnitName(EnemyEntry(u.Key,b.Wave))}   {u.Hp:N0} / {u.MaxHp:N0}"+
                    (first ? "\n가장 먼저 쓰러진 아군" : u.InDanger ? "\n전투 시작 시 위험 구역" : ""));
            }
            foreach (var u in b.Enemies) Piece(u,false);
            foreach (var u in b.Allies.OrderBy(u=>u.Id==b.FirstDeathId)) Piece(u,true);
            bool danger=b.VolleyActive || b.ElitePattern!=0 || b.VeteranPattern!=0;
            string caption=danger ? ReviewAttack(b)+
                (b.OpeningFrozen ? "   빙결로 무효" : $"   {b.DangerHits}마리 피해") : "유닛 선택 시 시작 체력 표시";
            Label(panel,caption,530,642,910,55,25,danger ? "#FFAE99" : Lilac).name="ReviewDanger";
        }
    }
}
