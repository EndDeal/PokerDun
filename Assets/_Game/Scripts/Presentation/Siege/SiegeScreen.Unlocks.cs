using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Application.Siege;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        // Only IDs that were unavailable at the start can generate a notification.
        // Keep the cursor on the run, outside the canvas that Redraw recreates.
        private readonly List<int> _unlockIds=new();
        private SiegeRun _unlockRun;
        private int _unlockPage;
        private bool _unlockSettled;

        private void CaptureUnlockBaseline()
        {
            _availableAtStart=_codex.AvailableDiscoveryRelics(_data);
            _unlockRun=Practice ? null : _run;
            _unlockIds.Clear();
            _unlockPage=0;
            _unlockSettled=false;
            if (_unlockRun==null) return;
            foreach (int id in _data.DiscoveryRelics.OrderBy(_data.DiscoveryGoal))
                if (!_codex.CanOfferRelic(id,_data)) _unlockIds.Add(id);
            for (int id=44;id<=47;id++)
                if (!_codex.CanOfferRelic(id,_data)) _unlockIds.Add(id);
        }

        private bool ShowNextUnlock()
        {
            if (_unlockRun!=_run || Practice) return false;
            if (!_unlockSettled)
            {
                _unlockSettled=true;
                _unlockIds.RemoveAll(id=>!_codex.CanOfferRelic(id,_data));
                if (_unlockIds.Count>0)
                {
                    _protectUntil=Time.unscaledTime+.2f;
                    Fx("Relic",.17f);
                }
            }
            if (_unlockPage>=_unlockIds.Count) return false;
            int id=_unlockIds[_unlockPage], grade=RelicGrade(id);
            string color=GradeColors[grade];
            bool won=_run.Phase=="won";
            var panel=Pic(_modal,"Panel",800,450,820,won ? 806 : 740);
            panel.name="RelicUnlock";
            Dialog(panel,.94f);
            var p=panel;
            if (won)
            {
                ArchiveTitle(panel,410,70,696,346);
                Label(panel,$"{_run.Wave}라운드 승리",410,68,336,72,43,Gold,true).name="UnlockVictory";
                p=Node(panel,"UnlockReward",410,436,820,740);
            }
            Label(p,"새 유물 해금",410,won ? 66 : 78,496,66,won ? 32 : 43,won ? White : Gold,true);
            Label(p,$"{_unlockPage+1} / {_unlockIds.Count}",691,won ? 66 : 80,154,48,25,Lilac).name="UnlockPage";
            Halo(p,410,222,364,224,color+"88");
            var ornament=Node(p,"UnlockSetting",410,216,266,92);
            ornament.localScale=Vector3.one*1.65f;
            SiegeInlay.Place(ornament,SiegeInlay.Motif.Relic,133,46,266,92,Ink(color));
            Pic(p,Icon(id),410,216,150,150).name="UnlockIcon";
            Label(p,Grades[grade],410,314,260,42,25,color);
            Label(p,Names[id],410,366,716,68,38,color,true).name="UnlockName";
            Pic(p,null,410,404,506,2,color+"88");
            Label(p,RelicCopy(id),410,483,725,147,30).lineSpacing=18;
            string reason=id is >=44 and <=47
                ? $"{Tribes[id-44]} {Goals[id-44]} {_data.TraitGoals[id-44]}회 달성"
                : $"서로 다른 유물 {_data.DiscoveryGoal(id)}종 발견";
            Label(p,reason+"   ·   다음 판부터 등장",410,578,725,49,24,Lilac);
            bool more=_unlockPage+1<_unlockIds.Count;
            ButtonAt(p,more ? "다음 유물" : "결과 보기",410,654,more ? 340 : 404,94,AdvanceUnlock);
            return true;
        }

        private void AdvanceUnlock()
        {
            if (_unlockRun!=_run || _unlockPage>=_unlockIds.Count || Time.unscaledTime<_protectUntil) return;
            _protectUntil=Time.unscaledTime+.18f;
            _unlockPage++;
            if (_unlockPage<_unlockIds.Count) Fx("Relic",.15f);
            Redraw();
        }
    }
}
