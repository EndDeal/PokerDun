using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using PokerDungeon.Application.Siege;
using PokerDungeon.Infrastructure;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private SiegeHistory _history;
        private SiegeHistoryStore _historyStore;
        private System.Threading.Tasks.Task<bool> _historyWrite;
        private bool _historyOpen, _difficultyOpen, _unlockedDifficulty, _historyFailed;
        private int _difficulty, _historyPage, _fighterPage;
        private IReadOnlyList<int> _retryOpening;
        private SiegeRecord _report;
        private SiegeFighterRecord[] _attackOrder, _tankOrder;
        private bool _byTank, _journeyOpen;
        private const int ReportRows = 5;

        private static string DifficultyName(int level) => level switch
        {
            0 => "쉬움", 1 => "보통", 2 => "어려움", _ => "지옥 "+(level-2)
        };

        private void LoadHistory()
        {
            if (!UnityEngine.Application.isBatchMode && !string.IsNullOrEmpty(UnityEngine.Application.persistentDataPath))
                _historyStore=new SiegeHistoryStore(Path.Combine(UnityEngine.Application.persistentDataPath,"SiegeHistory.json"));
            _history=_historyStore?.Load() ?? new SiegeHistory();
            _difficulty=_codex.HighestDifficulty;
            RecoverCareer();
        }

        private void SettleHistory()
        {
            if (!_history.Add(_run,DateTime.Now,EquippedTitle,EquippedBack)) return;
            RecordCareer(_history.Records[0]);
            EndProgress();
            if (_run.Phase=="won" && _codex.CompleteDifficulty(_run.Difficulty))
            {
                _unlockedDifficulty=true;
                _profileDirty=true;
                QueueProfile();
            }
            // The list can change only once per game. All paths to another game join the writer first.
            if (_historyStore==null) return;
            var store=_historyStore;
            var records=_history;
            _historyWrite=System.Threading.Tasks.Task.Run(()=>store.Save(records));
        }

        private void FinishHistoryWrite()
        {
            if (_historyWrite==null) return;
            var write=_historyWrite;
            _historyWrite=null;
            _historyFailed=!CompleteWrite(write,"history");
        }

        private void OpenHistory()
        {
            _reviewOpen=_journeyOpen=false;
            _historyOpen=true;
            _historyPage=0;
            Redraw();
        }

        private void OpenDifficulty()
        {
            _difficultyOpen=true;
            // Capture only the previous offer. ReturnToTitle flushes both saves and releases the run.
            bool retry=!Practice && _run?.Phase is "won" or "lost";
            _retryOpening=retry ? _run.Opening : null;
            if (retry) _difficulty=_run.Difficulty;
            _difficultyPage=(retry ? _difficulty : _codex.HighestDifficulty)/DifficultiesPerPage;
            if (_run!=null) ReturnToTitle();
            else Redraw();
        }

        private void StartDifficulty(int level)
        {
            if (!_practiceDone || !_difficultyOpen || _run!=null || level<0 || level>_codex.HighestDifficulty) return;
            if (HasResume)
            {
                _replacePrompt=true;
                _replaceLevel=level;
                _protectUntil=Time.unscaledTime+.2f;
                Redraw();
                return;
            }
            LaunchDifficulty(level);
        }

        private void LaunchDifficulty(int level)
        {
            _difficultyOpen=false;
            if (level!=_difficulty) _retryOpening=null;
            _difficulty=level;
            _protectUntil=Time.unscaledTime+.18f;
            StartSession(false);
        }

        private void CloseArchive()
        {
            if (_reviewOpen) _reviewOpen=false;
            else if (_journeyOpen) _journeyOpen=false;
            else if (_report!=null)
            {
                _report=null;
                _attackOrder=_tankOrder=null;
            }
            else
            {
                _difficultyOpen=_historyOpen=false;
                _retryOpening=null;
            }
            _protectUntil=Time.unscaledTime+.15f;
            Redraw();
        }

        private RectTransform ArchivePanel(string title,string subtitle)
        {
            Shade();
            var panel=Pic(_modal,"Panel",800,450,1548,862);
            panel.name="Archive";
            Dialog(panel,.99f);
            Pic(panel,null,774,431,1492,804,ArchiveInk);
            if (subtitle==null)
            {
                ArchiveTitle(panel,774,86,934,310);
                Label(panel,title,774,86,820,68,42,Gold,true);
            }
            else
            {
                Pic(panel,null,383,86,2,50,ArchiveBrass);
                Label(panel,title,213,86,334,64,37,Gold,true);
                Label(panel,subtitle,818,86,856,60,_report==null ? 26 : 23,"#E0CDE7");
            }
            ButtonAt(panel,_reviewOpen || _journeyOpen ? "돌아가기" : _difficultyOpen ? "뒤로" : _report!=null ? "목록" : "닫기",1380,86,214,79,CloseArchive,true,White,26);
            ArchiveRule(panel,774,145,1428);
            return panel;
        }

        private static string SurvivorsText(SiegeRecord record) =>
            record.Survivors<0 ? "—" : $"{record.Survivors}마리";

        private void HistoryPage()
        {
            var list=_history.Records;
            if (_reviewOpen && _report?.LastBattle!=null) { ReviewPage(); return; }
            if (_journeyOpen && _report?.HasJourney==true) { JourneyPage(); return; }
            if (_report!=null) { ReportPage(); return; }
            var panel=ArchivePanel("전적",_historyFailed ? "전적 저장 실패   저장 공간을 확인하세요" :
                $"본게임   {list.Count} / {SiegeHistory.Capacity}판        최신순");
            if (list.Count==0)
            {
                ArchiveTitle(panel,774,350,654,208);
                Pic(panel,"CodexBook",774,350,142,142);
                Label(panel,"아직 끝낸 판이 없어요",774,496,1250,64,34,Gold,true);
                Label(panel,"연습 전투는 기록되지 않아요.",774,569,1350,64,26,Lilac);
                return;
            }
            string[] heads={"종료 시각","난이도","결과","라운드","생존 아군","소환 수"};
            int[] xs={243,520,736,923,1130,1322};
            for (int j=0;j<xs.Length;j++) Label(panel,heads[j],xs[j],194,202,52,24,"#DCC7AA");
            for (int row=0;row<ReportRows;row++)
            {
                int index=_historyPage*ReportRows+row;
                if (index>=list.Count) break;
                var item=list[index];
                var strip=Pic(panel,null,774,275+row*96,1428,88,row%2==0 ? "#382944" : "#30233B");
                Click(strip,"전적 "+(index+1),()=>OpenReport(item));
                string resultInk=item.Won ? "#8EEAC1" : "#FF9DAB";
                Pic(strip,null,5,44,4,62,resultInk);
                Pic(strip,null,358,44,2,54,"#674E62");
                string[] values={item.Ended.ToString("yyyy.MM.dd  HH:mm"),DifficultyName(item.Difficulty),
                    item.Won ? "승리" : "패배",item.Wave.ToString(),SurvivorsText(item),item.Fighters.Length.ToString()};
                for (int j=0;j<xs.Length;j++)
                    Label(strip,values[j],xs[j]-60,44,j==0 ? 360 : 189,54,j==0 ? 25 : 28,
                        j==2 ? resultInk : White);
                Label(strip,">",1378,44,66,55,31,Gold);
            }
            ReportPager(panel,_historyPage,list.Count,delta=>_historyPage+=delta);
        }

        private void ReportPager(RectTransform panel,int page,int length,Action<int> move)
        {
            int total=Math.Max(1,(length+ReportRows-1)/ReportRows);
            ArchiveTitle(panel,774,765,264,170);
            ButtonAt(panel,"이전 쪽",500,765,224,86,()=>{move(-1);Redraw();},page>0,White,24);
            Label(panel,$"{page+1} / {total}",774,765,260,68,28,Gold);
            ButtonAt(panel,"다음 쪽",1048,765,224,86,()=>{move(1);Redraw();},page+1<total,White,24);
        }

        private void OpenReport(SiegeRecord record)
        {
            _report=record;
            _attackOrder=record.Fighters.OrderByDescending(f=>f.Dealt).ToArray();
            _tankOrder=record.Fighters.OrderByDescending(f=>f.Taken+f.Blocked).ToArray();
            SortReport(false);
        }

        private void SortReport(bool tank)
        {
            _byTank=tank;
            _fighterPage=0;
            Redraw();
        }

        private static string Champion(SiegeFighterRecord[] order,bool tank)
        {
            if (order.Length==0) return "없음";
            var best=order[0];
            int value=tank ? best.Taken+best.Blocked : best.Dealt;
            return value==0 ? "없음" : $"{UnitName(best.Key)}   {value:N0}";
        }

        private void ReportPage()
        {
            var record=_report;
            string result=record.Won ? "승리" : "패배";
            var panel=ArchivePanel($"{DifficultyName(record.Difficulty)}   {result}",
                $"{record.Ended:yyyy.MM.dd HH:mm}  {record.Wave}라운드  생존 {SurvivorsText(record)}  물약 피해 {record.PotionDamage:N0}");
            bool journey=record.HasJourney;
            int attack=journey ? 327 : 413, tank=journey ? 879 : 1135, width=journey ? 534 : 706;
            ButtonAt(panel,"공격 1위   "+Champion(_attackOrder,false),attack,200,width,87,()=>SortReport(false),true,!_byTank ? Gold : White,26);
            ButtonAt(panel,"탱킹 1위   "+Champion(_tankOrder,true),tank,200,width,87,()=>SortReport(true),true,_byTank ? Gold : White,26);
            ArchiveRule(panel,_byTank ? tank : attack,229,width-125);
            if (journey)
                ButtonAt(panel,"모험 기록",1325,200,326,87,()=>{_journeyOpen=true; Redraw();},true,Gold,28);
            string[] heads=journey ? new[]{"몬스터","소환","준 피해","받은 피해","막은 피해","탱킹 합계","처치","최장 생존"} :
                new[]{"몬스터","소환 라운드","준 피해","받은 피해","막은 피해","탱킹 합계","처치"};
            int[] xs=journey ? new[]{226,430,587,748,907,1071,1224,1392} : new[]{261,538,716,894,1072,1250,1417};
            int sortedColumn=_byTank ? 5 : 2;
            for (int j=0;j<xs.Length;j++)
                Label(panel,heads[j],xs[j],278,journey ? 145 : 179,45,24,j==sortedColumn ? Gold : "#DCC7AA");
            var order=_byTank ? _tankOrder : _attackOrder;
            int leading=order.Length==0 ? 0 : _byTank ? order[0].Taken+order[0].Blocked : order[0].Dealt;
            for (int row=0;row<ReportRows;row++)
            {
                int index=_fighterPage*ReportRows+row;
                if (index>=order.Length) break;
                var f=order[index];
                var strip=Pic(panel,null,774,335+row*58,1428,56,row%2==0 ? "#382944" : "#30233B");
                strip.name="FighterRow";
                Pic(strip,"Units/"+f.Key,43,28,53,53,"#FFFFFF",0);
                bool leader=leading>0 && (_byTank ? f.Taken+f.Blocked : f.Dealt)==leading;
                Pic(strip,null,xs[sortedColumn]-60,28,journey ? 153 : 170,56,leader ? "#AD743D70" : "#AA773020");
                Label(strip,UnitName(f.Key),journey ? 187 : 232,28,journey ? 225 : 325,51,24,GradeColors[UnitGrade(f.Key)]);
                int[] values={f.Wave,f.Dealt,f.Taken,f.Blocked,f.Taken+f.Blocked,f.Kills,f.BestSurvival};
                for (int j=1;j<xs.Length;j++)
                {
                    string value=values[j-1].ToString("N0");
                    if (journey && (j==1 || j==7)) value+="라운드";
                    bool best=leader && j==sortedColumn;
                    string tint=best ? Gold : values[j-1]==0 ? "#ADA1BB" : White;
                    var number=Label(strip,value,xs[j]-60,28,journey ? 147 : 167,51,25,tint,best);
                    if (best) number.name="LeadingScore";
                }
            }
            Pic(panel,null,274,659,2,44,ArchiveBrass);
            Label(panel,"보유 유물",174,659,212,59,25,"#DCC7AA");
            float pitch=Mathf.Min(72,1180f/Mathf.Max(1,record.Relics.Length));
            for (int j=0;j<record.Relics.Length;j++)
            {
                int id=record.Relics[j];
                var icon=Pic(panel,Icon(id),328+j*pitch,659,63,63);
                Tip(icon,()=>Names[id]+"\n"+RelicCopy(id));
            }
            ReportPager(panel,_fighterPage,order.Length,delta=>_fighterPage+=delta);
            ReportExtras(panel,record);
        }

        // The number's sign alone does not say who benefits. An extra knight or a
        // higher fee both use '+'. Round deadlines and bag indices stay neutral.
        private static string VisitOutcome(SiegeVisit visit)
        {
            string color=visit.Positive ? "#8EEAC1" : "#FFAD9C";
            return Regex.Replace(visit.Result.Replace('\n',' '),@"[+−-]\d+%?|\d+%|Lv\. \d+",
                $"<color={color}>$&</color>");
        }

        private void JourneyPage()
        {
            var r=_report;
            var panel=ArchivePanel("모험 기록",
                $"{DifficultyName(r.Difficulty)}    {r.Wave}라운드    {(r.Won ? "승리" : "패배")}      {r.Ended:yyyy.MM.dd  HH:mm}");
            JourneyLeaders(panel,r);
            var left=Pic(panel,null,326,537,532,534,"#30233B");
            const string caption="#D9CBE1";
            Label(left,"최고 족보",96,43,180,49,26,caption);
            Label(left,r.BestHandRank<0 ? "기록 없음" : Ranks[r.BestHandRank],348,r.SpecialRoyal ? 26 : 43,334,45,
                30,r.BestHandRank==9 ? Gold : White,true)
                .name="JourneyHand";
            if (r.SpecialRoyal) Label(left,"특수 카드로 완성",348,63,315,38,22,caption).name="JourneyRoyal";
            ArchiveRule(left,266,91,476);
            int total=r.MagicUses.Sum();
            Label(left,$"특수 카드   {total}장 사용",266,126,480,48,26,caption);
            int cards=0;
            for (int i=0;i<r.MagicUses.Length;i++)
            {
                if (r.MagicUses[i]==0) continue;
                var item=SiegePotion.Glove+i;
                int x=39+258*(cards%2), y=168+41*(cards/2);
                Bottle(left,item,x,y,39);
                Label(left,$"{SpecialName(item)}  {r.MagicUses[i]}회",x+126,y,211,40,23,White)
                    .name="JourneyCard"+i;
                cards++;
            }
            if (total==0) Label(left,"사용한 카드 없음",266,225,505,51,24,Lilac);
            ArchiveRule(left,266,322,476);
            Label(left,"완성한 시너지",266,353,480,46,26,caption);
            int sets=0;
            for (int i=0;i<r.SynergyTiers.Length;i++)
            {
                int level=r.SynergyTiers[i];
                if (level==0) continue;
                int x=55+256*(sets%2), y=392+38*(sets/2);
                Pic(left,i<4 ? "Relics/Suit"+i : "Synergy"+i,x,y,34,34);
                Label(left,$"{SynergyNames[i]}  {level}세트",x+110,y,182,39,24,White)
                    .name="JourneySet"+i;
                sets++;
            }
            if (sets==0) Label(left,"세트 없음",266,440,460,48,25,Lilac);

            ArchiveTitle(panel,1051,298,849,250);
            Label(panel,"운 시험",1051,298,239,48,29,White,true);
            if (r.Visits.Length==0)
                Label(panel,"방문 기록 없음",1051,514,812,64,27,Lilac);
            int top=328;
            int height=r.Visits.Any(v=>v.Passed) ? 96 : 88;
            for (int i=0;i<r.Visits.Length;i++)
            {
                var visit=r.Visits[i];
                int h=visit.Passed ? 60 : height;
                var strip=Pic(panel,null,1051,top+h/2,874,h,i%2==0 ? "#382944" : "#30233B");
                strip.name="JourneyVisit"+i;
                top+=h+8;
                int line=visit.Passed ? h/2 : h/2-20;
                Label(strip,$"{visit.Wave}라운드",84,line,150,40,24,caption);
                Label(strip,visit.Title,339,line,349,41,26,White,true);
                if (visit.Passed)
                {
                    Label(strip,"지나침",687,line,338,40,24,caption).name="VisitResult";
                    continue;
                }
                string choice=visit.Option;
                if (visit.Id==1 || visit.Id==2 && visit.Option=="카드 뽑기")
                    choice=(visit.Choice switch { 0=>"왼쪽", 1=>"가운데", _=>"오른쪽" })+" "+choice;
                Label(strip,choice,687,line,338,40,24,caption);
                Label(strip,visit.Positive ? "성공" : "실패",84,line+41,145,39,23,caption).name="VisitStatus";
                Label(strip,VisitOutcome(visit),511,line+41,694,41,25,White).name="VisitResult";
            }
        }
    }
}
