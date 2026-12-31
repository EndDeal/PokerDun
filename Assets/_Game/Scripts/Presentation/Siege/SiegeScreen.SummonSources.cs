using System.Linq;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private CanvasGroup _relicRoster;
        private const float RelicRosterAt=1.30f;
        private const int RainbowLens=30;

        // The lens changes the first hand summon in place. Keep the source ID for
        // stats and effects, but only count genuinely additional allies as extras.
        private static bool FromHand(int id) => id<0 || id==RainbowLens;
        private string Promotion(string key) => $"{UnitName(key[0].ToString()+_run.Rank)} → {UnitName(key)}";

        // A mirror, the original and a different relic can all have the same unit key.
        private (int Id,string Key,int Count)[] SummonGroups() =>
            _run.SummonSources.Select((id,i)=>(Id:id,Key:_run.Summons[i]))
                .GroupBy(pair=>pair)
                .Select(g=>(g.Key.Id,g.Key.Key,g.Count())).ToArray();

        private static string SummonLine(string key,int count) => $"{UnitName(key)} ×{count}";

        private string SummonBreakdown((int Id,string Key,int Count)[] groups)
        {
            int basic=groups.Where(g=>FromHand(g.Id)).Sum(g=>g.Count);
            int total=groups.Sum(g=>g.Count);
            var text=new System.Text.StringBuilder();
            text.Append($"<color={Gold}>족보 소환 {basic}마리</color>");
            foreach (var g in groups)
                if (g.Id==RainbowLens)
                    text.Append($"\n<color={Lilac}>{Names[RainbowLens]} 승급</color>\n{Promotion(g.Key)}");
                else if (g.Id<0) text.Append('\n').Append(SummonLine(g.Key,g.Count));
            if (basic<total)
            {
                text.Append($"\n<color={Gold}>유물 소환 {total-basic}마리</color>");
                foreach (var g in groups)
                    if (!FromHand(g.Id))
                        text.Append($"\n<color={Lilac}>{Names[g.Id]}</color>   {SummonLine(g.Key,g.Count)}");
            }
            return text.ToString();
        }

        private void BuildRelicRoster((int Id,string Key,int Count)[] relics)
        {
            if (relics.Length==0) return;
            // Five cards can satisfy at most two of the four single-suit bonuses.
            // Even the densest result fits above the touch controls without pagination.
            int pitch=Mathf.Min(110,420/relics.Length);
            int height=80+pitch*relics.Length;
            float y=_desktop ? 420 : Mathf.Min(420,626-height*.5f);
            var panel=Pic(_announcement,"Panel",1330,y,340,height);
            panel.name="RelicSummons";
            _relicRoster=panel.gameObject.AddComponent<CanvasGroup>();
            _relicRoster.blocksRaycasts=false;
            _relicRoster.interactable=false;
            _relicRoster.alpha=0;
            panel.gameObject.SetActive(false);
            Label(panel,"유물 소환",170,40,192,44,30,Gold,true);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Pic(panel,null,170+sign*119,40,48,3,"#AD7949");
                Pic(panel,null,170+sign*92,40,9,9,Gold).localRotation=Quaternion.Euler(0,0,45);
            }

            for(int i=0;i<relics.Length;i++)
            {
                var (id,key,count)=relics[i];
                var row=Node(panel,$"Source_{id}_{key}",170,62+(i+.5f)*pitch,340,pitch);
                int side=Mathf.Min(pitch-10,80);
                float mid=pitch*.5f;
                string tint=GradeColors[RelicGrade(id)];
                Pic(row,null,170,0,290,2,"#966D54A0");
                Pic(row,null,64,mid,side+2,side+2,tint+"99");
                Pic(row,null,64,mid,side-2,side-2,"#22172F");
                Pic(row,Icon(id),64,mid,side,side);
                float offset=pitch<75 ? 14 : 17;
                Label(row,Names[id],216,mid-offset,212,offset*2, pitch<75 ? 22 : 25,tint);
                Label(row,SummonLine(key,count),216,mid+offset,212,offset*2,pitch<75 ? 21 : 23);
            }
        }

        private void RevealRelicRoster(float elapsed)
        {
            if (!_relicRoster || elapsed<RelicRosterAt) return;
            if (!_relicRoster.gameObject.activeSelf) _relicRoster.gameObject.SetActive(true);
            float show=Mathf.SmoothStep(0,1,(elapsed-RelicRosterAt)/.18f);
            _relicRoster.alpha=show;
            _relicRoster.transform.localScale=Vector3.one*((.96f+.04f*show)*_uiScale);
        }
    }
}
