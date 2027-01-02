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

        private static SiegeReviewUnit FirstFallen(SiegeBattleReview battle) =>
            battle.Allies.FirstOrDefault(u=>u.Id==battle.FirstDeathId);

        private static string LossDetails(SiegeBattleReview battle,bool compact=false)
        {
            var first=FirstFallen(battle);
            if (first.Id==0) return "";
            // The save identifies the final attacker, not the skill or its damage.
            string source=battle.AttackerKey==null ? "공격자 미상" :
                UnitName(EnemyEntry(battle.AttackerKey,battle.Wave))+(compact ? " 공격" : "의 공격");
            return compact ? $"시작 체력 {first.Hp}/{first.MaxHp}   {source}" :
                $"시작 체력 {first.Hp:N0}/{first.MaxHp:N0}     {source}";
        }

        private static string FirstLoss(SiegeBattleReview battle) =>
            battle.FirstDeathKey==null ? "먼저 쓰러진 아군 기록 없음" :
                $"먼저 쓰러짐  {UnitName(battle.FirstDeathKey)}   {LossDetails(battle,true)}";

        private static string DefeatSummary(SiegeBattleReview battle)
        {
            string details=LossDetails(battle), advice=ReviewAdvice(battle);
            return details.Length==0 ? advice : details+"   |   "+advice;
        }

        private static string ReviewAttack(SiegeBattleReview battle) => battle.VeteranPattern switch
        {
            20 => "부채꼴 검기", 30 => "후열 기습", 40 => "낙뢰",
            _ => battle.VolleyActive ? "후열 사격" : "선제 검기"
        };

        private static string ReviewAdvice(SiegeBattleReview battle,bool mapVisible=false)
        {
            if (battle.DangerHits>0 && !battle.OpeningFrozen)
            {
                string tip=battle.VeteranPattern switch
                {
                    20 => "부채꼴 밖으로 재배치",
                    30 => "후열을 위아래로 분산",
                    40 => "붉은 원 밖으로 재배치",
                    _ => "붉은 띠 밖으로 재배치"
                };
                return mapVisible ? "정비 때 "+tip : $"{ReviewAttack(battle)} {battle.DangerHits}마리 피격     {tip}";
            }
            var first=FirstFallen(battle);
            // CanHeal can refer to a different wounded ally. Use only preparation resources.
            if (first.Id!=0 && first.Hp<first.MaxHp && battle.CanHeal &&
                battle.HealCost!=int.MaxValue && battle.StartMana>=battle.HealCost)
                return $"정비 때 전체 회복 가능   (마력 {battle.HealCost:N0} 필요)";
            if (battle.Potions>0)
                return $"남은 물약 {battle.Potions}병     정비 때 사용 예약 가능";
            return first.Id!=0 ? "정비 때 이 아군의 위치를 바꿀 수 있어요." :
                "정비 때 아군의 위치를 바꿀 수 있어요.";
        }

        // Mark the actual starting foot of a fallen ally until the player moves it.
        private void RetryMarker()
        {
            if (_desktop || !_run.MobileReviveUsed) return;
            var prev=_controls.Find("RetryFoot");
            if (prev) { prev.gameObject.SetActive(false); Destroy(prev.gameObject); }
            var battle=_run.LastBattle;
            if (battle==null || battle.Wave!=_run.Wave || battle.Won) return;
            var selected=FirstFallen(battle);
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
            Label(notes,"전투 시작",232,55,416,52,28,Gold);
            Label(notes,$"마력 {b.StartMana:N0}    물약 {b.StartPotions}병",232,120,434,60,29,White,true);
            ArchiveRule(notes,232,180,400);
            Label(notes,"전투 종료",232,236,416,52,28,Gold);
            Label(notes,$"마력 {b.Mana:N0}    물약 {b.Potions}병",232,301,434,60,29,White,true);
            ArchiveRule(notes,232,361,400);
            Label(notes,$"전투 중 마신 물약   {b.StartPotions-b.Potions}병",232,431,432,55,25,Lilac)
                .name="ReviewPotions";

            var strip=Pic(panel,null,774,750,1428,132,"#30203E");
            var first=FirstFallen(b);
            if (first.Id!=0)
            {
                Pic(strip,"Units/"+first.Key,73,66,118,118,White,0);
                Label(strip,"먼저 쓰러진 아군",289,40,297,48,25,Gold);
                Label(strip,UnitName(first.Key),289,92,297,56,32,White,true);
                Label(strip,LossDetails(b),941,39,938,57,31,White,true).name="ReviewFirstHit";
            }
            else Label(strip,"쓰러진 아군 없음",225,66,405,65,29,Lilac);
            Pic(strip,null,454,66,2,98,ArchiveBrass);
            Label(strip,_report.Won ? $"생존 아군   {SurvivorsText(_report)}" :
                ReviewAdvice(b,true),941,first.Id!=0 ? 94 : 66,938,53,27,Gold).name="ReviewSummary";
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
