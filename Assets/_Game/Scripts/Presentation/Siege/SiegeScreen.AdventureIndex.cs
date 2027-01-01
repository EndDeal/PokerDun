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
            ArchiveTitle(_slots,441,46,818,538);
            Label(_slots,cards ? "다섯 장 공개 후 한 패에 한 장" : "10라운드마다 한 번",
                441,46,522,58,26,Gold);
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
                Label(cell,title,262,36,300,47,27,tint);
                string status=count>0 ? (cards ? $"사용 {count:N0}회" : $"방문 {count:N0}회") :
                    cards ? "사용 전" : "방문 전";
                Label(cell,status,262,79,300,39,22,count>0 ? AchievementGreen : Lilac);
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
            var (offer,reward,risk)=EncounterGuide(id);
            Label(_detail,offer,270,287,480,58,26,Gold).name="GuideOffer";
            Label(_detail,reward,270,371,482,101,24,AchievementGreen).lineSpacing=6;
            Label(_detail,risk,270,485,482,112,24,id<7 || id is 17 or 19 or 20 ? Lilac : "#FFADA0")
                .lineSpacing=6;
            ArchiveRule(_detail,270,560,454);
            Label(_detail,"지나가면 보상도 손해도 없어요.",270,609,484,53,23,Lilac).name="GuidePass";
        }

        private (string Offer,string Reward,string Risk) EncounterGuide(int id)
        {
            string feast=$"마력 {_data.FeastMana}";
            string miss="50%  꽝";
            string toll=$"50%  마력 +{(id==8 ? _data.PlagueToll : _data.EventToll)}";
            string duration=$"{_data.EventDuration}라운드 동안";
            string curse=$"아군 공격력 {_data.EventCursePercent}% 감소";
            string knight="50%  이번 전투에 검사 한 명 추가";
            string stake=$"판돈   마력 {_data.GambleCost}";
            return id switch
            {
                0 => ("회복 또는 마력 선택",$"50%  아군의 최대 체력 {_data.FeastHealPercent}% 회복\n또는 {feast} 획득",miss),
                1 => ("유물 3개 중 하나 선택","50%  고른 유물 획득",miss),
                2 => ("특수 카드 3장 중 한 장 선택",$"50%  고른 카드 획득\n가방이 가득 차면 대신 {feast}",miss),
                3 => ("동료 되살리기",$"50%  마지막에 쓰러진 아군 부활\n쓰러진 아군이 없다면 {feast}",miss),
                4 => ("황금 쿠폰 뽑기",$"50%  다음 보부상에서\n모든 상품 {_data.EventShopPercent}% 할인",miss),
                5 => ("샘에 손 담그기","50%  무작위 종족 하나의\n강화 단계 +1",miss),
                6 => ("알 품기",$"50%  {_data.HatchDelay}라운드 뒤 용 한 마리 합류",miss),
                7 => ("도적과 내기",toll,knight),
                8 => ("마을 수색",toll,$"50%  기존 아군의 최대 체력 {_data.PlaguePercent}%만큼 피해\n체력은 최소 1 남음"),
                9 => ("불타는 창고 수색",toll,$"50%  {duration}\n전체 회복 비용 +{_data.EventHealTax}마력"),
                10 => ("검 또는 샘 선택",toll,$"50%  {duration} 저주\n검을 걸면 공격력 {_data.EventCursePercent}% 감소\n샘을 걸면 정비 중 전체 회복 봉인"),
                11 => ("지름길로 가기",toll,$"50%  다음 보부상에서\n모든 상품 가격 +{_data.EventShopPercent}%"),
                12 => ("마도서 펼치기",toll,$"50%  {duration} 특수 카드 봉인"),
                13 => (stake,$"50%  마력 {_data.GambleWin} 획득\n순이익 +{_data.GambleWin-_data.GambleCost}","50%  판돈 잃음"),
                14 => ("상자 열기","50%  유물 한 개 획득",knight),
                15 => ("룰렛 돌리기",$"25%  마력 +{_data.GambleWin}\n25%  마력 +{_data.FeastMana}",$"25%  꽝\n25%  공격력 {_data.EventCursePercent}% 감소 ({_data.EventDuration}라운드)"),
                16 => ($"계약금   마력 {_data.GambleCost}","50%  에픽 이상 유물 한 개 획득","50%  계약금 잃음"),
                17 => ("첫 번째 물약 교환","다른 물약 1병 획득","물약 1병 필요   특수 카드는 제외"),
                18 => ("동전 던지기",$"50%  이번 전투 아군 공격력\n평소의 {_data.CoinBoost}%",$"50%  이번 전투 아군 공격력\n평소의 {_data.CoinPenalty}%"),
                19 => ("알 깨기","아군 1마리 즉시 합류","종족과 등급은 무작위"),
                20 => ("잔 3개 중 하나 선택",$"한 잔은 마력 +{_data.GambleWin}","나머지 두 잔은 꽝"),
                _ => ("카드 한 장 뒤집기",$"50%  마력 +{_data.FeastMana}",$"50%  {duration}\n{curse}")
            };
        }
    }
}
