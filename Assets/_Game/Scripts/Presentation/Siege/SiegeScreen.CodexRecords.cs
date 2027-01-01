using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        // Keep the current index cell, page and filters when switching the detail pane.
        private void MonsterRecordHeader(int id,RectTransform cell,bool records)
        {
            string key=EntryKey(id);
            Label(_detail,UnitName(key),177,60,290,60,32,GradeColors[UnitGrade(key)],true);
            ChapterButton(_detail,records ? "몬스터 정보" : "개인 최고 기록",421,60,180,64,true,()=>
            {
                if (records) SelectEntry(id,cell);
                else ShowMonsterRecords(id,cell);
            },Gold,23);
        }

        private void ShowMonsterRecords(int id,RectTransform cell)
        {
            Clear(_detail);
            _portrait=null;
            _portraitFrames=null;
            Pic(_detail,null,270,340,510,644,"#2D213B");
            ArchiveRule(_detail,270,19,490);
            MonsterRecordHeader(id,cell,true);
            Label(_detail,"한 판에서 한 마리가 세운 최고 기록",270,116,478,39,23,Lilac);
            if (_codex.PersonalBests.Get(id,SiegeBestStat.Kills)==null)
            {
                Pic(_detail,"Units/"+EntryKey(id),270,302,188,188,"#FFFFFF",0);
                Label(_detail,"아직 개인 기록이 없어요",270,459,482,52,28,Gold).name="PersonalBestEmpty";
                Label(_detail,"본게임을 끝내면 승패와 관계없이 기록돼요",270,517,488,44,22,Lilac);
            }
            else
            {
                MonsterRecordRow(id,SiegeBestStat.Kills,201,"최다 처치","마리");
                MonsterRecordRow(id,SiegeBestStat.Damage,327,"준 피해","");
                MonsterRecordRow(id,SiegeBestStat.Survival,453,"최장 연속 생존","라운드");
                MonsterRecordRow(id,SiegeBestStat.Defense,579,"받은 피해 + 막은 피해","");
            }
            Pic(_detail,null,270,660,490,2,ArchiveBrass);
        }

        private void MonsterRecordRow(int id,SiegeBestStat stat,int y,string title,string suffix)
        {
            var best=_codex.PersonalBests.Get(id,stat);
            var row=Pic(_detail,null,270,y,486,118,ArchiveInk);
            row.name="PersonalBest"+stat;
            Pic(row,null,3,59,5,106,stat==SiegeBestStat.Survival ? AchievementGreen : ArchiveBrass);
            Label(row,title,138,25,234,40,23).alignment=TextAlignmentOptions.Left;
            var score=Label(row,best==null ? "기록 없음" : $"{best.Value:N0}{suffix}",
                358,25,218,42,26,best==null ? Lilac : Gold);
            score.name="Score";
            score.alignment=TextAlignmentOptions.Right;
            if (best==null)
            {
                Label(row,"이전 전적에는 연속 생존 정보가 없어요",243,77,456,43,22,Lilac);
                return;
            }
            Label(row,$"{best.SummonedAt}라운드 소환",
                181,61,320,35,22,Lilac).alignment=TextAlignmentOptions.Left;
            Label(row,DifficultyName(best.Difficulty),410,61,114,35,22,Lilac).alignment=TextAlignmentOptions.Right;
            var source=Label(row,$"{best.FinalWave}라운드 {(best.Won ? "승리" : "패배")}",
                119,94,196,35,21,best.Won ? AchievementGreen : "#FFB39A");
            source.name="Result";
            source.alignment=TextAlignmentOptions.Left;
            var ended=Label(row,best.Ended.ToString("yyyy.MM.dd  HH:mm"),350,94,234,35,21,Lilac);
            ended.name="Ended";
            ended.alignment=TextAlignmentOptions.Right;
        }
    }
}
