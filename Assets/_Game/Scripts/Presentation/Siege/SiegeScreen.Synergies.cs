using System.Linq;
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
                bool unlocked=after is 2 or 4;
                string ink=unlocked ? Gold : after>=2 ? ActiveSet : Lilac;
                string progress=after switch { 0=>"0/2", 1=>"1/2", 2=>"2세트", 3=>"3/4", _=>"4세트" };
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
                    SetLine(tag,2,SynergyNames[tag]+" 2세트",ink)+"\n"+SetLine(tag,4,"4세트",ink) :
                    OfferSetInfo(tag,owned,after,ink);
                Tip(badge,()=>info,kind:TipKind.OfferSet);
            }
        }

        private string OfferSetInfo(int tag,int owned,int after,string ink)
        {
            if (_run.EliteReward && _run.Wave==_data.Layouts.Length)
                return $"<color={SynergyColors[tag]}>{SynergyNames[tag]}</color>   {owned}개 → {after}개\n이번 판 결과에 추가";
            string state=after switch { 1=>"1개 더 필요", 2=>"2세트 발동", 3=>"2세트 유지", 4=>"4세트 발동", _=>"4세트 유지" };
            int active=after>=4 ? 4 : after>=2 ? 2 : 0;
            return $"<color={SynergyColors[tag]}>{SynergyNames[tag]}</color>   {owned}개 → {after}개   <color={ink}>{state}</color>\n"+
                SetLine(tag,2,"2세트",active==2 ? ink : Lilac,active!=2)+"\n"+
                SetLine(tag,4,"4세트",active==4 ? ink : Lilac,active!=4);
        }

        private void ActiveSynergies()
        {
            // Sort active sets first. Pips distinguish tiers even without colour.
            var tags=Enumerable.Range(0,SynergyNames.Length).Where(t=>_run.SynergyCount(t)>0)
                .OrderByDescending(t=>Mathf.Min(4,_run.SynergyCount(t))).ToArray();
            _synergyRail=Node(_controls,"SynergyList",104,348,198,444);
            for(int row=0;row<tags.Length;row++)
            {
                int tag=tags[row], count=_run.SynergyCount(tag);
                bool active=count>=2, full=count>=4;
                string tint=full ? Gold : active ? SynergyColors[tag] : "#B5A9BC";
                var hit=Pic(_synergyRail,null,99,28+row*55,198,52,active ? "#140F21DE" : "#140F21A6");
                hit.name="Synergy"+tag;
                string glyph=tag<4 ? "Relics/Suit"+tag : "Synergy"+tag;
                Pic(hit,glyph,25,24,tag<4 ? 42 : 46,tag<4 ? 42 : 46,active ? "#FFFFFF" : "#A79CB5");
                var badge=Pic(hit,null,42,37,27,27,active ? "#24142B" : "#141123");
                Label(badge,count.ToString(),13,13,27,25,19,active ? "#FFEAB9" : "#B9AEC9").name="Count";
                Label(hit,SynergyNames[tag],86,25,72,38,22,tint).name="SynergyRow"+tag;
                // The number on the icon is owned. Two and four are thresholds, never a fraction.
                void Tier(int tier,int x,bool selected)
                {
                    if (selected)
                    {
                        Pic(hit,null,x,26,29,34,tint).name="ActiveTier"+tier;
                        Pic(hit,null,x,26,34,26,tint);
                    }
                    Label(hit,tier.ToString(),x,25,32,36,23,selected ? "#1B1225" :
                        tier==2 && full ? "#D3B482" : "#9F95B0").name="Tier"+tier;
                }
                Tier(2,136,active && !full);
                Tier(4,179,full);
                for (int i=-1;i<=1;i+=2)
                    Pic(hit,null,157,26+i*3,11,3,"#C0ACC4").localRotation=Quaternion.Euler(0,0,i*41);
                string info=$"<color={SynergyColors[tag]}>{SynergyNames[tag]}   {count}개</color>\n"+
                    SetLine(tag,2,"2세트",active && !full ? Gold : Lilac,!active || full)+"\n"+
                    SetLine(tag,4,"4세트",full ? Gold : Lilac,!full);
                Tip(hit,()=>info);
            }
        }

        private string OwnedRelicInfo(int id,int grade)
        {
            string text=$"<color={GradeColors[grade]}>{Names[id]}    {Grades[grade]}</color>\n{RelicCopy(id)}";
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
                // Four replaces two. Never display the lower bonus as active at four.
                int tier=count>=4 ? 4 : 2;
                text+="\n"+SetLine(tag,tier,$"{name} {count}개",color);
                if (tier==2) text+="\n"+SetLine(tag,4,"다음 4세트",Lilac,true);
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
