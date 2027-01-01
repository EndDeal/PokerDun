using System.Linq;
using PokerDungeon.Domain.Siege;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private const string ActiveSet="#82EAC8";

        // Each tag owns its pointer input. Inspecting it must never choose the parent card.
        private void OfferSynergies(RectTransform card,int id)
        {
            var tags=_data.RelicSynergies[id];
            for (int slot=0;slot<tags.Length;slot++)
            {
                int tag=tags[slot];
                int owned=_run.SynergyCount(tag);
                int after=owned+(_run.BoughtRelic ? 0 : 1);
                bool unlocked=!_run.BoughtRelic && after is 2 or 4 or 6;
                string ink=unlocked ? Gold : after>=2 ? ActiveSet : Lilac;
                string progress=after switch { 0=>"0/2", 1=>"1/2", 2=>"2세트", 3=>"3/4", 4=>"4세트", 5=>"5/6", _=>"6세트" };
                var badge=Pic(card,null,102+202*slot,540,196,62,
                    unlocked ? "#9C773B" : after>=2 ? "#426D69" : "#59456D");
                badge.name="SynergyTag"+slot;
                Pic(badge,null,98,31,192,58,unlocked ? "#392938" : "#1D162B");
                Label(badge,SynergyNames[tag],53,31,89,43,26,SynergyColors[tag]).name="SynergyName";
                Label(badge,progress,146,31,88,43,26,ink,true).name="SynergyProgress";
                if (unlocked)
                    Pic(badge,null,98,31,8,8,Gold).localRotation=Quaternion.Euler(0,0,45);
                else Pic(badge,null,98,31,2,23,ink+"55");
                string info=_run.BoughtRelic ?
                    SetSummary(tag,owned) :
                    OfferSetInfo(tag,owned,after,ink);
                Tip(badge,()=>info,kind:TipKind.OfferSet);
            }
        }

        private string OfferSetInfo(int tag,int owned,int after,string ink)
        {
            int active=SiegeHand.SynergyTier(after);
            string state=after==1 ? "1개 더 필요" : active==after ? $"{active}세트 발동" : $"{active}세트 유지";
            return $"<color={SynergyColors[tag]}>{SynergyNames[tag]}</color>   {owned}개 → {after}개   <color={ink}>{state}</color>\n"+
                SetTiers(tag,active,ink);
        }

        private string SetSummary(int tag,int count) =>
            $"<color={SynergyColors[tag]}>{SynergyNames[tag]}   {count}개</color>\n"+
            SetTiers(tag,SiegeHand.SynergyTier(count),Gold);

        private string SetTiers(int tag,int active,string ink)
        {
            string Row(int tier) => SetLine(tag,tier,$"{tier}세트",active==tier ? ink : Lilac,active!=tier);
            return Row(2)+"\n"+Row(4)+"\n"+Row(6);
        }

        private void ActiveSynergies()
        {
            // Sort active sets first. Pips distinguish tiers even without colour.
            var tags=Enumerable.Range(0,SynergyNames.Length).Where(t=>_run.SynergyCount(t)>0)
                .OrderByDescending(t=>Mathf.Min(6,_run.SynergyCount(t))).ToArray();
            _synergyRail=Node(_controls,"SynergyList",104,348,198,444);
            for(int row=0;row<tags.Length;row++)
            {
                int tag=tags[row], count=_run.SynergyCount(tag);
                int level=SiegeHand.SynergyTier(count);
                bool active=level>=2, full=level==6;
                string tint=full ? Gold : active ? SynergyColors[tag] : "#DFD4E8";
                var hit=Pic(_synergyRail,null,99,28+row*55,198,52,active ? "#130D21F5" : "#1B132AEA");
                hit.name="Synergy"+tag;
                string glyph=tag<4 ? "Relics/Suit"+tag : "Synergy"+tag;
                Pic(hit,glyph,23,22,tag<4 ? 40 : 42,tag<4 ? 40 : 42,active ? "#FFFFFF" : "#D9CFE7");
                var badge=Pic(hit,null,36,37,26,26,active ? "#24142B" : "#141123");
                Label(badge,count.ToString(),13,13,26,26,21,active ? "#FFEAB9" : "#D9D2E6").name="Count";
                Label(hit,SynergyNames[tag],80,25,61,38,20,tint).name="SynergyRow"+tag;
                // The number on the icon is owned. Only the highest completed threshold is active.
                void Tier(int tier,int x)
                {
                    bool selected=tier==level;
                    if (selected)
                    {
                        Pic(hit,null,x,26,23,31,tint).name="ActiveTier"+tier;
                        Pic(hit,null,x,26,27,23,tint);
                    }
                    Label(hit,tier.ToString(),x,25,27,34,21,selected ? "#1B1225" :
                        tier<level ? "#E8C684" : "#BBB1CD").name="Tier"+tier;
                }
                Tier(2,131);
                Tier(4,157);
                Tier(6,183);
                string info=SetSummary(tag,count);
                Tip(hit,()=>info);
            }
        }

        private string OwnedRelicInfo(int id,int grade)
        {
            string text=$"<color={GradeColors[grade]}>{Names[id]}    {Grades[grade]}</color>\n{RelicCopy(id)}";
            if (id==39 && _run.PhoenixUsed)
                text=$"<color={GradeColors[grade]}>{Names[id]}    {Grades[grade]}</color>\n이번 판에 이미 사용했습니다.";
            foreach (int tag in _data.RelicSynergies[id])
            {
                int count=_run.SynergyCount(tag);
                string name=SynergyNames[tag];
                string color=SynergyColors[tag];
                if (count<2)
                {
                    text+="\n"+SetLine(tag,2,$"{name} {count}/2",color,true);
                    continue;
                }
                int tier=SiegeHand.SynergyTier(count);
                text+="\n"+SetLine(tag,tier,$"{name} {count}개",color);
                if (tier<6) text+="\n"+SetLine(tag,tier+2,$"다음 {tier+2}세트",Lilac,true);
            }
            return text;
        }

        private string SetLine(int tag,int tier,string prefix,string color,bool upcoming=false)
        {
            string value=SynergyEffect(tag,tier,_data);
            string effectColor=upcoming ? "#C5B8D8" : White;
            return $"<size=92%><color={color}>{prefix}</color>  <color={effectColor}>{value}</color></size>";
        }
    }
}
