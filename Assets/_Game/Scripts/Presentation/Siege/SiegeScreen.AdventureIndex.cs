using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;
using Token = PokerDungeon.Presentation.Siege.SiegeEventToken;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private static SiegePotion IndexedCard(int id) => SiegePotion.Glove + id;

        private static string EventInk(int id) =>
            id<7 ? "#98EBC1" : id<13 ? "#FF9E94" : "#E0B4FF";

        private void AdventureIcon(RectTransform parent,int id,float x,float y,float side)
        {
            if (_section==4)
            {
                Bottle(parent,IndexedCard(id),x,y,side);
                return;
            }
            // Match the speaker or prop visible when the encounter opens.
            if (id is 4 or 11) Pic(parent,"MerchantSeal",x,y,side,side);
            else if (id is 1 or 14) Pic(parent,null,x,y,side,side).GetComponent<Image>().sprite=Strip("RewardChest")[0];
            else if (id==16) Pic(parent,"CodexBook",x,y,side,side);
            else Token.Put(parent,id switch
            {
                0 or 3 or 9 => Token.Shape.Steward,
                2 or 21 => Token.Shape.Magician,
                6 or 19 => Token.Shape.Egg,
                7 or 13 => Token.Shape.Goblin,
                10 => Token.Shape.Blades,
                15 or 18 => Token.Shape.Coin,
                20 => Token.Shape.Cup,
                _ => Token.Shape.Witch
            },x,y,side);
        }

        private void AdventureIndex()
        {
            bool cards=_section==4;
            bool legend=!cards && _codex.Career.VisitedEvents<SiegeRun.EncounterCount;
            ArchiveTitle(_slots,441,46,818,cards || legend ? 538 : 326);
            Label(_slots,cards ? "다섯 장 공개 후 한 패에 한 장" : "10라운드마다 한 번",
                legend ? 345 : 441,46,legend ? 310 : 522,58,26,Gold);
            if (legend)
            {
                Pic(_slots,null,511,46,2,29,ArchiveBrass);
                Label(_slots,"◇ 방문 전",610,46,170,58,26,Lilac).name="VisitLegend";
            }
            _selectedCell=null;
            int offset=_page*PageSize;
            for (int i=0; i<PageSize && offset+i<_results.Length; i++)
            {
                int id=_results[offset+i];
                long count=cards ? _codex.Career.CardUses(id) : _codex.Career.Visits(id);
                string title=cards ? SpecialName(IndexedCard(id)) : SiegeRun.EncounterName(id);
                string tint=cards ? SpecialTint(IndexedCard(id)) : EventInk(id);
                var cell=Pic(_slots,null,221+i%2*440,152+i/2*123,426,112,IndexEdge);
                Click(cell,"Entry"+id,()=>SelectAdventure(id,cell));
                Pic(cell,null,213,56,418,104,"#2D233D");
                Pic(cell,null,62,56,90,90,ArchiveInk);
                AdventureIcon(cell,id,62,56,80);
                if (!cards && count==0)
                {
                    Label(cell,"◇",134,56,40,44,26,Lilac).name="Unvisited";
                    Label(cell,title,281,56,256,50,28,tint);
                }
                else
                {
                    Label(cell,title,262,36,300,47,27,tint);
                    string status=!cards ? $"방문 {count:N0}회" : count>0 ? $"사용 {count:N0}회" : "사용 전";
                    Label(cell,status,262,79,300,39,22,count>0 ? AchievementGreen : Lilac);
                }
                if (id==_entry) SelectAdventure(id,cell);
            }
            if (cards) Label(_slots,"가방 3칸   물약과 특수 카드 공용",441,632,826,60,25,Lilac);
        }

        private void SelectAdventure(int id,RectTransform cell)
        {
            if (_selectedCell) _selectedCell.GetComponent<Image>().color=Ink(IndexEdge);
            _selectedCell=cell;
            _entry=id;
            cell.GetComponent<Image>().color=Ink(Gold);
            Clear(_detail);
            Pic(_detail,null,270,338,516,656,"#2D213B");
            ArchiveRule(_detail,270,22,486);
            bool card=_section==4;
            string title=card ? SpecialName(IndexedCard(id)) : SiegeRun.EncounterName(id);
            string tint=card ? SpecialTint(IndexedCard(id)) : EventInk(id);
            Label(_detail,title,270,65,482,57,32,tint,true).name="GuideTitle";
            Pic(_detail,null,270,172,476,147,ArchiveInk);
            AdventureIcon(_detail,id,270,172,124);
            if (card)
            {
                int price=_data.SpecialPrices[id];
                Label(_detail,SpecialEffect(IndexedCard(id)),270,287,484,54,28,Gold).name="GuideEffect";
                Label(_detail,id switch
                {
                    0 => "같은 숫자라면 맨 왼쪽 카드가\n소환 종족을 정해요.",
                    1 => "바꿀 카드 → 숫자를 가져올 카드",
                    2 => "교체 전 새 카드 미리 보기",
                    3 => "숫자 유지   야수 또는 골렘",
                    4 => "숫자 유지   언데드 또는 악마",
                    5 => "2는 3으로만, A는 K로만 변경",
                    6 => "첫 네 장은 그대로 유지",
                    _ => "문양 → 숫자\n손에 있는 카드는 선택 불가"
                },270,365,484,99,24).lineSpacing=6;
                ArchiveRule(_detail,270,441,450);
                Label(_detail,$"보부상 정가   마력 {price}",270,490,480,49,27,Gold).name="GuidePrice";
                Label(_detail,$"팔 때   마력 {price/2}",270,540,480,47,26,AchievementGreen).name="GuideSale";
                Label(_detail,"쓰지 않은 카드는 가방에 보관",270,610,480,52,23,Lilac);
                return;
            }
            var (offer,reward,risk,note)=EncounterGuide(id);
            Label(_detail,offer,270,280,480,54,28,Gold).name="GuideOffer";
            // A potion swap and a new recruit are guaranteed. The wheel has four equal outcomes.
            var (first,second)=id switch
            {
                15 => ("성공","실패"),
                17 => ("확정","조건"),
                19 => ("확정","종류"),
                20 => ("성공 1/3","실패 2/3"),
                _ => ("성공 50%","실패 50%")
            };
            EncounterRow("GuideReward",first,reward,359,AchievementGreen);
            EncounterRow("GuideRisk",second,risk,446,id<7 || id is 17 or 19 or 20 ? Lilac : "#FFADA0");
            if (note!=null) Label(_detail,note,270,519,486,51,25).name="GuideNote";
            ArchiveRule(_detail,270,560,454);
            Label(_detail,"지나가면 보상도 손해도 없어요.",270,609,484,53,23,Lilac).name="GuidePass";
        }

        private void EncounterRow(string name,string condition,string effect,float y,string tint)
        {
            var row=Pic(_detail,null,270,y,488,74,ArchiveInk);
            row.name=name;
            Label(row,condition,76,37,146,56,27,tint).name="Condition";
            Pic(row,null,153,37,2,38,IndexEdge);
            Label(row,effect,321,37,322,56,27).name="Effect";
        }

        private (string Offer,string Reward,string Risk,string Note) EncounterGuide(int id)
        {
            string feast=$"마력 +{_data.FeastMana}";
            string toll=$"마력 +{(id==8 ? _data.PlagueToll : _data.EventToll)}";
            string duration=$"{_data.EventDuration}라운드";
            string curse=$"공격력 −{_data.EventCursePercent}%";
            const string knight="이번 전투 적 검사 +1명";
            return id switch
            {
                0 => ("회복 또는 마력 선택",$"전체 회복 또는 {feast}","꽝",$"아군마다 최대 체력의 {_data.FeastHealPercent}% 회복"),
                1 => ("유물 3개 중 하나 선택","고른 유물 획득","꽝",null),
                2 => ("특수 카드 3장 중 한 장 선택","고른 카드 획득","꽝",$"가방이 가득 차면 대신 {feast}"),
                3 => ("동료 되살리기","마지막 전사자 부활","꽝",$"쓰러진 아군이 없으면 {feast}"),
                4 => ("황금 쿠폰 뽑기",$"다음 보부상 {_data.EventShopPercent}% 할인","꽝","모든 상품에 적용"),
                5 => ("샘에 손 담그기","무작위 종족 강화 +1","꽝",null),
                6 => ("알 품기",$"{_data.HatchDelay}라운드 뒤 용 합류","꽝",null),
                7 => ("도적과 내기",toll,knight,null),
                8 => ("마을 수색",toll,$"최대 체력의 {_data.PlaguePercent}% 피해","기존 아군만 피해 · 최소 체력 1"),
                9 => ("불타는 창고 수색",toll,$"전체 회복 비용 +{_data.EventHealTax}마력",$"회복 비용은 {duration} 동안 증가"),
                10 => ("검 또는 샘 걸기",toll,$"선택한 저주 {duration}",$"검  {curse}   샘  전체 회복 봉인"),
                11 => ("지름길로 가기",toll,$"다음 보부상 {_data.EventShopPercent}% 할증","모든 상품에 적용"),
                12 => ("마도서 펼치기",toll,$"특수 카드 {duration} 봉인",null),
                13 => ($"판돈   마력 {_data.GambleCost}",$"마력 {_data.GambleWin} 획득","판돈 잃음",$"성공 시 순이익   마력 +{_data.GambleWin-_data.GambleCost}"),
                14 => ("상자 열기","유물 1개 획득",knight,null),
                15 => ("룰렛 돌리기 · 네 칸 각 25%",$"마력 +{_data.GambleWin} 또는 +{_data.FeastMana}",$"꽝 또는 {curse}",$"공격력 감소는 {duration} 동안 유지"),
                16 => ($"계약금   마력 {_data.GambleCost}","에픽 이상 유물 1개","계약금 잃음",null),
                17 => ("첫 번째 물약 교환","다른 물약 1병 획득","물약 1병 필요","특수 카드는 교환 불가"),
                18 => ("동전 던지기",$"아군 공격력 {_data.CoinBoost}%",$"아군 공격력 {_data.CoinPenalty}%","이번 전투에만 적용"),
                19 => ("알 깨기","아군 1마리 즉시 합류","종족과 등급 무작위",null),
                20 => ("잔 3개 중 하나 선택",$"마력 +{_data.GambleWin}","꽝",null),
                _ => ("카드 한 장 뒤집기",feast,$"{duration} {curse}",null)
            };
        }
    }
}
