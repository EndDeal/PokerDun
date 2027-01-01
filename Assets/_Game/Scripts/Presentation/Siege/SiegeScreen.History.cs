using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        private bool _byTank;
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
        }

        private void SettleHistory()
        {
            if (!_history.Add(_run,DateTime.Now,EquippedTitle,EquippedBack)) return;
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
            _reviewOpen=false;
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
            ButtonAt(panel,_reviewOpen ? "돌아가기" : _difficultyOpen ? "뒤로" : _report!=null ? "목록" : "닫기",1380,86,214,79,CloseArchive,true,White,26);
            ArchiveRule(panel,774,145,1428);
            return panel;
        }

        private static string SurvivorsText(SiegeRecord record) =>
            record.Survivors<0 ? "—" : $"{record.Survivors}마리";

        private void HistoryPage()
        {
            var list=_history.Records;
            if (_reviewOpen && _report?.LastBattle!=null) { ReviewPage(); return; }
            if (_report!=null) { ReportPage(); return; }
            var panel=ArchivePanel("전적",_historyFailed ? "전적 저장 실패  게임을 닫기 전에 저장 공간을 확인하세요" :
                $"본게임   {list.Count} / {SiegeHistory.Capacity}판        최신순");
            if (list.Count==0)
            {
                ArchiveTitle(panel,774,350,654,208);
                Pic(panel,"CodexBook",774,350,142,142);
                Label(panel,"아직 끝낸 판이 없어요",774,496,1250,64,34,Gold,true);
                Label(panel,"한 판을 마치면 아군이 주고받은 피해를 볼 수 있어요. 연습 전투는 제외해요.",774,569,1350,64,26,Lilac);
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
            ButtonAt(panel,"공격 1위   "+Champion(_attackOrder,false),413,200,706,87,()=>SortReport(false),true,!_byTank ? Gold : White,26);
            ButtonAt(panel,"탱킹 1위   "+Champion(_tankOrder,true),1135,200,706,87,()=>SortReport(true),true,_byTank ? Gold : White,26);
            ArchiveRule(panel,_byTank ? 1135 : 413,229,525);
            string[] heads={"몬스터","소환 라운드","준 피해","받은 피해","막은 피해","탱킹 합계","처치"};
            int[] xs={261,538,716,894,1072,1250,1417};
            int sortedColumn=_byTank ? 5 : 2;
            for (int j=0;j<xs.Length;j++)
                Label(panel,heads[j],xs[j],278,179,45,24,j==sortedColumn ? Gold : "#DCC7AA");
            var order=_byTank ? _tankOrder : _attackOrder;
            for (int row=0;row<ReportRows;row++)
            {
                int index=_fighterPage*ReportRows+row;
                if (index>=order.Length) break;
                var f=order[index];
                var strip=Pic(panel,null,774,335+row*58,1428,56,row%2==0 ? "#382944" : "#30233B");
                strip.name="FighterRow";
                Pic(strip,"Units/"+f.Key,43,28,53,53,"#FFFFFF",0);
                Pic(strip,null,xs[sortedColumn]-60,28,170,56,"#AA773035");
                Label(strip,UnitName(f.Key),232,28,325,51,24,GradeColors[UnitGrade(f.Key)]);
                int[] values={f.Wave,f.Dealt,f.Taken,f.Blocked,f.Taken+f.Blocked,f.Kills};
                for (int j=1;j<xs.Length;j++)
                    Label(strip,values[j-1].ToString("N0"),xs[j]-60,28,167,51,25,j==sortedColumn ? Gold : White);
            }
            Pic(panel,null,274,659,2,44,ArchiveBrass);
            Label(panel,"보유 유물",174,659,212,59,25,"#DCC7AA");
            for (int j=0;j<record.Relics.Length;j++)
            {
                int id=record.Relics[j];
                var icon=Pic(panel,Icon(id),328+j*72,659,63,63);
                Tip(icon,()=>Names[id]+"\n"+RelicCopy(id));
            }
            ReportPager(panel,_fighterPage,order.Length,delta=>_fighterPage+=delta);
            ReportExtras(panel,record);
        }
    }
}
