using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private sealed class Arrival
        {
            public Actor Actor;
            public Flipbook Seal;
            public float Delay;
            public Sprite[] Spawn;
        }

        private const float PreviewSeconds=3.40f;
        private const float FeaturedAt=.22f;
        private readonly CanvasGroup[] _resultFaces=new CanvasGroup[5];
        private CanvasGroup _rankFade, _summaryFade;
        private readonly List<(string Key, Image Icon, Sprite[] Frames)> _portraits=new();
        private float _finishAt;
        private readonly RectTransform[] _playedCards=new RectTransform[5];
        private readonly Vector2[] _cardPositions=new Vector2[5];
        private int _lastBeat;
        private readonly List<Arrival> _arrivals=new();
        private readonly List<RectTransform> _sparks=new();
        private Actor _featured;
        private Vector2 _source;
        private Image _hero;
        private Flipbook _heroSeal, _spawn;
        private RectTransform _stageSeal, _conjureFloor, _announcement;
        private RectTransform _arrivalCrest;
        private SiegeAscension _ascension;
        private RectTransform _previewPanel;
        private CanvasGroup _captionFade, _rosterFade, _sealFade, _floorFade;
        private float _featuredSize, _arrivalStart, _summonAt;
        private RectTransform _battleKeycap;
        private RectTransform _suspendedGroupHelp;

        private void ShowPreparationHand(bool visible)
        {
            for (int i=0;i<_playedCards.Length;i++)
                if (_playedCards[i]) _playedCards[i].gameObject.SetActive(visible);
            if (_summaryFade) _summaryFade.gameObject.SetActive(visible);
            if (!visible)
            {
                _suspendedGroupHelp=_groupHelp && _groupHelp.transform.parent.gameObject.activeSelf
                    ? (RectTransform)_groupHelp.transform.parent : null;
                if (_suspendedGroupHelp) _suspendedGroupHelp.gameObject.SetActive(false);
            }
            else if (_suspendedGroupHelp)
            {
                _suspendedGroupHelp.gameObject.SetActive(true);
                _suspendedGroupHelp=null;
            }
        }

        private void BeginSummon(int firstNew)
        {
            _arrivalStart=Time.unscaledTime;
            _summonAt=_arrivalStart+PreviewSeconds;
            if (!_desktop)
            {
                // Separate buttons keep a held finger on the result from starting combat.
                _touchSkip=TouchAction("넘기기",DismissResult);
                _touchSkip.anchoredPosition=_touchFight.anchoredPosition;
                _touchSkip.sizeDelta=_touchFight.sizeDelta;
                _touchFight.gameObject.SetActive(false);
            }
            else ShowBattleKey(false);
            ShowPreparationHand(false);
            FocusHandResult(true);
            _summaryFade.alpha=0;
            _summaryFade.blocksRaycasts=false;
            _lastBeat=-1;
            var pointer=UnityEngine.InputSystem.Pointer.current;
            _holdFocus=pointer!=null;
            if (pointer!=null) _revealPoint=pointer.position.ReadValue();
            for (int i=0;i<5;i++) _cardPositions[i]=_playedCards[i].anchoredPosition;
            int rank=_run.Rank;
            // Primary summons are first. Relic extras never steal the central entrance.
            _finishAt=0;
            // Existing survivors never take part, including survivors with the same sprite key.
            for (int i=firstNew;i<_run.Units.Count;i++)
            {
                var unit=_run.Units[i];
                var actor=_actors.Find(a=>a.Unit.Id==unit.Id);
                if (actor==null || !unit.Ally) continue;
                int n=i-firstNew;
                if (n==0 && UnitGrade(unit.Key)>=4) _featured=actor;
                float width=Mathf.Clamp(actor.Root.sizeDelta.x*1.27f,66,121);
                string tint=GradeColors[UnitGrade(unit.Key)];
                var seal=ClipAt(_summonFx,"Seal",actor.Point.x,actor.Point.y-5,width,tint);
                seal.View.name="Summon_"+unit.Id;
                float delay=.075f+n*.46f;
                _finishAt=Mathf.Max(_finishAt,delay+.86f);
                _arrivals.Add(new Arrival { Actor=actor, Seal=seal, Delay=delay,
                    Spawn=unit.Key=="s3" ? Strip("Spawn_s3") : null });
            }

            if (_featured!=null)
            {
                _finishAt=Mathf.Max(_finishAt,1.86f);
                StageMonster(_featured.Unit.Key[1]-'0');
            }
            Announce(rank);
            AdvanceSummon();
        }

        private void StageMonster(int rank)
        {
            _source=new Vector2(932,477);
            _featuredSize=142+rank*9;
            float width=_featuredSize*1.16f;
            string tint=RankColor(rank);
            _stageSeal=Node(_summonStage,"Conjure",_source.x,_source.y,0,0);
            _sealFade=_stageSeal.gameObject.AddComponent<CanvasGroup>();
            if (_run.Rank==9 && rank==9) RoyalSealTitle(tint);
            var floor=Node(_conjureFloor,"SealLight",_source.x,_source.y,0,0);
            _floorFade=floor.gameObject.AddComponent<CanvasGroup>();
            bool signature=_run.Rank>=8 && rank>=8;
            string glow=signature ? Tints[_featured.Unit.Clan] : tint;
            Halo(floor,0,-49,width*1.48f,width*1.05f,glow+"8A");
            Halo(floor,0,-6,width*1.27f,width*.45f,signature ? glow+"68" : "#FFF3B5CF");
            _heroSeal=ClipAt(floor,"Portal",0,-width*.048f,width);
            _spawn=ClipAt(floor,"Spawn",0,-_featuredSize*.22f,_featuredSize);
            if (signature)
            {
                Pic(floor,null,0,-4,133,19,"#170D259E").GetComponent<Image>().sprite=Footprint();
                var effect=Node(floor,"Ascension"+_featured.Unit.Key,0,0,440,400);
                _ascension=effect.gameObject.AddComponent<SiegeAscension>();
                _ascension.Prepare(_featured.Unit.Clan,_run.Rank==9);
            }
            if (_run.Rank>=7) BuildArrivalCrest(floor,_run.Rank);
            int count=signature ? 0 : 5+rank*2;
            for(int i=0;i<count;i++)
            {
                float side=i%3==0 ? 8 : 5;
                var spark=Pic(_stageSeal,null,0,0,side,side,i%2==0 ? "#FFF3BC" : tint);
                spark.localRotation=Quaternion.Euler(0,0,i%2==0 ? 45 : 0);
                _sparks.Add(spark);
            }
            _hero=Pic(_summonStage,null,0,0,_featuredSize,_featuredSize).GetComponent<Image>();
            _hero.name="FeaturedMonster";
            _hero.sprite=_featured.Frames[0];
            _featured.Figure.enabled=false;
            _featured.Track.gameObject.SetActive(false);
        }

        // Draw under the field, health bars and coach. Ascension by relic alone
        // never changes the hand's heraldry. The existing portal owns the fade.
        private void BuildArrivalCrest(RectTransform floor,int rank)
        {
            bool royal=rank==9;
            _arrivalCrest=Node(floor,royal ? "RoyalCrest" : "HandCrest"+rank,0,0,0,0);
            if (royal)
            {
                // Separate the crown from the bright battlement torch behind it.
                Halo(_arrivalCrest,8,-56,164,140,"#180D28FF");
                Pic(_arrivalCrest,Icon(9),0,-51,59,59).name="CrownInlay";
            }
            // Four different suits for quads, a five-stone diadem of one suit for a flush.
            int count=rank==7 ? 4 : 5;
            for (int i=0;i<count;i++)
            {
                float p=i-(count-1)*.5f;
                int suit=rank==7 ? i : Suits.IndexOf(_run.SummonCards[0][1]);
                float x=p*48, y=(rank==7 ? 13 : 4)*p*p;
                float side=rank==7 ? 29 : 26;
                var gem=Pic(_arrivalCrest,null,x,y,side,side,rank==7 ? RankColor(rank) : "#24182E");
                gem.localRotation=Quaternion.Euler(0,0,45);
                if (rank==7) Pic(gem,null,side/2,side/2,side-4,side-4,"#24182E");
                Pic(_arrivalCrest,"Relics/Suit"+suit,x,y,side,side);
            }
        }

        // Share the portal's lifetime and fade. Leave the field clear if a bar or warning needs it.
        private void RoyalSealTitle(string tint)
        {
            if (OpeningPattern!=0) return;
            const int offset=88;
            var center=CanvasPoint(_source)+Vector2.down*offset;
            foreach (var actor in _actors)
            {
                if (actor.Unit.Hp<=0) continue;
                var gap=actor.BarPoint-center;
                if (Mathf.Abs(gap.x)<206 && Mathf.Abs(gap.y)<45) return;
                var foot=CanvasPoint(actor.Point)-center;
                if (Mathf.Abs(foot.x)<195 && foot.y<33 && foot.y> -actor.Root.sizeDelta.y-30) return;
            }
            var ribbon=Pic(_stageSeal,null,0,offset,336,52,"#190E24EB");
            ribbon.name="RoyalSealTitle";
            for(int sign=-1;sign<=1;sign+=2)
            {
                Pic(ribbon,null,168,26+sign*25,320,2,tint);
                Pic(ribbon,null,168+sign*148,26,24,3,tint);
                Pic(ribbon,null,168+sign*131,26,9,9,Gold).localRotation=Quaternion.Euler(0,0,45);
            }
            Label(ribbon,Ranks[9],168,26,246,50,34,tint,true).name="RoyalSealRank";
        }

        private SiegeRankBurst _burst;
        private int _revealGrade, _revealBeat;
        private float _nextRevealSound;
        private readonly bool[] _rankCards=new bool[5];
        private readonly Image[] _faceGlows=new Image[5];
        private Flipbook _leftFlame, _rightFlame;

        private void Announce(int rank)
        {
            var sources=SummonGroups();
            var groups=sources.Where(g=>FromHand(g.Id)).ToArray();
            string tint=RankColor(rank);
            float width=Mathf.Max(676,groups.Length*202+68);
            const float height=496;
            float center=width*.5f;
            _announcement=Node(_summonStage,"SummonRank",800,450,1600,900);
            _captionFade=_announcement.gameObject.AddComponent<CanvasGroup>();
            _captionFade.blocksRaycasts=false;
            _resultDim=Pic(_announcement,null,800,450,1600,900,"#0C061969");
            CoverView(_resultDim);
            _revealGrade=PokerDungeon.Domain.Siege.SiegeHand.Grade(rank);
            _revealBeat=0;
            _nextRevealSound=0;
            if (_revealGrade>=2)
            {
                var fan=Node(_announcement,"RankBurst",800,450,1600,900);
                _burst=fan.gameObject.AddComponent<SiegeRankBurst>();
                _burst.Prepare(_revealGrade,Ink(tint));
                if (_revealGrade>=3)
                {
                    float size=94+_revealGrade*21;
                    _leftFlame=ClipAt(fan,"Ember",800-center,433,size);
                    _rightFlame=ClipAt(fan,"Ember",800+center,433,size);
                }
            }
            _previewPanel=Pic(_announcement,"Panel",800,450,width,height);
            _previewPanel.name="HandResult";

            // The same five faces stay visible as the list unfolds underneath them.
            var top=Node(_previewPanel,"ResultHand",center,128,width,256);
            var title=Node(top,"ResultTitle",center,59,width,108);
            _rankFade=title.gameObject.AddComponent<CanvasGroup>();
            Halo(title,center,54,width*.86f,130,tint+"4F");
            int font=46+rank;
            Label(title,Ranks[rank],center,54,width-92,86,font,tint,true);
            for (int sign=-1;sign<=1;sign+=2)
            {
                float start=Ranks[rank].Length*font*.5f+25;
                float length=center-start-48;
                Pic(title,null,center+sign*(start+length*.5f),54,length,3,tint+"88");
                for (int j=0;j<=rank/3;j++)
                {
                    float side=15-j*3;
                    Pic(title,null,center+sign*(start+19*j),54,side,side,tint)
                        .localRotation=Quaternion.Euler(0,0,45);
                }
            }
            for (int i=0;i<5;i++)
            {
                string card=_run.Cards[i];
                var slot=Node(top,"ResultSlot",center+(i-2)*100,163,90,125);
                _resultFaces[i]=slot.gameObject.AddComponent<CanvasGroup>();
                _rankCards[i]=Highlight(card);
                _faceGlows[i]=_rankCards[i] ? Halo(slot,45,62,211,228,tint) : null;
                ResultCard(slot,card,45,62,true,_rankCards[i],_run.SummonCards.Contains(card));
            }

            var roster=Node(_previewPanel,"SummonRoster",center,376,width,240);
            _rosterFade=roster.gameObject.AddComponent<CanvasGroup>();
            Pic(roster,null,center,1,width-104,2,tint+"63");
            for (int i=0;i<groups.Length;i++)
            {
                var group=groups[i];
                string key=group.Key;
                float x=center+(i-(groups.Length-1)*.5f)*202;
                int grade=UnitGrade(key);
                string color=GradeColors[grade];
                Halo(roster,x,65,182,105,color+"70");
                SiegeInlay.Place(roster,SiegeInlay.Motif.Summon,x,102,158,74,Ink(color));
                float side=Mathf.Clamp(FrameSize(key)*1.32f,92,121);
                var portrait=Pic(roster,null,x,105-side/2,side,side).GetComponent<Image>();
                portrait.name="Preview_"+key;
                var idle=Strip("Idle/"+key);
                portrait.sprite=idle[0];
                _portraits.Add((key,portrait,idle));
                Label(roster,SummonLine(key,group.Count),x,126,200,40,23,color);
                int clan=Suits.IndexOf(key[0]);
                string tribe=$"<color={Tints[clan]}>{Symbols[clan]} {Tribes[clan]}</color>";
                Label(roster,$"{tribe}   {Grades[grade]}",x,161,199,38,20,color);
            }
            int basic=groups.Sum(g=>g.Count);
            if (groups.Length>0 && groups[0].Id==RainbowLens)
            {
                Pic(roster,Icon(RainbowLens),54,204,38,38);
                Label(roster,$"{Names[RainbowLens]} 승급   {Promotion(groups[0].Key)}",center+20,204,width-106,44,23,Gold,true)
                    .name="LensPromotion";
            }
            else
                Label(roster,$"족보 소환 {basic}마리",center,205,width-65,38,22,Lilac);
            BuildRelicRoster(sources.Where(g=>!FromHand(g.Id)).ToArray());

            // Unit-bound relic marks follow the arriving monster. Card and currency pulses stay immediate.
            foreach (var pulse in _pulses)
            {
                if (pulse.Targets.Count==0 || pulse.Phase!="prepare") continue;
                var target=_arrivals.Find(a=>a.Actor.Unit.Id==pulse.Targets[0].UnitId);
                if (target==null) continue;
                pulse.Start=_fxTime+PreviewSeconds+target.Delay;
                pulse.Frame.alpha=pulse.Light.alpha=0;
            }
        }

        private void RankReveal(float elapsed)
        {
            float hit=elapsed-.35f;
            if (_burst)
            {
                _burst.Sample(elapsed);
                if (_revealGrade>=3)
                {
                    float flame=Mathf.Sin(Mathf.PI*Mathf.Clamp01(hit/1.52f));
                    _leftFlame.Loop(hit*1.95f);
                    _rightFlame.Loop(.34f+hit*1.95f);
                    Opacity(_leftFlame.View,flame);
                    Opacity(_rightFlame.View,flame);
                }
            }

            int beats=_revealGrade>=5 ? 3 : _revealGrade>=3 ? 2 : 1;
            if (_revealBeat<beats && hit>=_revealBeat*.31f && elapsed>=_nextRevealSound)
            {
                int beat=_revealBeat++;
                // A slow frame can cross an entire accent. Keep the hand and seal,
                // skip a stale middle tick and never replay a burst of missed beats.
                bool seal=beat==beats-1 && _revealGrade>=4;
                if (_sound && (beat==0 || seal || hit-beat*.31f<.19f))
                {
                    if (beat == 0) Fx("Hand" + _run.Rank, .27f, true);
                    else if (seal) Fx("Seal", .21f, true);
                    else if (_run.Rank==9) Fx("Crown", .16f, true);
                    else Fx(_run.Rank==8 ? "ProcAlt" : "Proc", .21f, true);
                    _nextRevealSound=elapsed+.21f;
                    Duck(.33f);
                }
            }

            // A short squash and recoil on the caption only. The hand and the battlefield remain stable.
            float impact=Mathf.Sin(Mathf.PI*Mathf.Clamp01(hit/.35f));
            float weight=_revealGrade/6f;
            _rankFade.transform.localScale=Vector3.one*(1+impact*(.035f+.10f*weight));
            for (int i=0;i<5;i++)
            {
                if (!_rankCards[i]) continue;
                float p=Mathf.Clamp01((hit-i*.036f)/.38f);
                float lift=Mathf.Sin(p*Mathf.PI);
                var slot=(RectTransform)_resultFaces[i].transform;
                slot.anchoredPosition+=Vector2.up*(lift*(6+10*weight));
                slot.localScale=Vector3.one*(1+lift*(.035f+.06f*weight));
                Opacity(_faceGlows[i],lift*(.37f+.58f*weight));
            }
        }

        private bool ShowingHand => _turnSlot>=0 || (_announcement && Time.unscaledTime<_summonAt);

        private void ShowBattleKey(bool enabled)
        {
            if (!_battleKeycap || _battleKeycap.gameObject.activeSelf==enabled) return;
            _battleKeycap.gameObject.SetActive(enabled);
            _battleKeycap.parent.GetComponentInChildren<TMPro.TMP_Text>().rectTransform.anchoredPosition=
                enabled ? Vector2.left*38 : Vector2.zero;
        }

        private void DismissResult()
        {
            // Skip only the card presentation. Keep arrival spacing and relic marks in sync.
            float skipped=Mathf.Max(0,_summonAt-Time.unscaledTime);
            foreach (var pulse in _pulses)
                if (pulse.Phase=="prepare" && pulse.Start>_fxTime)
                    pulse.Start=Mathf.Max(_fxTime,pulse.Start-skipped);
            _summonAt=Time.unscaledTime;
            _summaryFade.alpha=1;
            _summaryFade.blocksRaycasts=true;
            AdvanceSummon();
        }

        private void RestoreBattleAction()
        {
            FocusHandResult(false);
            ShowPreparationHand(true);
            if (_desktop) ShowBattleKey(true);
            if (!_touchSkip || !_touchFight) return;
            _touchSkip.gameObject.SetActive(false);
            _touchSkip=null;
            var fight=_touchFight.GetComponent<SiegeButton>();
            fight.EarliestPress=Mathf.Max(fight.EarliestPress,Time.unscaledTime+.25f);
            _touchFight.gameObject.SetActive(true);
        }

        private void AdvanceSummon()
        {
            if (!_announcement) return;
            // A stale view must not block the next battle or a recovery redraw.
            foreach (var arrival in _arrivals)
                if (!arrival.Actor.Root || !arrival.Actor.Shadow || !arrival.Actor.Track)
                {
                    EndSummon();
                    return;
                }
            float elapsed=Time.unscaledTime-_arrivalStart;
            float t=Time.unscaledTime-_summonAt;
            if (t>=_finishAt)
            {
                if (_lastBeat<0 && _arrivals.Count>0) SummonAudio(_arrivals[0].Actor);
                EndSummon();
                return;
            }
            if (t<0)
            {
                float lift=Mathf.SmoothStep(0,1,elapsed/.15f);
                _captionFade.alpha=lift*Mathf.SmoothStep(0,1,-t/.16f);
                _previewPanel.localScale=Vector3.one*((.93f+.07f*lift)*(_desktop ? _uiScale : 1));
                for(int i=0;i<5;i++)
                {
                    float face=Mathf.SmoothStep(0,1,(elapsed-i*.052f)/.17f);
                    _resultFaces[i].alpha=face;
                    var slot=(RectTransform)_resultFaces[i].transform;
                    slot.anchoredPosition=new Vector2((i-2)*100,-35-18*(1-face));
                }
                RankReveal(elapsed);
                RevealRelicRoster(elapsed);
                _rankFade.alpha=Mathf.SmoothStep(0,1,(elapsed-.32f)/.20f);
                float unfold=Mathf.SmoothStep(0,1,(elapsed-.94f)/.25f);
                var panelSize=_previewPanel.sizeDelta;
                panelSize.y=256+240*unfold;
                // Reserve the second row of mobile controls, including the hand summary.
                if (!_desktop) _previewPanel.anchoredPosition=Vector2.up*(72*unfold);
                _previewPanel.sizeDelta=panelSize;
                _rankFade.transform.parent.localPosition=Vector3.up*(120*unfold);
                _rosterFade.alpha=Mathf.SmoothStep(0,1,(elapsed-1.09f)/.19f);
                _rosterFade.transform.localPosition=Vector3.down*(128+14*(1-_rosterFade.alpha));
                _summaryFade.alpha=_rosterFade.alpha;
                _summaryFade.blocksRaycasts=_rosterFade.alpha>=.95f;
                foreach (var p in _portraits)
                    p.Icon.sprite=p.Frames[IdleFrame(p.Key,elapsed,p.Frames.Length)];
            }
            else if (_announcement.gameObject.activeSelf)
            {
                _announcement.gameObject.SetActive(false);
                RestoreBattleAction();
            }
            for (int i=0;i<5;i++)
            {
                int n=-1;
                for(int j=0;j<_run.SummonCards.Count;j++)
                    if (_run.SummonCards[j]==_run.Cards[i]) n=j;
                if (n<0) continue;
                float f=Mathf.Clamp01((t-_arrivals[n].Delay)/.30f);
                _playedCards[i].anchoredPosition=_cardPositions[i]+Vector2.up*(10*Mathf.Sin(Mathf.PI*f));
            }
            if (_lastBeat+1<_arrivals.Count && t>=_arrivals[_lastBeat+1].Delay)
            {
                SummonAudio(_arrivals[++_lastBeat].Actor);
                while (_lastBeat+1<_arrivals.Count && t>=_arrivals[_lastBeat+1].Delay) _lastBeat++;
            }
            float ageOfStar=t-FeaturedAt;
            float hold=.53f+.027f*_run.Rank;
            float slide=Mathf.SmoothStep(0,1,(ageOfStar-hold)/.35f);
            foreach (var arrival in _arrivals)
            {
                var actor=arrival.Actor;
                bool featured=actor==_featured;
                float age=featured ? ageOfStar-hold+.02f : t-arrival.Delay;
                arrival.Seal.Sample(age/.36f);
                Opacity(arrival.Seal.View,Mathf.Clamp01(age*8)*Mathf.Clamp01((.68f-age)*3.8f));
                float body=featured ? (slide>=1 ? 1 : 0) : Mathf.SmoothStep(0,1,(age-.075f)/.265f);
                Opacity(actor.Figure,body);
                actor.HitArea.raycastTarget=body>=.92f;
                actor.Shadow.gameObject.SetActive(body>.45f);
                if (arrival.Spawn!=null && age>=0 && age<.62f)
                    actor.Figure.sprite=arrival.Spawn[Mathf.Min(arrival.Spawn.Length-1,(int)(age/.62f*arrival.Spawn.Length))];
                actor.TrackFade.alpha=Mathf.Clamp01((body-.65f)*3);
                if (body<1) actor.Figure.rectTransform.anchoredPosition+=Vector2.down*(18*(1-body));
            }
            if (_featured==null || !_hero.enabled) return;
            if (ageOfStar<=0)
            {
                _sealFade.alpha=_floorFade.alpha=0;
                Opacity(_hero,0);
                return;
            }
            float summon=Mathf.Clamp01(ageOfStar/(hold*.85f));
            if (_arrivalCrest)
            {
                float rise=Mathf.SmoothStep(0,1,ageOfStar/.32f);
                // The wolf and shorter casters have extra transparent rows above
                // their original poses. Keep the suit arc next to the silhouette.
                int padding=_featured.Unit.Key switch { "h8"=>47, "h9"=>13, "c8"=>19, "s8"=>14, _=>0 };
                float height=_ascension ? _featuredSize+44+20*(1-rise)-padding : _featuredSize-16+rise*28;
                _arrivalCrest.anchoredPosition=Vector2.up*height;
                _arrivalCrest.localScale=Vector3.one*(.72f+.28f*rise);
            }
            int pose=-1;
            Vector2 offset=Vector2.zero;
            if (_ascension)
            {
                offset=_ascension.Sample(ageOfStar,out pose)*(1-slide);
                // The portal opens the scene, then clears the stone before impact.
                float light=1-Mathf.SmoothStep(0,1,(ageOfStar-.12f)/.21f);
                Opacity(_heroSeal.View,.12f+.88f*light);
                Opacity(_spawn.View,.74f*light);
            }
            _heroSeal.Sample(ageOfStar/.35f);
            _spawn.Sample(summon);
            _spawn.View.enabled=summon<1;
            _sealFade.alpha=_floorFade.alpha=Mathf.Clamp01(ageOfStar*8)*(1-slide);
            for(int i=0;i<_sparks.Count;i++)
            {
                float f=Mathf.Repeat(i*.618f+ageOfStar*(1.35f+.17f*(i%4)),1);
                float x=(i%2==0 ? 1 : -1)*(.22f+.044f*(i%9)+f*.09f);
                _sparks[i].anchoredPosition=new Vector2(x*_featuredSize,6+f*_featuredSize);
                _sparks[i].localScale=Vector3.one*Mathf.Sin(f*Mathf.PI);
            }
            float side=Mathf.Lerp(_featuredSize,_featured.Root.sizeDelta.x,slide);
            var foot=Vector2.Lerp(_source,_featured.Point,slide);
            _hero.rectTransform.anchoredPosition=CanvasPoint(foot)+offset+Vector2.up*(side/2+25*Mathf.Sin(slide*Mathf.PI));
            _hero.rectTransform.sizeDelta=Vector2.one*side;
            _hero.sprite=pose>=0 ? _featured.Frames[pose]
                : _featured.Idle[IdleFrame(_featured.Unit.Key,_fxTime+_featured.Unit.Id*.347f,_featured.Idle.Length)];
            Opacity(_hero,Mathf.SmoothStep(0,1,(ageOfStar-.04f)/(_ascension ? .21f : .28f)));
            if (slide>=1)
            {
                _hero.enabled=false;
                _stageSeal.gameObject.SetActive(false);
                _featured.Figure.enabled=true;
                _featured.Track.gameObject.SetActive(true);
            }
        }

        private void EndSummon()
        {
            if (!_announcement && _arrivals.Count==0) return;
            RestoreBattleAction();
            for (int i=0;i<5;i++)
                if (_playedCards[i]) _playedCards[i].anchoredPosition=_cardPositions[i];
            foreach (var a in _arrivals)
            {
                var actor=a.Actor;
                if (actor.Figure)
                {
                    actor.Figure.enabled=true;
                    Opacity(actor.Figure,1);
                }
                if (actor.TrackFade) actor.TrackFade.alpha=1;
                if (actor.Track) actor.Track.gameObject.SetActive(true);
                if (actor.Shadow) actor.Shadow.gameObject.SetActive(true);
                if (actor.HitArea) actor.HitArea.raycastTarget=true;
            }
            foreach(var pulse in _pulses)
                if(pulse.Start>_fxTime) pulse.Start=_fxTime;
            if (_summaryFade)
            {
                _summaryFade.alpha=1;
                _summaryFade.blocksRaycasts=true;
            }
            _portraits.Clear();
            _featured=null;
            _arrivalCrest=null;
            _ascension=null;
            _announcement=null;
            _relicRoster=null;
            _burst=null;
            _leftFlame=_rightFlame=default;
            _arrivals.Clear();
            _sparks.Clear();
            Clear(_conjureFloor);
            Clear(_summonStage);
            Clear(_summonFx);
        }
    }
}
