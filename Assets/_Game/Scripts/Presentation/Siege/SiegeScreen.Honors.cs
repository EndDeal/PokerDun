using System;
using System.Collections;
using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private struct HonorLeader
        {
            public string Key;
            public int Value;

            public void Consider(string key,int value)
            {
                // Both lists are in summon order. On a tie, keep the earlier individual.
                if (value<=Value) return;
                Key=key;
                Value=value;
            }
        }

        private SiegeRun _honorRun;
        private readonly int[] _honorRelics=new int[SiegeBalance.RelicCount];
        private readonly int[] _beforeRelics=new int[SiegeBalance.RelicCount];
        private readonly List<(int Attack,int Tank,bool Active)> _beforeFighters=new(128);
        private int _honorWave, _finishedWave;
        private HonorLeader _roundAttack, _roundTank;

        private void BindHonors()
        {
            if (_honorRun!=_run) RestoreHonorRelics(null);
        }

        private void RestoreHonorRelics(int[] counts)
        {
            _honorRun=_run;
            _honorWave=_finishedWave=0;
            _roundAttack=_roundTank=default;
            _beforeFighters.Clear();
            Array.Clear(_honorRelics,0,_honorRelics.Length);
            if (counts==null || Practice) return;
            for (int i=0;i<Math.Min(counts.Length,_honorRelics.Length);i++)
                _honorRelics[i]=Math.Max(0,counts[i]);
        }

        private int[] ExportHonorRelics()
        {
            BindHonors();
            // Mid-battle restores replay from preparation, including the opening potion.
            var confirmed=_honorWave>0 && _run?.Phase is "battle" or "revive" ? _beforeRelics : _honorRelics;
            return (int[])confirmed.Clone();
        }

        private void CountHonorRelic(SiegeRelicCue cue)
        {
            if (_run==null || Practice) return;
            BindHonors();
            int id=cue.RelicId;
            if ((uint)id>=(uint)_honorRelics.Length) return;
            // The retry restores all combat state before publishing its own trigger.
            if (id==39 && _honorWave>0 && _run.PhoenixUsed && _run.Phase=="prepare")
                Array.Copy(_beforeRelics,_honorRelics,_honorRelics.Length);
            if (_honorRelics[id]<int.MaxValue) _honorRelics[id]++;
        }

        private void BeginHonors()
        {
            if (_run==null || Practice) return;
            BindHonors();
            _honorWave=_run.Wave;
            _finishedWave=0;
            _roundAttack=_roundTank=default;
            Array.Copy(_honorRelics,_beforeRelics,_honorRelics.Length);
            _beforeFighters.Clear();
            var all=_run.Participants;
            for (int i=0;i<all.Count;i++)
            {
                var fighter=all[i];
                _beforeFighters.Add((fighter.DamageDealt,fighter.DamageTaken+fighter.DamageBlocked,fighter.Hp>0));
            }
        }

        private void EndHonors()
        {
            if (_honorWave==0 || _honorRun!=_run || _run.Phase is "battle" or "revive") return;
            int wave=_honorWave;
            _honorWave=0;
            if (_run.Phase=="prepare") return; // The feather cancelled this attempt.
            // Participants retain casualties. Mid-battle summons append with a zero baseline.
            var all=_run.Participants;
            for (int i=0;i<all.Count;i++)
            {
                var fighter=all[i];
                var before=i<_beforeFighters.Count ? _beforeFighters[i] : default;
                _roundAttack.Consider(fighter.Key,fighter.DamageDealt-before.Attack);
                _roundTank.Consider(fighter.Key,fighter.DamageTaken+fighter.DamageBlocked-before.Tank);
            }
            if (_run.Phase is "draw" or "offer") _finishedWave=wave;
        }

        private void ShowRoundHonors()
        {
            if (_finishedWave==0 || _honorRun!=_run || _screenRecovery || _settings || _guide) return;
            int wave=_finishedWave;
            _finishedWave=0;
            if (_roundAttack.Value==0 && _roundTank.Value==0) return;
            bool offer=_run.Phase=="offer", shop=offer && _run.IsMarket;
            if (offer ? !_dialog : _run.Phase!="draw") return;
            // The shop has controls along the lower edge. Keep its smaller notice beside the title.
            var parent=offer ? _dialog : _controls;
            var strip=shop ? Pic(parent,null,1305,94,318,128,"#1B122DF5") :
                Pic(parent,null,800,offer ? 824 : 815,1080,86,"#1B122DF5");
            strip.name="RoundHonors";
            var group=strip.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts=false;
            group.interactable=false;
            Pic(strip,null,2,strip.sizeDelta.y/2,4,strip.sizeDelta.y,ArchiveLeaf);
            Label(strip,$"{wave}라운드 MVP",shop ? 159 : 105,shop ? 24 : 43,shop ? 300 : 196,42,26,Gold)
                .name="HonorRound";
            void Line(HonorLeader leader,bool tank)
            {
                string title=tank ? "탱킹" : "공격";
                string value=leader.Value>0 ? $"{UnitName(leader.Key)}   {leader.Value:N0}" : "기록 없음";
                float x=tank ? 850 : 424;
                string tint=tank ? "#91E9DD" : "#FFAE9D";
                if (!shop && leader.Value>0) Pic(strip,"Units/"+leader.Key,x-168,43,70,70,"#FFFFFF",0);
                Label(strip,$"<color={tint}>{title}</color>  {value}",shop ? 159 : x+36,
                    shop ? (tank ? 101 : 63) : 43,shop ? 302 : 343,43,shop ? 23 : 27)
                    .name=tank ? "HonorTank" : "HonorAttack";
            }
            Line(_roundAttack,false);
            Line(_roundTank,true);
            StartCoroutine(FadeRoundHonors(group,_run.Phase));
        }

        private IEnumerator FadeRoundHonors(CanvasGroup group,string phase)
        {
            float start=Time.unscaledTime;
            while (group && group.gameObject.activeInHierarchy && _run?.Phase==phase)
            {
                float t=Time.unscaledTime-start;
                if (t>=2.8f) break;
                group.alpha=Mathf.Clamp01((2.8f-t)/.35f);
                yield return null;
            }
            if (group) Destroy(group.gameObject);
        }

        private void JourneyLeaders(RectTransform parent,SiegeRecord record,int x,int y,bool celebrate)
        {
            void Award(SiegeFighterRecord fighter,bool mvp)
            {
                string accent=mvp ? Gold : "#90E8DA";
                var strip=Pic(parent,null,x+(mvp ? -334 : 334),y,654,94,mvp ? "#493044" : "#233745");
                strip.name=mvp ? "JourneyMvp" : "JourneySurvivor";
                Pic(strip,null,3,47,6,94,accent);
                if (fighter!=null)
                {
                    var portrait=Pic(strip,"Units/"+fighter.Key,59,47,88,88,White,0);
                    if (celebrate) StartCoroutine(Salute(portrait));
                }
                Label(strip,mvp ? "MVP" : "최장 생존",188,26,158,43,27,accent,true);
                Label(strip,fighter==null ? "기록 없음" : UnitName(fighter.Key),451,26,366,46,31,White,true)
                    .name="LeaderName";
                string line=mvp ? "준 피해 + 받은 피해 + 막은 피해"+(fighter==null ? "" : $"   {fighter.Contribution:N0}") :
                    fighter==null ? "연속 생존 기록 없음" :
                    $"{fighter.Wave}라운드 소환   ·   {fighter.BestSurvival}라운드 연속 생존";
                Label(strip,line,373,68,543,42,24,accent).name="LeaderScore";
            }
            Award(record.Mvp,true);
            Award(record.LongestSurvivor,false);
        }

        private static IEnumerator Salute(RectTransform portrait)
        {
            float start=Time.unscaledTime;
            while (portrait && portrait.gameObject.activeInHierarchy)
            {
                float t=(Time.unscaledTime-start)/.32f;
                if (t>=1) break;
                portrait.localScale=Vector3.one*(1+.09f*Mathf.Sin(t*Mathf.PI));
                yield return null;
            }
            if (portrait) portrait.localScale=Vector3.one;
        }

        private void ResultHonors(RectTransform panel,SiegeRecord record)
        {
            BindHonors();
            HonorLeader attack=default,tank=default;
            bool journey=record?.HasJourney==true;
            if (journey) JourneyLeaders(panel,record,710,211,true);
            if (record!=null)
            {
                // SettleHistory has moved every fighter, including fallen allies, into the record.
                foreach (var unit in record.Fighters)
                {
                    attack.Consider(unit.Key,unit.Dealt);
                    tank.Consider(unit.Key,unit.Taken+unit.Blocked);
                }
            }
            int top=-1;
            foreach (int id in _run.Relics)
                if (_honorRelics[id]>0 && (top<0 || _honorRelics[id]>_honorRelics[top])) top=id;
            void Portrait(int column,string title,string key,string name,string detail,string accent)
            {
                var tile=Pic(panel,null,262+448*column,journey ? 335 : 269,432,journey ? 132 : 174,"#33243E");
                tile.name=column==0 ? "ResultAttack" : column==1 ? "ResultTank" : "ResultTreasure";
                Pic(tile,null,216,2,432,4,accent);
                int center=key==null ? 216 : 271;
                if (key!=null) Pic(tile,key,68,journey ? 68 : 91,106,106,"#FFFFFF",column==2 ? -1 : 0);
                Label(tile,title,center,journey ? 29 : 39,302,42,26,accent);
                Label(tile,name,center,journey ? 67 : 89,302,journey ? 44 : 54,journey ? 29 : 32,White,true).name="HonorName";
                Label(tile,detail,center,journey ? 106 : 138,302,42,25,"#E6D7EA").name="HonorDetail";
            }
            Portrait(0,"공격 1위",attack.Value>0 ? "Units/"+attack.Key : null,
                attack.Value>0 ? UnitName(attack.Key) : "기록 없음",$"준 피해  {attack.Value:N0}","#FFAE9D");
            Portrait(1,"탱킹 1위",tank.Value>0 ? "Units/"+tank.Key : null,
                tank.Value>0 ? UnitName(tank.Key) : "기록 없음",$"받은 피해 + 막은 피해  {tank.Value:N0}","#91E9DD");
            Portrait(2,"대표 유물",top>=0 ? Icon(top) : null,top>=0 ? Names[top] : "발동 기록 없음",
                top>=0 ? $"{_honorRelics[top]:N0}회 발동" : $"보유 유물  {_run.Relics.Count}개",Gold);

            int mid=journey ? 459 : 439;
            Label(panel,"완성한 시너지",178,mid,248,56,30,Gold);
            int count=0;
            for (int i=0;i<SynergyNames.Length;i++) if (_run.SynergyCount(i)>=2) count++;
            if (count==0) Label(panel,"완성한 세트 없음",820,mid,930,60,28,Lilac);
            int index=0;
            for (int i=0;i<SynergyNames.Length;i++)
            {
                int level=SiegeHand.SynergyTier(_run.SynergyCount(i));
                if (level<2) continue;
                int x=430+263*(index%4), y=count<=4 ? mid : mid+(index<4 ? -1 : 1)*(journey ? 26 : 31);
                Pic(panel,i<4 ? "Relics/Suit"+i : "Synergy"+i,x-82,y,47,47);
                Label(panel,$"{SynergyNames[i]}  {level}세트",x+30,y,181,48,26,SynergyColors[i])
                    .name="ResultSet"+i;
                index++;
            }
        }
    }
}
