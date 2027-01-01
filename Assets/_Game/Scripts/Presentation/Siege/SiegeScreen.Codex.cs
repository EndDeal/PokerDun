using System;
using System.Linq;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private static readonly string[] Sections={"몬스터","침입자","유물","업적","특수 카드","운 시험"};
        private static readonly string[] Invaders={"knight","guard","mage","king","midboss","finalboss","raider","bastion","bomber"};
        private static readonly string[] Goals={"연타","부활","피해 감소","치명타"};
        private static readonly int[] OpenEnds={120,220,300,380,460,600};
        private static readonly int[] FlipEnds={80,150,210,270,330,400,480,600};
        private const string UnknownInk="#0C0914";
        private const string IndexEdge="#58435A";
        private int _section,_page,_entry,_facet=-1,_rankFilter=-1;
        private bool _codexOpen,_choosingRank;
        private int[] _results;
        private RectTransform _detail, _slots, _selectedCell;
        private Image _bookImage, _portrait;
        private Sprite[] _bookFrames, _portraitFrames;
        private int[] _bookEnds;
        private float _bookTime;
        private int PageSize => _section switch { 3 => 4, 4 or 5 => 8, _ => _desktop ? 24 : 12 };
        private int PageCount => Mathf.Max(1,(_results.Length+PageSize-1)/PageSize);
        private int SectionCount => _section switch
        {
            0 => Monsters.Length, 1 => Invaders.Length, 2 => Names.Length, 3 => SiegeAchievements.Count,
            4 => SiegeCareer.CardCount, _ => SiegeRun.EncounterCount
        };

        private string EntryKey(int id) => _section==0 ? Suits[id/10].ToString()+(id%10) :
            _section==1 ? Invaders[id] : null;

        private bool Known(int id) => _section==2 ? _codex.KnowsRelic(id) : _codex.KnowsUnit(EntryKey(id));

        private void OpenCodex()
        {
            _codexOpen=true;
            _section=0;
            SetFilter(-1,-1);
        }

        private void CloseCodex()
        {
            if (_choosingRank) { _choosingRank=false; Redraw(); return; }
            _codexOpen=false;
            _portrait=_bookImage=null;
            _portraitFrames=_bookFrames=null;
            _protectUntil=Time.unscaledTime+.18f;
            Redraw();
        }

        private void SetFilter(int facet,int rank,int selected = -1)
        {
            _cosmeticPreview=_section==3 ? selected : -1;
            _cosmeticSaveFailed=false;
            _facet=facet;
            _rankFilter=rank;
            _choosingRank=false;
            // Do not infer a hidden relic's tags by comparing filter results.
            _results=Enumerable.Range(0,SectionCount).Where(i=>_section switch
            {
                0 => (facet<0 || i/10==facet) && (rank<0 || i%10==rank),
                2 => facet<0 || Known(i) && _data.RelicSynergies[i].Contains(facet),
                _ => true
            }).ToArray();
            int index=selected<0 ? 0 : Math.Max(0,Array.IndexOf(_results,selected));
            _page=index/PageSize;
            _entry=_results.Length>0 ? _results[index] : -1;
            Redraw();
        }

        private void TurnPage(int delta)
        {
            int next=_page+delta;
            if (_choosingRank || next<0 || next>=PageCount) return;
            _page=next;
            _entry=_results[next*PageSize];
            _cosmeticPreview=-1;
            _cosmeticSaveFailed=false;
            Redraw();
        }

        private void AnimateCodex()
        {
            if (_bookImage && _bookFrames!=null)
            {
                int time=(int)((Time.unscaledTime-_bookTime)*1000), index=0;
                while(index<_bookEnds.Length-1 && time>=_bookEnds[index]) index++;
                _bookImage.sprite=_bookFrames[index];
                if (time>=600) _bookFrames=null;
            }
            if (_portrait && _portraitFrames!=null)
                _portrait.sprite=_portraitFrames[(int)(Time.unscaledTime*5.55f)%_portraitFrames.Length];
        }

        private RectTransform ChapterButton(RectTransform parent,string text,float x,float y,float w,float h,
            bool selected,Action action,string color=Gold,int size=25)
        {
            var item=Pic(parent,null,x,y,w,h,selected ? "#513952" : "#32243F");
            Click(item,text,action);
            if (selected)
            {
                Pic(item,null,w/2,h-4,w-8,4,color);
                Pic(item,null,w/2,h-4,9,9,color).localRotation=Quaternion.Euler(0,0,45);
            }
            Label(item,text,w/2,h/2,w-10,h-8,size,selected ? color : White,selected);
            return item;
        }

        private void BookSpine(RectTransform page)
        {
            Pic(page,null,948,473,10,646,"#110D1D");
            Pic(page,null,948,473,2,646,"#675062");
            for (int i=0;i<3;i++)
            {
                int y=202+i*270;
                Pic(page,null,948,y,22,8,ArchiveBrass);
                Pic(page,null,948,y-2,18,2,ArchiveLeaf);
            }
        }

        private void PortraitPlate(float y,bool relic,bool known)
        {
            // Keep silhouettes readable without exposing the rank of an undiscovered entry.
            float height=relic ? 172 : known && _section==0 ? 152 : 210;
            Pic(_detail,null,270,y,346,height,known ? ArchiveInk : "#52425F");
            for (int i=0;i<4;i++)
            {
                int dx=i%2==0 ? -1 : 1, dy=i<2 ? -1 : 1;
                Pic(_detail,null,270+dx*161,y+dy*(height/2-1),24,2,ArchiveBrass);
                Pic(_detail,null,270+dx*172,y+dy*(height/2-9),2,18,ArchiveBrass);
            }
        }

        private void CodexPage()
        {
            Shade();
            bool opening=!_bookImage;
            var page=Pic(_modal,"Panel",800,450,1548,862);
            page.name="Codex";
            Dialog(page,.99f);
            Pic(page,null,774,431,1492,804,ArchiveInk);
            ArchiveRule(page,774,126,1452);
            _bookFrames=Strip(opening ? "CodexOpen" : "CodexFlip");
            _bookEnds=opening ? OpenEnds : FlipEnds;
            _bookTime=Time.unscaledTime;
            _bookImage=Pic(page,null,91,75,92,92).GetComponent<Image>();
            _bookImage.sprite=_bookFrames[0];
            Label(page,"도감",195,79,121,68,38,Gold,true);
            var achievements=new SiegeAchievements(_codex,_data);
            CodexChapters(page,achievements);
            var close=ButtonAt(page,"닫기",1400,78,181,79,CloseCodex,true,White,26);
            close.name="도감 닫기";
            BookSpine(page);
            _detail=Node(page,"CodexDetail",1230,480,540,678);
            _slots=Node(page,"Index",488,477,882,682);
            if (_section>=3)
            {
                _portrait=null;
                _portraitFrames=null;
                if (_section==3) AchievementPage(achievements);
                else AdventureIndex();
                CodexNavigation(page);
                return;
            }
            if (_section==0)
            {
                for(int c=-1;c<4;c++)
                {
                    int filter=c;
                    ChapterButton(_slots,c<0 ? "전체" : Symbols[c]+" "+Tribes[c],65+(c+1)*133,46,125,68,
                        _facet==c,()=>SetFilter(filter,_rankFilter),c<0 ? Gold : Tints[c],23);
                }
                ChapterButton(_slots,_rankFilter<0 ? "족보 선택" : Ranks[_rankFilter],778,46,204,68,
                    _rankFilter>=0,()=>{_choosingRank=true; Redraw();},Gold,22);
            }
            else if (_section==2)
            {
                for(int tag=-1;tag<8;tag++)
                {
                    int pick=tag;
                    ChapterButton(_slots,tag<0 ? "전체" : SynergyNames[tag],48+98*(tag+1),46,92,68,
                        _facet==tag,()=>SetFilter(pick,-1),tag<0 ? Gold : SynergyColors[tag],26);
                }
            }
            else
            {
                ArchiveTitle(_slots,440,46,770,176);
                Label(_slots,"침입 기록",440,46,730,64,28,Gold);
            }
            _selectedCell=null;
            int offset=_page*PageSize;
            int cols=_section==1 ? 3 : _desktop ? 6 : 4;
            int rows=_section==1 ? 3 : _desktop ? 4 : 3;
            float w=882f/cols, h=490f/rows;
            for(int i=0;i<PageSize && offset+i<_results.Length;i++)
            {
                int id=_results[offset+i];
                bool seen=Known(id);
                var cell=Pic(_slots,null,(i%cols+.5f)*w,93+(i/cols+.5f)*h,w-12,h-12,IndexEdge);
                Click(cell,"Entry"+id,()=>SelectEntry(id,cell));
                float x=(w-12)/2,y=(h-12)/2;
                Pic(cell,null,x,y,w-20,h-20,seen ? "#2D223B" : "#514360");
                float side=_section==1 ? 140 : _section==2 ? (_desktop ? 76 : 93) : h-33;
                string color=seen ? "#FFFFFF" : UnknownInk;
                if (_section!=2)
                {
                    string key=EntryKey(id);
                    Pic(cell,"Units/"+key,x,y,side,side,color,0);
                }
                else Pic(cell,Icon(id),x,y,side,side,color);
                if (seen && _section==0)
                    Label(cell,Symbols[id/10].ToString(),21,21,34,32,25,Tints[id/10]);
                if (id==_entry) SelectEntry(id,cell);
            }
            if (_results.Length==0)
            {
                Label(_slots,"발견한 유물 없음",441,320,748,65,31,Lilac);
                _portrait=null;
                Label(_detail,"이 시너지의 유물을 얻으면 등록",270,332,518,88,25,Lilac);
            }
            CodexNavigation(page);
        }

        private void CodexNavigation(RectTransform page)
        {
            if (PageCount>1)
            {
                ArchiveTitle(_slots,441,635,232,144);
                ButtonAt(_slots,"이전 쪽",198,635,206,82,()=>TurnPage(-1),_page>0,White,24);
                Label(_slots,$"{_page+1} / {PageCount}",441,635,194,59,28,Gold);
                ButtonAt(_slots,"다음 쪽",684,635,206,82,()=>TurnPage(1),_page+1<PageCount,White,24);
            }
            if (_choosingRank) RankChoices(page);
            if (_saveFailed) Label(page,"도감 저장 실패",1207,800,420,44,22,"#FFACA2");
        }

        private void RankChoices(RectTransform page)
        {
            var cover=Pic(page,null,774,431,1548,862,"#100C1AEF");
            Click(cover,"목록으로",()=>{ _choosingRank=false; Redraw(); });
            var box=Pic(cover,"Panel",774,431,946,738);
            ArchiveTitle(box,473,85,798,232);
            Label(box,"소환 족보",473,85,621,69,34,Gold,true);
            for(int i=0;i<10;i++)
            {
                int rank=i;
                ChapterButton(box,Ranks[i],260+i%2*426,182+(i/2)*91,405,78,i==_rankFilter,
                    ()=>SetFilter(_facet,rank),RankColor(i),27);
            }
            ButtonAt(box,"모든 족보",473,650,331,90,()=>SetFilter(_facet,-1));
        }
        private void SelectEntry(int id, RectTransform cell)
        {
            if (_selectedCell) _selectedCell.GetComponent<Image>().color=Ink(IndexEdge);
            _entry=id;
            _selectedCell=cell;
            cell.GetComponent<Image>().color=Ink(Gold);
            Clear(_detail);
            _portraitFrames=null;
            bool known=Known(id);
            string key=EntryKey(id);
            string color=!known ? "#B6A6C9" : _section==1 ? Gold :
                GradeColors[_section==2 ? RelicGrade(id) : UnitGrade(key)];
            Pic(_detail,null,270,340,510,644,"#2D213B");
            ArchiveRule(_detail,270,19,490);
            Pic(_detail,null,270,660,490,2,ArchiveBrass);
            bool monster=known && _section==0;
            if (monster) MonsterRecordHeader(id,cell,false);
            else Label(_detail,known ? _section==2 ? Names[id] : UnitName(key) : "미발견",
                270,80,480,62,34,color,true);
            float portraitY=monster ? 173 : known && _section==2 ? 199 : 220;
            PortraitPlate(portraitY,_section==2,known);
            float side=_section==2 ? 153 : monster ? 156 : 212;
            var image=Pic(_detail,_section==2 ? Icon(id) : "Units/"+key,270,portraitY,side,side,
                known ? "#FFFFFF" : UnknownInk,_section==2 ? -1 : 0);
            _portrait=image.GetComponent<Image>();
            if (!known)
            {
                Label(_detail,_section switch
                {
                    0=>"첫 소환 시 등록", 1=>"첫 전투 시 등록", _=>"첫 획득 시 등록"
                },270,396,480,68,26,White);
                int discoveryGoal=_section==2 ? _data.DiscoveryGoal(id) : 0;
                if (discoveryGoal>0)
                {
                    int goal=discoveryGoal, value=_codex.DiscoveredRelics;
                    Label(_detail,$"서로 다른 유물   {Math.Min(value,goal)} / {goal}",270,484,474,64,27,Gold);
                    Label(_detail,value>=goal ? "시작 유물 · 엘리트 보상 · 보부상" : "조건 달성 시 다음 판부터 등장",270,551,480,54,23,Lilac);
                }
                else if (_section==2 && id>=44 && id<48)
                {
                    int c=id-44, goal=_data.TraitGoals[c], value=_codex.TraitTotal(c);
                    Label(_detail,$"{Tribes[c]} {Goals[c]}   {Math.Min(value,goal)} / {goal}",270,484,474,64,27,Tints[c]);
                    Label(_detail,value>=goal ? "시작 유물 · 엘리트 보상 · 보부상" : "조건 달성 시 다음 판부터 등장",270,551,480,54,23,Lilac);
                }
                return;
            }
            if (_section==2)
            {
                int grade=RelicGrade(id);
                bool marketOnly=_data.MarketOnlyRelics.Contains(id);
                string where=marketOnly ? "보부상 전용" : id==9 ?
                    "엘리트 보상 · 보부상" : "시작 · 엘리트 보상 · 보부상";
                Label(_detail,$"<color={color}>{Grades[grade]}</color>   {where}",270,308,484,40,23);
                string price=$"정가  마력 {_data.Prices[id]}";
                if (!marketOnly && grade>=3)
                    price+=$"    보상 추첨 가중치 {_data.EliteHighGradeWeight}배";
                Label(_detail,price,270,347,484,37,22,Lilac);
                var effect=Label(_detail,RelicCopy(id),270,426,484,128,26);
                effect.lineSpacing=14;
                for(int j=0;j<2;j++)
                {
                    int tag=_data.RelicSynergies[id][j];
                    var chip=ChapterButton(_detail,SynergyNames[tag],152+236*j,521,219,66,true,()=>SetFilter(tag,-1),SynergyColors[tag]);
                    chip.name="시너지 "+SynergyNames[tag];
                }
                if (_facet>=0)
                    {
                    Label(_detail,$"2세트  {SynergyEffect(_facet,2,_data)}",270,574,504,32,22,Lilac);
                    Label(_detail,$"4세트  {SynergyEffect(_facet,4,_data)}",270,605,504,32,22,Lilac);
                    Label(_detail,$"6세트  {SynergyEffect(_facet,6,_data)}",270,636,504,32,22,Gold);
                }
                return;
            }
            _portraitFrames=Strip("Idle/"+key);
            var stats=_data[key is "midboss" or "finalboss" ? "king" : key];
            if (_section==0)
            {
                int clan=id/10, r=id%10;
                Label(_detail,$"<color={Tints[clan]}>{Symbols[clan]}  {Tribes[clan]}</color>   <color={color}>{Grades[UnitGrade(key)]}</color>",270,276,480,45,27);
                Label(_detail,$"HP  {stats.Hp}      공격력  {stats.Attack}",270,316,480,40,26);
                if (stats.HasSignature)
                {
                    bool tactics=_run==null || _run.TacticsEnabled || _run.IsPractice;
                    var title=tactics && key=="d7" ? "수호  ·  "+TacticName(key) : "첫 공격  ·  "+Special(key);
                    Label(_detail,title,270,357,480,38,25,Lilac);
                    var detail=tactics ? TacticDetail(stats,_data.GuardSharePercent) : SkillDetail(stats);
                    Label(_detail,detail,270,406,492,59,22).lineSpacing=4;
                }
                else Label(_detail,Special(key),270,386,480,52,25,Lilac);
                Pic(_detail,null,270,445,409,2,ArchiveBrass);
                Label(_detail,Ranks[r],270,472,474,41,26,Gold);
                Label(_detail,SummonRules[r],270,511,488,41,23);
                var totals=Pic(_detail,null,270,595,486,108,ArchiveInk);
                if (_codex.Career.Summons(id)==0)
                    Label(totals,_codex.PersonalBests.Get(id,SiegeBestStat.Kills)==null
                        ? "아직 전투 기록이 없어요" : "이전 판은 개인 최고 기록에서 확인하세요",
                        243,54,464,64,24,Lilac).name="CareerEmpty";
                else
                {
                    Label(totals,"누적 소환",75,30,138,42,22,Lilac);
                    Label(totals,"준 피해",243,30,174,42,22,Lilac);
                    Label(totals,"함께한 승리",411,30,144,42,22,Lilac);
                    Label(totals,$"{_codex.Career.Summons(id):N0}마리",75,76,144,44,23).name="CareerSummons";
                    Label(totals,$"{_codex.Career.Damage(id):N0}",243,76,190,44,23,Gold).name="CareerDamage";
                    Label(totals,$"{_codex.Career.Wins(id):N0}판",411,76,144,44,23,AchievementGreen).name="CareerWins";
                }
            }
            else
            {
                string type=id switch { 3=>"엘리트", 4=>"중간 보스", 5=>"최종 보스", _=>"왕국군" };
                Label(_detail,type,270,350,470,57,28,Gold);
                Label(_detail,$"기본 HP  {stats.Hp}      공격력  {stats.Attack}",270,418,488,52,26);
                Label(_detail,Special(key),270,478,480,52,25,Lilac);
                Label(_detail,id switch
                {
                    3=>"10, 20, 40라운드", 4=>"30라운드", 5=>"50라운드", >=6=>"어려움부터 등장", _=>"뒤로 갈수록 강해져요"
                },270,547,488,58,25);
                if (id>=6)
                    Label(_detail,id switch { 6=>"돌격을 막을 아군을 앞에 놓으세요", 7=>"체력이 높아 오래 버텨요", _=>"폭발에 대비해 아군을 흩어 놓으세요" },270,605,482,52,24,Gold);
                if (id is 3 or 4 or 5)
                    Label(_detail,id switch
                    {
                        3 => "중앙 검기, 부채꼴 검기, 낙뢰 순서예요",
                        4 => "첫 기습은 후열을 노려요",
                        _ => "세 번째 공격은 더 넓게 벱니다"
                    },270,605,482,52,24,Gold);
            }
        }
    }
}
