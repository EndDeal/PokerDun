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

        private void JourneyLeaders(RectTransform parent,SiegeRecord record)
        {
            var best=record.Mvp;
            var survivor=record.LongestSurvivor;
            bool same=best!=null && best.Id==survivor?.Id;
            bool pair=best!=null && survivor!=null;
            if (same)
            {
                var strip=Pic(parent,null,774,208,1324,94,"#382944");
                strip.name="JourneyMvp";
                Pic(strip,"Units/"+best.Key,62,47,92,92,"#FFFFFF",0);
                Label(strip,UnitName(best.Key),259,26,291,45,29,White,true).name="LeaderName";
                Label(strip,$"{best.Wave}라운드 소환",259,68,291,42,23,"#D9CBE1");
                Label(strip,$"MVP    기여도 {best.Contribution:N0}",625,47,415,53,27,Gold).name="LeaderScore";
                Label(strip,$"최장 생존    {best.BestSurvival}라운드 연속",1073,47,463,53,27,"#90E8DA");
                return;
            }
            void Award(SiegeFighterRecord fighter,bool mvp)
            {
                if (fighter==null) return;
                string accent=mvp ? Gold : "#90E8DA";
                var strip=Pic(parent,null,774+(pair ? (mvp ? -334 : 334) : 0),208,654,94,mvp ? "#493044" : "#233745");
                strip.name=mvp ? "JourneyMvp" : "JourneySurvivor";
                Pic(strip,null,3,47,6,94,accent);
                Pic(strip,"Units/"+fighter.Key,59,47,88,88,"#FFFFFF",0);
                Label(strip,mvp ? "MVP" : "최장 생존",188,26,158,43,27,accent,true);
                Label(strip,UnitName(fighter.Key),451,26,366,46,31,White,true).name="LeaderName";
                string line=mvp ? $"준 피해 + 받은 피해 + 막은 피해   {fighter.Contribution:N0}" :
                    $"{fighter.Wave}라운드 소환   ·   {fighter.BestSurvival}라운드 연속 생존";
                Label(strip,line,373,68,543,42,24,White).name="LeaderScore";
            }
            Award(best,true);
            Award(survivor,false);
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

        private sealed class Honoree
        {
            public SiegeFighterRecord Fighter;
            public readonly List<(string Key,string Title,string Detail,string Color)> Medals=new(4);
        }

        // The live settlement and the exported card use the same saved individuals.
        // Identical species and even summons in the same wave can have different IDs.
        private static List<Honoree> Winners(SiegeRecord record)
        {
            var winners=new List<Honoree>(4);
            if (record==null) return winners;
            void Add(SiegeFighterRecord f,string key,string title,string detail,string color)
            {
                var winner=winners.Find(w=>w.Fighter.Id==f.Id);
                if (winner==null)
                {
                    winner=new Honoree { Fighter=f };
                    winners.Add(winner);
                }
                winner.Medals.Add((key,title,detail,color));
            }
            if (record.HasJourney)
            {
                if (record.Mvp is { } best)
                    Add(best,"JourneyMvp","MVP",$"기여도 {best.Contribution:N0}",Gold);
                if (record.LongestSurvivor is { } survivor)
                    Add(survivor,"JourneySurvivor","최장 생존",$"{survivor.BestSurvival}라운드 연속 생존","#90E8DA");
            }
            SiegeFighterRecord attack=null,tank=null;
            int dealt=0,defended=0;
            foreach (var f in record.Fighters)
            {
                if (f.Dealt>dealt) { attack=f; dealt=f.Dealt; }
                if (f.Taken+f.Blocked>defended) { tank=f; defended=f.Taken+f.Blocked; }
            }
            if (attack!=null) Add(attack,"ResultAttack","공격 1위",$"준 피해 {dealt:N0}","#FFAE9D");
            if (tank!=null) Add(tank,"ResultTank","탱킹 1위",$"피격 + 방어 {defended:N0}","#9AD7FF");
            return winners;
        }

        private void DrawHonorees(RectTransform panel,List<Honoree> winners,int x,int y,int relic,bool celebrate)
        {
            int count=winners.Count+(relic>=0 ? 1 : 0);
            for (int i=0;i<count;i++)
            {
                // Fill the 1324 x 236 band. With three entries the first portrait spans both rows.
                bool shortRow=count>=4 || count==3 && i>0;
                bool lower=count==3 ? i==2 : i>=2;
                bool thirds=count==5 && lower;
                int width=count==1 ? 1324 : thirds ? 432 : 654;
                bool right=(count==3 && i>0) || i%2==1;
                int cx=x+(count==1 ? 0 : thirds ? (i-3)*446 : right ? 335 : -335);
                int cy=y+(shortRow ? lower ? 62 : -62 : 0);
                int height=shortRow ? 112 : 236;
                var tile=Pic(panel,null,cx,cy,width,height,"#352740");
                if (i==winners.Count)
                {
                    tile.name="ResultTreasure";
                    int center=width/2+(shortRow ? 51 : 91);
                    int size=shortRow ? 88 : 144;
                    Pic(tile,Icon(relic),size*.62f,height/2,size,size);
                    Label(tile,Names[relic],center,shortRow ? 31 : 88,width-size-42,48,shortRow ? 26 : 32,White,true)
                        .name="HonorName";
                    Label(tile,"대표 유물",center-73,shortRow ? 78 : 151,134,43,25,Gold);
                    Label(tile,$"{_honorRelics[relic]:N0}회 발동",center+71,shortRow ? 78 : 151,150,43,24)
                        .name="HonorDetail";
                    continue;
                }
                FighterMedals(tile,winners[i],celebrate);
            }
        }

        private void FighterMedals(RectTransform tile,Honoree winner,bool celebrate)
        {
            var f=winner.Fighter;
            var medals=winner.Medals;
            tile.name=medals[0].Key;
            int width=(int)tile.sizeDelta.x,height=(int)tile.sizeDelta.y;
            bool compact=height<120,wide=width>700;
            int side=wide ? 204 : compact ? 90 : 166;
            int portraitX=wide ? 157 : compact ? 56 : 108;
            var portrait=Pic(tile,"Units/"+f.Key,portraitX,wide ? 118 : compact ? 56 : 97,side,side,"#FFFFFF",0);
            if (celebrate) StartCoroutine(Salute(portrait));
            Pic(tile,null,3,height/2,6,height,medals[0].Color);
            int start=wide ? 634 : compact ? 106 : 213;
            int rowWidth=width-start-(wide ? 65 : compact ? 12 : 18);
            int center=start+rowWidth/2;
            int step=compact ? 34 : Math.Min(54,172/medals.Count);
            int firstY=height/2-(medals.Count-1)*step/2+(wide ? 0 : compact ? 18 : 28);
            int nameY=wide ? 94 : compact ? (medals.Count==1 ? 30 : 22) : firstY/2-5;
            int waveWidth=compact ? width<500 ? 138 : 212 : 204;
            Label(tile,UnitName(f.Key),wide ? 434 : compact ? center-waveWidth/2 : center,nameY,
                wide ? 336 : compact ? rowWidth-waveWidth-4 : rowWidth,compact ? 38 : 52,
                wide ? 38 : compact ? width<500 ? 23 : 26 : 34,White,true).name="HonorName";
            Label(tile,$"{f.Wave}라운드 소환",wide ? 434 : compact ? start+rowWidth-waveWidth/2 : portraitX,
                wide ? 151 : compact ? nameY : 203,waveWidth,compact ? 34 : 46,
                compact ? width<500 ? 20 : 23 : 25,"#E1CEE6").name="HonorWave";
            for (int i=0;i<medals.Count;i++)
            {
                var medal=medals[i];
                int y=firstY+i*step, h=compact && medals.Count==1 ? 46 : step-4;
                var ribbon=Pic(tile,null,center,y,rowWidth,h,"#21182F");
                ribbon.name=medal.Key+"Medal";
                int pin=compact ? 14 : 18;
                Pic(ribbon,null,pin,h*.5f+4,10,15,medal.Color+"66");
                Pic(ribbon,null,pin,h*.5f-2,compact ? 10 : 14,compact ? 10 : 14,medal.Color)
                    .localRotation=Quaternion.Euler(0,0,45);
                int split=wide ? 211 : rowWidth<350 ? 133 : 168;
                int size=wide ? 31 : compact ? 23 : 26;
                Label(tile,medal.Title,start+(split+pin+14)*.5f,y,split-pin-16,h+6,size,medal.Color)
                    .name=medal.Key+"Title";
                string detail=rowWidth<350 && medal.Key=="ResultTank" ? $"합계 {f.Taken+f.Blocked:N0}" : medal.Detail;
                Label(tile,detail,start+(rowWidth+split)*.5f,y,rowWidth-split-4,h+6,size,White)
                    .name=i>0 ? medal.Key+"Score" : medal.Key.StartsWith("Journey") ? "LeaderScore" : "HonorDetail";
            }
        }

        private void ResultHonors(RectTransform panel,SiegeRecord record)
        {
            BindHonors();
            int top=-1;
            foreach (int id in _run.Relics)
                if (_honorRelics[id]>0 && (top<0 || _honorRelics[id]>_honorRelics[top])) top=id;
            int count=0;
            for (int i=0;i<SynergyNames.Length;i++) if (_run.SynergyCount(i)>=2) count++;
            var winners=Winners(record);
            int yCenter=count==0 ? 337 : count<=4 ? 296 : 282;
            if (winners.Count==0 && top<0)
            {
                if (record!=null) Label(panel,$"소환 {record.Fighters.Length}마리    ·    보유 유물 {record.Relics.Length}개",
                    710,yCenter,1184,85,36,White,true).name="ResultSummary";
            }
            else DrawHonorees(panel,winners,710,yCenter,top,true);
            if (count==0) return;
            const int mid=459;
            Label(panel,"완성한 시너지",178,mid,248,56,30,Gold);
            int index=0;
            for (int i=0;i<SynergyNames.Length;i++)
            {
                int level=SiegeHand.SynergyTier(_run.SynergyCount(i));
                if (level<2) continue;
                int x=430+263*(index%4), y=count<=4 ? mid : mid+(index<4 ? -26 : 26);
                Pic(panel,i<4 ? "Relics/Suit"+i : "Synergy"+i,x-82,y,47,47);
                Label(panel,$"{SynergyNames[i]}  {level}세트",x+30,y,181,48,26,SynergyColors[i])
                    .name="ResultSet"+i;
                index++;
            }
        }
    }
}
