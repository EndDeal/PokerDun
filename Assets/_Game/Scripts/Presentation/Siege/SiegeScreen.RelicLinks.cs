using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using PokerDungeon.Application.Siege;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        // Armour and eye are in a different order from the golem and demon clans.
        private static int TraitRelic(int clan) => clan switch
        {
            0 => 33, 1 => 34, 2 => 36, 3 => 35, _ => -1
        };

        private SiegeUnit _linkedAlly;
        private readonly List<RectTransform> _linkedFrames=new();
        private string _linkedLine;

        private void ClearRelicLinks()
        {
            if (_linkedAlly==null) return;
            foreach (var frame in _linkedFrames)
                if (frame) frame.gameObject.SetActive(false);
            _linkedFrames.Clear();
            _linkedAlly=null;
            _linkedLine=null;
        }

        // A held unit points back to its source, personal trait and active red moon set.
        // Build each border on first inspection only. It shares the life of the icon.
        private void ShowRelicLinks(SiegeUnit unit)
        {
            if (_linkedAlly==unit) return;
            ClearRelicLinks();
            if (_run.Phase!="prepare" || _run.IsPractice || !unit.Ally || unit.Hp<=0) return;
            _linkedAlly=unit;
            int trait=TraitRelic(unit.Clan);
            bool moon=unit.Clan==0 && _run.RedMoonAttackPercent>0;
            foreach (var pair in _relicIcons)
            {
                int id=pair.Key;
                var tags=_data.RelicSynergies[id];
                int kind=id==trait ? 0 : id==unit.SummonRelicId ? 1 :
                    moon && (tags[0]==4 || tags[1]==4) ? 2 : -1;
                if (kind<0 || !pair.Value) continue;
                var icon=pair.Value;
                var mark=(RectTransform)icon.Find("RelicLink");
                if (!mark)
                {
                    mark=Node(icon,"RelicLink",RelicSide/2,RelicSide/2,56,52);
                    SiegeHudInlay.Attach(mark,SiegeHudInlay.Part.Link);
                }
                mark.GetComponent<SiegeHudInlay>().color=kind==0 ? new Color32(159,241,208,255) :
                    kind==1 ? new Color32(255,219,136,255) : new Color32(255,170,156,255);
                mark.gameObject.SetActive(true);
                _linkedFrames.Add(mark);
            }
        }

        // A tall description between a monster and the hand can hide the actual result.
        // Move it to the open side only when the normal placement crosses a HUD rail.
        private void FitPreparationTip(Vector2 point,float width,float halfHeight)
        {
            float bottom=(_desktop ? 162*_uiScale : 291*HandScale)-442;
            float top=442-136*_uiScale;
            float y=_tip.anchoredPosition.y;
            if (y-halfHeight>=bottom && y+halfHeight<=top) return;
            float x=point.x+(point.x<=0 ? 1 : -1)*(width*.5f+92);
            float limit=785+_sideRoom-width*.5f;
            _tip.anchoredPosition=new Vector2(Mathf.Clamp(x,-limit,limit),
                Mathf.Clamp(point.y,bottom+halfHeight,top-halfHeight));
        }

        private string PrepareRelicLine(SiegeUnit unit)
        {
            if (_run.Phase!="prepare" || _run.IsPractice || !unit.Ally || unit.Hp<=0) return "";
            ShowRelicLinks(unit);
            if (_linkedLine!=null) return _linkedLine;
            int id=TraitRelic(unit.Clan);
            string line=id>=0 && _run.Relics.Contains(id)
                ? $"\n<size=81%><color=#9FF1D0>{Names[id]}</color>  {Trait(unit.Clan)}</size>" : "";
            if (unit.Clan==0 && _run.RedMoonAttackPercent>0)
                line+=$"\n<size=81%><color={SynergyColors[4]}>적월</color>  공격력 +{_run.RedMoonAttackPercent}%</size>";
            _linkedLine=line;
            return line;
        }
    }
}
