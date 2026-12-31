using System;
using System.Linq;
using PokerDungeon.Domain.Siege;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private static readonly string[] Sections={"몬스터","침입자","유물"};
        private static readonly string[] Invaders={"knight","guard","mage","king","midboss","finalboss"};
        private static readonly string[] Goals={"연타","부활","피해 감소","치명타"};
        private static readonly int[] OpenEnds={120,220,300,380,460,600};
        private static readonly int[] FlipEnds={80,150,210,270,330,400,480,600};
        private const string UnknownInk="#0C0914";
        private int _section,_page,_entry,_facet=-1,_rankFilter=-1;
        private bool _codexOpen,_choosingRank;
        private int[] _results;
        private RectTransform _detail, _slots, _selectedCell;
        private Image _bookImage, _portrait;
        private Sprite[] _bookFrames, _portraitFrames;
        private int[] _bookEnds;
        private float _bookTime;
        private int PageSize => _desktop ? 24 : 12;
        private int PageCount => Mathf.Max(1,(_results.Length+PageSize-1)/PageSize);
        private int SectionCount => _section==0 ? Monsters.Length : _section==1 ? Invaders.Length : Names.Length;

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

        private void SetFilter(int facet,int rank)
        {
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
            _page=0;
            _entry=_results.Length>0 ? _results[0] : -1;
            Redraw();
        }

        private void TurnPage(int delta)
        {
            int next=_page+delta;
            if (_choosingRank || next<0 || next>=PageCount) return;
            _page=next;
            _entry=_results[next*PageSize];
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
            var item=Pic(parent,null,x,y,w,h,selected ? "#56406C" : "#2D233E");
            Click(item,text,action);
            if (selected)
                Pic(item,null,w/2,h-2,w,4,color);
            Label(item,text,w/2,h/2,w-10,h-8,size,selected ? color : White,selected);
            return item;
        }

        private void CodexPage()
        {
            Shade();
            bool opening=!_bookImage;
            var page=Pic(_modal,"Panel",800,450,1548,862);
            page.name="Codex";
            Dialog(page,.99f);
            Pic(page,null,774,431,1492,804,"#1B1529");
            Pic(page,null,774,126,1476,3,"#977556");
            _bookFrames=Strip(opening ? "CodexOpen" : "CodexFlip");
            _bookEnds=opening ? OpenEnds : FlipEnds;
            _bookTime=Time.unscaledTime;
            _bookImage=Pic(page,null,91,75,92,92).GetComponent<Image>();
            _bookImage.sprite=_bookFrames[0];
            Label(page,"도감",195,79,121,68,38,Gold,true);
            for(int i=0;i<Sections.Length;i++)
            {
                int tab=i;
                ChapterButton(page,Sections[i],455+i*221,78,207,72,i==_section,
                    ()=>{_section=tab;SetFilter(-1,-1);},Gold,29);
            }
            int known=Enumerable.Range(0,SectionCount).Count(Known);
            Label(page,$"{known} / {SectionCount}",1167,78,204,62,30,"#A8F2D6");
            var close=ButtonAt(page,"닫기",1400,78,181,79,CloseCodex,true,White,26);
            close.name="도감 닫기";
            Pic(page,null,948,473,3,646,"#736080");
            _detail=Node(page,"CodexDetail",1230,480,540,678);
            _slots=Node(page,"Index",488,477,882,682);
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
            else Label(_slots,"침입 기록",440,46,730,64,28,Lilac);
            _selectedCell=null;
            int offset=_page*PageSize;
            int cols=_section==1 ? 3 : _desktop ? 6 : 4;
            int rows=_section==1 ? 2 : _desktop ? 4 : 3;
            float w=882f/cols, h=490f/rows;
            for(int i=0;i<PageSize && offset+i<_results.Length;i++)
            {
                int id=_results[offset+i];
                bool seen=Known(id);
                var cell=Pic(_slots,null,(i%cols+.5f)*w,93+(i/cols+.5f)*h,w-12,h-12,"#473552");
                Click(cell,"Entry"+id,()=>SelectEntry(id,cell));
                float x=(w-12)/2,y=(h-12)/2;
                Pic(cell,null,x,y,w-20,h-20,seen ? "#282039" : "#4D425E");
                float side=_section==1 ? 182 : _section==2 ? (_desktop ? 76 : 93) : h-33;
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
                Label(_detail,"해당 시너지 유물 획득 시 기록",270,332,518,88,25,Lilac);
            }
            if (PageCount>1)
            {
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
            if (_selectedCell) _selectedCell.GetComponent<Image>().color=Ink("#473552");
            _entry=id;
            _selectedCell=cell;
            cell.GetComponent<Image>().color=Ink(Gold);
            Clear(_detail);
            _portraitFrames=null;
            bool known=Known(id);
            string key=EntryKey(id);
            string color=!known ? "#B6A6C9" : _section==1 ? Gold :
                GradeColors[_section==2 ? RelicGrade(id) : UnitGrade(key)];
            Pic(_detail,null,270,333,510,630,"#251C36");
            Pic(_detail,null,270,19,510,3,color);
            Pic(_detail,null,270,648,510,3,color);
            Label(_detail,known ? _section==2 ? Names[id] : UnitName(key) : "미발견",270,80,480,62,34,color,true);
            Halo(_detail,270,225,422,237,known ? color+"47" : "#D3C2FA6A");
            float side=_section==2 ? 153 : 212;
            var image=Pic(_detail,_section==2 ? Icon(id) : "Units/"+key,270,220,side,side,
                known ? "#FFFFFF" : UnknownInk,_section==2 ? -1 : 0);
            _portrait=image.GetComponent<Image>();
            if (!known)
            {
                Label(_detail,_section switch
                {
                    0=>"소환하면 도감에 기록", 1=>"전투에서 만나면 기록", _=>"획득하면 도감에 기록"
                },270,396,480,68,26,White);
                if (_section==2 && id>=44)
                {
                    int c=id-44, goal=_data.TraitGoals[c], value=_codex.TraitTotal(c);
                    Label(_detail,$"{Tribes[c]} {Goals[c]}   {Math.Min(value,goal)} / {goal}",270,484,474,64,27,Tints[c]);
                    Label(_detail,value>=goal ? "시작 유물과 보상에 등장" : "달성 후 다음 판부터 등장",270,551,480,54,23,Lilac);
                }
                return;
            }
            if (_section==2)
            {
                string where=id==9 ? "엘리트와 보스 보상" : _data.Prices[id]>0 ?
                    "보부상" : "시작 유물과 보상";
                Label(_detail,$"<color={color}>{Grades[RelicGrade(id)]}</color>    {where}",270,340,480,46,24);
                var effect=Label(_detail,RelicCopy(id),270,438,484,139,26);
                effect.lineSpacing=14;
                for(int j=0;j<2;j++)
                {
                    int tag=_data.RelicSynergies[id][j];
                    var chip=ChapterButton(_detail,SynergyNames[tag],152+236*j,544,219,72,true,()=>SetFilter(tag,-1),SynergyColors[tag]);
                    chip.name="시너지 "+SynergyNames[tag];
                }
                if (_facet>=0)
                    {
                    Label(_detail,$"2세트  {SynergyEffect(_facet,2,_data)}",270,604,504,32,22,Lilac);
                    Label(_detail,$"4세트  {SynergyEffect(_facet,4,_data)}",270,635,504,32,22,Gold);
                }
                return;
            }
            _portraitFrames=Strip("Idle/"+key);
            var stats=_data[key is "midboss" or "finalboss" ? "king" : key];
            if (_section==0)
            {
                int clan=id/10, r=id%10;
                Label(_detail,$"<color={Tints[clan]}>{Symbols[clan]}  {Tribes[clan]}</color>   <color={color}>{Grades[UnitGrade(key)]}</color>",270,350,480,52,27);
                Label(_detail,$"HP  {stats.Hp}      공격력  {stats.Attack}",270,419,480,52,27);
                Label(_detail,"특수 공격    "+Special(key),270,477,480,52,25,Lilac);
                Pic(_detail,null,270,517,409,2,"#6C526F");
                Label(_detail,Ranks[r],270,560,474,53,27,Gold);
                Label(_detail,SummonRules[r],270,609,488,49,23);
            }
            else
            {
                string type=id switch { 3=>"엘리트", 4=>"중간 보스", 5=>"최종 보스", _=>"왕국군" };
                Label(_detail,type,270,350,470,57,28,Gold);
                Label(_detail,$"기본 HP  {stats.Hp}      공격력  {stats.Attack}",270,418,488,52,26);
                Label(_detail,"특수 공격    "+Special(key),270,478,480,52,25,Lilac);
                Label(_detail,id switch
                {
                    3=>"10, 20, 40라운드", 4=>"30라운드", 5=>"50라운드", _=>"라운드에 따라 능력치 증가"
                },270,547,488,58,25);
                if (id>=4)
                    Label(_detail,id==4 ? "한 줄 관통 후 근접 찌르기" : "두 번 벤 뒤 더 넓게 타격",270,605,482,52,24,Gold);
            }
        }
    }
}
