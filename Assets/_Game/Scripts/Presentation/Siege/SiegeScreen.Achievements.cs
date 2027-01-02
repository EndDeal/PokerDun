using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;
using Progress = PokerDungeon.Application.Siege.SiegeAchievements.Progress;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private const string AchievementGreen = "#A8F2D6";
        private static readonly string[] AchievementChapters = { "발견", "종족", "전투", "위업" };
        private static readonly string[] AchievementNames =
        {
            "첫 계약", "마물 연구가", "왕국의 정찰자", "유물 감정사",
            "무리의 우두머리", "망자의 지휘관", "강철 수호자", "심연의 칼날",
            "성왕의 대적자", "마왕성의 주인", "지옥의 문지기", "지옥의 개척자",
            "첫 고비를 넘어", "꺾이지 않는 깃발", "마왕군의 전설", "내 손으로 만든 로열"
        };

        private static string AchievementGoal(int i) => i switch
        {
            0 => "본게임에서 첫 몬스터 소환",
            1 => "몬스터 40종 소환",
            2 => "침입자 9종과 전투",
            3 => "서로 다른 유물 60종 획득",
            >= 4 and < 8 => $"{Tribes[i-4]} 특성 발동   ·   {Goals[i-4]}",
            8 => "엘리트와 중간·최종 보스 만나기",
            9 => "쉬움 50라운드 승리",
            10 => "쉬움부터 어려움까지 승리",
            11 => "지옥 10까지 난이도 해금",
            12 or 13 or 14 => $"한 마리로 {(i-11)*10}라운드 연속 생존",
            _ => "특수 카드로 로열 플러시 완성"
        };

        private void CodexChapters(RectTransform page, SiegeAchievements achievements)
        {
            for (int i=0; i<Sections.Length; i++)
            {
                int tab=i;
                bool active=i==_section;
                var progress=i switch
                {
                    0 => new Progress(_codex.DiscoveredMonsters,Monsters.Length),
                    1 => new Progress(_codex.DiscoveredInvaders,Invaders.Length),
                    2 => new Progress(_codex.DiscoveredRelics,Names.Length),
                    3 => new Progress(achievements.Completed,SiegeAchievements.Count),
                    4 => new Progress(_codex.Career.UsedCards,SiegeCareer.CardCount),
                    _ => new Progress(_codex.Career.VisitedEvents,SiegeRun.EncounterCount)
                };
                var item=Pic(page,null,349+i*172,76,164,84,active ? "#513952" : "#32243F");
                Click(item,Sections[i],()=>{ _section=tab; SetFilter(-1,-1); });
                Label(item,Sections[i],82,23,156,39,27,active ? Gold : White);
                string caption=$"{progress.Value} / {progress.Goal}";
                if (active) caption+=$"  {progress.Percent}%";
                Label(item,caption,82,59,156,34,active ? 21 : 23,
                    progress.Complete ? AchievementGreen : active ? Gold : Lilac).name="Collection"+i;
                if (active) Pic(item,null,82,82,160,4,Gold);
            }
        }

        private void AchievementPage(SiegeAchievements achievements)
        {
            for (int i=0; i<AchievementChapters.Length; i++)
            {
                int chapter=i;
                ChapterButton(_slots,AchievementChapters[i],111+220*i,46,210,68,i==_page,
                    ()=>TurnPage(chapter-_page),Gold,26);
            }
            for (int i=0; i<PageSize; i++)
            {
                int id=_page*PageSize+i;
                var progress=achievements[id];
                bool selected=_cosmeticPreview==id;
                var strip=Pic(_slots,null,441,152+123*i,856,113,
                    selected ? "#59405C" : progress.Complete ? "#433046" : "#2D233D");
                Click(strip,"Achievement"+id,()=>{ _cosmeticPreview=id; _cosmeticSaveFailed=false; Redraw(); });
                string color=progress.Complete ? Gold : Lilac;
                Pic(strip,null,3,56,5,107,progress.Complete ? Gold : IndexEdge);
                Pic(strip,null,64,56,74,74,"#1E162B").localRotation=Quaternion.Euler(0,0,45);
                Pic(strip,CosmeticIcon(id),64,56,76,76,progress.Complete ? White : "#B6A6C9");
                Label(strip,AchievementNames[id],336,34,438,48,30,color).alignment=TextAlignmentOptions.Left;
                Label(strip,AchievementGoal(id),336,78,438,45,24,White).alignment=TextAlignmentOptions.Left;
                Label(strip,$"{progress.Value} / {progress.Goal}",626,40,148,43,26,White).name="Progress"+id;
                ProgressBar(strip,626,76,142,progress,progress.Complete ? Gold : "#B698FF");
                if (progress.Complete)
                    Pic(strip,null,730,32,14,14,Gold).localRotation=Quaternion.Euler(0,0,45);
                Label(strip,progress.Complete ? "달성" : "진행 중",progress.Complete ? 791 : 777,32,progress.Complete ? 96 : 138,43,25,
                    progress.Complete ? Gold : Lilac).name="Status"+id;
                bool worn=EquippedTitle==id || EquippedBack==id;
                string action=worn ? "장착 중" : progress.Complete ? "꾸미기" : "미리보기";
                Pic(strip,null,776,79,139,44,selected ? "#28162D" : ArchiveInk);
                Label(strip,action+"  >",776,79,137,43,22,worn ? AchievementGreen : Gold);
            }
            if (_cosmeticPreview>=0) CosmeticRewards(achievements);
            else RelicGoals(achievements);
        }

        private void ProgressBar(RectTransform parent, float x, float y, float width, Progress progress, string color)
        {
            var fill=Gauge(parent,x,y,width,color);
            fill.localScale=new Vector3((float)progress.Value/progress.Goal,1,1);
        }

        private void GoalSilhouette(RectTransform parent,int id,float x,float y,float size)
        {
            // Tinting the sprite multiplies its dark pixels. Use only the silhouette on this page.
            var mask=Pic(parent,Icon(id),x,y,size,size);
            mask.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic=false;
            Pic(mask,null,size*.5f,size*.5f,size,size,"#C9AEF6").name="GoalSilhouette";
        }

        private void RelicGoals(SiegeAchievements achievements)
        {
            Pic(_detail,null,270,338,516,656,"#2D213B");
            ArchiveTitle(_detail,270,45,462,216);
            Label(_detail,"유물 해금",270,45,202,48,30,Gold);
            int unlocked=achievements.DiscoveryUnlocks;
            int total=_data.DiscoveryRelics.Length;
            Label(_detail,$"발견 보상   {unlocked} / {total}",270,88,466,38,25);
            if (achievements.NextGoal==0)
                Label(_detail,"발견 보상 모두 해금",270,174,462,62,26,AchievementGreen).name="NextGoal";
            else
            {
                int goal=achievements.NextGoal;
                int count=achievements.NextRelics.Count;
                Label(_detail,$"다음 유물 {count}종    {_codex.DiscoveredRelics} / {goal}종 발견",270,126,471,38,25,Gold).name="NextGoal";
                for (int i=0; i<count; i++)
                {
                    int id=achievements.NextRelics[i];
                    var tile=Pic(_detail,null,270+(i-(count-1)*.5f)*126,193,112,86,"#504064");
                    GoalSilhouette(tile,id,56,43,74);
                    Click(tile,"NextRelic"+id,()=>OpenRelicGoal(id));
                }
            }
            ArchiveTitle(_detail,270,267,462,216);
            Label(_detail,"종족별 해금",270,267,230,46,27,Gold);
            for (int i=0; i<4; i++)
            {
                int id=44+i;
                var progress=achievements[4+i];
                var row=Pic(_detail,null,270,332+75*i,474,70,"#392B48");
                Click(row,"TraitRelic"+id,()=>OpenRelicGoal(id));
                if (_codex.KnowsRelic(id)) Pic(row,Icon(id),37,35,57,57);
                else GoalSilhouette(row,id,37,35,57);
                Label(row,$"{Tribes[i]} {Goals[i]}",184,25,225,42,24,Tints[i]).alignment=TextAlignmentOptions.Left;
                ProgressBar(row,178,55,208,progress,Tints[i]);
                Label(row,progress.Complete ? "해금 완료" : $"{progress.Value} / {progress.Goal}",365,34,143,45,23,
                    progress.Complete ? AchievementGreen : White).name="TraitGoal"+i;
                Label(row,">",451,33,34,44,23,Gold);
            }
            Label(_detail,"새 유물은 다음 판부터 등장",270,634,488,44,22,Lilac).name="RelicGoalHint";
        }

        private void OpenRelicGoal(int id)
        {
            _section=2;
            SetFilter(-1,-1,id);
        }
    }
}
