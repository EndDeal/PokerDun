using PokerDungeon.Domain.Siege;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        // Reuse the card's existing pointer and the one shared tooltip. The price and
        // both synergy tabs retain their own input paths, including on a sold-out redraw.
        private void BindOfferLinks(RectTransform card,SiegeButton button,int id)
        {
            var pointer=card.GetComponent<SiegePointer>();
            string cached=null;
            string Describe() => cached??=OfferLinks(id);

            void Inspect(Vector2 point,bool pin)
            {
                if (!card || !card.gameObject.activeInHierarchy || _saleConfirm || _settings ||
                    _guide || _lessonExit || _screenRecovery || _turnSlot>=0 || _run?.Phase!="offer" || _run.BoughtRelic ||
                    button.InAction(point) || !RectTransformUtility.RectangleContainsScreenPoint(card,point)) return;
                if (_inspecting==card && !pin) return;
                HideTip();
                _inspecting=card;
                _getTip=Describe;
                _tipKind=TipKind.OfferSet;
                _touchPoint=point;
                _touchUntil=pin ? Time.unscaledTime+2.2f : 0;
                ShowTip(point);
            }

            pointer.Enter=(point,pressed)=>
            {
                if (!_desktop)
                {
                    if (pressed) Inspect(point,true);
                    return true;
                }
                if (_salePointer.HasValue) return false;
                if (button.InAction(point))
                {
                    if (_inspecting==card) HideTip();
                }
                else Inspect(point,false);
                // Continue tracking when moving from the price to the body of the same card.
                return false;
            };
            pointer.Tap=point=>Inspect(point,!_desktop);
            pointer.Exit=next=>
            {
                if (_inspecting==card && _touchUntil<=Time.unscaledTime) HideTip();
            };
        }

        // Snapshot on first inspection only. Any transaction or change of stock
        // rebuilds the card, so pointer movement never rescans the army.
        private string OfferLinks(int id)
        {
            int allies=0,wounded=0,low=0,tribes=0;
            var counts=new int[4];
            foreach (var unit in _run.Units)
            {
                if (!unit.Ally || unit.Hp<=0) continue;
                allies++;
                if (counts[unit.Clan]++==0) tribes++;
                if (unit.Hp<unit.MaxHp) wounded++;
                if (unit.Hp*2<=unit.MaxHp) low++;
            }

            string Clan(int clan) => counts[clan]==0 ? $"{Tribes[clan]} 없음" : $"{Tribes[clan]} {counts[clan]}마리";
            string target=id switch
            {
                33 => Clan(0)+" · 연타 시",
                34 => Clan(1)+" · 부활 판정",
                35 => Clan(3)+" · 치명타 시",
                36 => Clan(2)+" · 피격 시",
                6 => $"아군 {allies}마리 · 현재 {tribes}/4종",
                21 => $"지난 전투 생존자 {allies}마리",
                24 => $"현재 체력 절반 이하 {low}마리",
                2 or 7 or 14 or 23 or 31 or 49 or 51 or 52 or 58 => $"현재 부상 {wounded}마리 / 아군 {allies}마리",
                4 or 32 => $"아군 {allies}마리 중 첫 치명상",
                5 => "처형 대상은 일반 적만",
                9 => "보스·엘리트 처치 후 아군 전체",
                19 => $"빠진 문양마다 · 아군 {allies}마리",
                22 => $"전투 초반 · 아군 {allies}마리",
                37 => $"아군 {allies}마리 · 각자 첫 공격",
                38 => "근위 기사·엘리트·보스 공격 시",
                57 => $"적 1명일 때 · 아군 {allies}마리",
                3 or 8 => $"현재 아군 {allies}마리 · 전사 시",
                29 => $"생존 {allies}마리 · {_data.HornThreshold}마리 이하 필요",
                39 => $"현재 아군 {allies}마리 · 전멸 시",
                54 => $"아군 {allies}마리 · 1마리 남을 때",
                59 => "성왕의 선제 공격 대상만",
                >=40 and <=47 => Clan(id%4)+" · 첫 소환 보정",
                >=10 and <=13 => Clan(id-10)+" · 조건부 추가 소환",
                0 or 1 or 15 or 17 or 30 => "새로 소환할 몬스터에 적용",
                16 or 25 or 48 or 50 or 53 or 56 => "패 조건 충족 시 마력 획득",
                18 => "패의 족보 보정",
                26 => $"전체 회복 할인 · 부상 {wounded}마리",
                27 => $"종족 강화 할인 · 현재 {tribes}종",
                55 => "마지막 물약 사용 시 마력 획득",
                20 => $"아군 {allies}마리 중 적 처치자",
                28 => $"마력 {_data.GreedMana} 이상 · 아군 {allies}마리",
                _ => $"현재 아군 {allies}마리"
            };
            var pair=_data.RelicSynergies[id];
            string lead=$"<color=#A4F4D7>{target}</color>";
            if (_run.IsMarket)
            {
                int original=_run.VisitPrice(_data.Prices[id]);
                if (_run.RelicPrice(id)<original) lead=$"<size=88%>{lead}   {BeforeSale(original)}</size>";
            }
            return lead+"\n"+OfferStep(pair[0],pair[1],counts[0])+"\n"+
                OfferStep(pair[1],pair[0],counts[0]);
        }

        private string OfferStep(int tag,int other,int beasts)
        {
            int owned=_run.SynergyCount(tag),after=owned+1;
            int active=SiegeHand.SynergyTier(after);
            bool gained=active>SiegeHand.SynergyTier(owned);
            int tier=gained || active==6 ? active : active+2;
            int index=SiegeHand.SynergyIndex(tier);
            string progress=gained ? $"{tier}세트" : active==6 ? "6세트 유지" : $"{after}/{tier} · 다음";
            string ink=gained ? Gold : active==6 ? ActiveSet : Lilac;
            string effect;
            if (tag==4 || tag==5)
            {
                int opposite=tag==4 ? 5 : 4;
                int oppositeTier=SiegeHand.SynergyTier(_run.SynergyCount(opposite)+(other==opposite ? 1 : 0));
                string suits=tag==4 ? "♥♦" : "♣♠";
                effect=oppositeTier==tier ? $"{suits} 색 가중치 상쇄" :
                    $"{suits} 가중치 {_data.ColorWeight[index]:0.##}배";
                if (tag==4) effect+=$"\n야수 {beasts}마리 · {tier}세트 공격력 +{_data.RedMoonAttackPercent[index]}%";
            }
            else if (tag==6) effect=$"첫 전사자 체력 {Percent(_data.TimeHeal[index])}% 부활";
            else if (tag==7) effect=$"이자 {_data.InterestPercent}% (최대 {_data.InterestCap[index]})";
            else effect=SynergyEffect(tag,tier,_data);
            return $"<size=92%><color={SynergyColors[tag]}>{SynergyNames[tag]}</color> <color={ink}>{progress}</color>  {effect}</size>";
        }
    }
}
