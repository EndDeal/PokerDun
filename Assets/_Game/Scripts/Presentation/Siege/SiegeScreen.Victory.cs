using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private RectTransform _kingFinish, _kingPlaque;
        private SiegeVictoryArt _fracture;
        private Image _kingEcho, _attackerEcho;
        private Vector2 _kingAnchor, _attackerAnchor;
        private CanvasGroup _kingFade;
        private float _kingAt;
        private int _lastKingWave, _lastKingAttackerId;
        private SiegePotion _lastKingPotion;
        private string _lastKingStrike;

        // Fallen fires synchronously while the attacker and victim are still identifiable.
        // Do not infer the killer from damage rankings, a nearby figure or a later HP sample.
        private void ShowKingFinish(SiegeCue cue)
        {
            ClearKingFinish();
            _lastKingWave=_run.Wave;
            bool potion=cue.ActorId==cue.TargetId;
            _lastKingAttackerId=potion ? -1 : cue.ActorId;
            _actorById.TryGetValue(cue.ActorId,out var attacker);
            _actorById.TryGetValue(cue.TargetId,out var victim);
            var killer=potion ? null : attacker?.Unit;
            if (!potion && killer==null)
                for (int i=0;i<_run.Units.Count;i++)
                    if (_run.Units[i].Id==cue.ActorId) { killer=_run.Units[i]; break; }
            _lastKingStrike=potion ? (_lastKingPotion==SiegePotion.None ? "물약" : PotionName(_lastKingPotion)) :
                killer!=null ? UnitName(killer.Key) : "아군";
            string key=EnemyEntry("king",_lastKingWave);
            string tint=_lastKingWave switch { 30=>"#84E9FF", 40=>"#CFABFF", 50=>"#FFB54B", _=>"#FFDA81" };
            _kingAt=_fxTime;
            _kingFinish=Node(_effects,"KingFinish",800,450,1600,900);
            _kingFade=_kingFinish.gameObject.AddComponent<CanvasGroup>();
            _kingFade.blocksRaycasts=false;
            _kingFade.interactable=false;
            var at=victim!=null ? SkillPoint(victim) : PreparationPoint(cue.TargetX,cue.TargetY)-Vector2.up*46;
            var from=potion ? at+new Vector2(-70,-88) :
                attacker!=null ? SkillPoint(attacker) : PreparationPoint(cue.X,cue.Y)-Vector2.up*32;
            _kingAnchor=CanvasPoint(at);
            _attackerAnchor=CanvasPoint(from);
            float size=victim!=null ? victim.Root.sizeDelta.x*victim.Figure.rectTransform.localScale.x : 116;
            Halo(_kingFinish,at.x,at.y,310,248,tint+"A0");
            _kingEcho=Pic(_kingFinish,null,at.x,at.y,size,size).GetComponent<Image>();
            _kingEcho.sprite=victim!=null ? victim.Figure.sprite : Strip("Units/"+key)[0];
            _kingEcho.name="FallenKing";
            if (potion && _lastKingPotion!=SiegePotion.None)
                _attackerEcho=Bottle(_kingFinish,_lastKingPotion,from.x,from.y,54);
            else if (!potion && attacker!=null)
            {
                float side=attacker.Root.sizeDelta.x*attacker.Figure.rectTransform.localScale.x;
                _attackerEcho=Pic(_kingFinish,null,from.x,from.y,side,side).GetComponent<Image>();
                _attackerEcho.sprite=StrikePose(attacker);
            }
            if (_attackerEcho) _attackerEcho.name="LastAttacker";
            _fracture=Node(_kingFinish,"BrokenCrown",800,450,1600,900).gameObject.AddComponent<SiegeVictoryArt>();
            _fracture.BreakCrown(_lastKingWave,_attackerAnchor,_kingAnchor,Ink(tint));
            if (_majorCue)
            {
                _majorCue.gameObject.SetActive(false);
                Destroy(_majorCue.gameObject);
            }
            _enemyCaster=null;
            // A tall rear rank or the potion itself can reach the title. Use the free
            // corner below the relic notices in those cases, just as for a packed army.
            bool low=_denseFight || at.y<382 && Mathf.Abs(at.x-800)<338 ||
                from.y<294 && Mathf.Abs(from.x-800)<285;
            if (!low)
                foreach (var unit in _actors)
                    if (unit.Unit.Hp>0 && Mathf.Abs(unit.Point.x-800)<278 &&
                        unit.Point.y-VisibleHeight(unit)<260) { low=true; break; }
            _kingPlaque=Pic(_kingFinish,null,low ? 268 : 800,low ? 820 : 203,438,92,"#170F26F4");
            _kingPlaque.name="KingFinishName";
            Pic(_kingPlaque,null,219,2,416,4,tint);
            Pic(_kingPlaque,null,219,90,416,3,tint);
            for (int side=-1;side<=1;side+=2)
            {
                float edge=219+side*207;
                Pic(_kingPlaque,null,edge,46,3,66,tint+"99");
                Pic(_kingPlaque,null,edge,46,11,11,tint).localRotation=Quaternion.Euler(0,0,45);
            }
            Label(_kingPlaque,UnitName(key)+" 격파",219,26,416,45,32,tint,true);
            Label(_kingPlaque,"마지막 일격   "+_lastKingStrike,219,65,414,40,24).name="LastStrike";
            _majorCue=_kingPlaque;
            ReserveMajorCue();
            HoldKingNotices();
            AdvanceKingFinish();
        }

        private void AdvanceKingFinish()
        {
            float age=_fxTime-_kingAt;
            if (_run.Phase!="battle" || age>=1.12f || !_kingFinish.gameObject.activeSelf)
            {
                ClearKingFinish();
                return;
            }
            // Ease only the afterimages. The game clock and the real units keep moving at 1–4x.
            float release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.105f,.54f,age));
            _kingEcho.rectTransform.anchoredPosition=_kingAnchor+new Vector2(43,24)*release;
            _kingEcho.rectTransform.localRotation=Quaternion.Euler(0,0,-29*release);
            _kingEcho.color=new Color(1,.91f-.39f*release,.79f-.35f*release,1-release);
            if (_attackerEcho)
            {
                float t=Mathf.Clamp01(age/.32f);
                _attackerEcho.rectTransform.anchoredPosition=_attackerAnchor+
                    (_kingAnchor-_attackerAnchor).normalized*(17*t*t);
                Opacity(_attackerEcho,1-t*t);
            }
            _fracture.Sample(Mathf.Clamp01(age/.76f));
            _kingFade.alpha=Mathf.Clamp01((1.12f-age)*5);
        }

        private void ClearKingFinish()
        {
            ResumeKingNotices();
            if (_majorCue==_kingPlaque) _majorCue=null;
            if (_kingFinish)
            {
                _kingFinish.gameObject.SetActive(false);
                Destroy(_kingFinish.gameObject);
            }
            _kingFinish=_kingPlaque=null;
            _attackerEcho=_kingEcho=null;
        }

        private struct ParadeMember
        {
            public Image Body;
            public Sprite[] Idle;
            public Sprite Salute;
            public Vector2 Home;
            public float Delay, Jump;
        }

        private SiegeRun _paradeRun;
        private RectTransform _parade, _paradeSky;
        private ParadeMember[] _marchers;
        private Flipbook _victoryGate;
        private SiegeVictoryArt _fireworks;
        private float _paradeAge;
        private const float ParadeDuration=4.2f;

        // Only called after the win, progression and first unlock/result page have settled.
        // Repainting a result, inspecting history or returning from share never triggers a replay.
        private bool BeginVictoryParade()
        {
            if (_run==null || _run==_paradeRun || _run.Phase!="won" || _run.Wave!=50 ||
                Practice || _screenRecovery || _historyFailed || _run.Survivors==0) return false;
            _paradeRun=_run;
            _paradeAge=0;
            try
            {
                _parade=Layer("VictoryParade");
                _paradeSky=Pic(_parade,"Title",800,450,1600,900,"#E9DAFF");
                _paradeSky.GetComponent<Image>().raycastTarget=true;
                _victoryGate=ClipAt(_parade,"Gate",800,307,220);
                Halo(_parade,800,331,335,280,"#FF853591");
                var court=Node(_parade,"VictorySteps",800,450,1600,900).gameObject.AddComponent<SiegeVictoryArt>();
                court.Steps();
                BuildRanks();
                _fireworks=Node(_parade,"VictoryFireworks",800,450,1600,900).gameObject.AddComponent<SiegeVictoryArt>();
                _fireworks.Celebrate();
                Label(_parade,"50라운드   ·   "+DifficultyName(_run.Difficulty),800,52,700,54,32,"#FFE9B7",true);
                Label(_parade,"마왕성을 지켰다!",800,132,920,112,76,"#180F23",true);
                var title=Label(_parade,"마왕성을 지켰다!",800,124,920,112,76,White,true);
                title.name="VictoryTitle";
                title.enableVertexGradient=true;
                title.colorGradient=new VertexGradient(Ink("#FFFFE6"),Ink("#FFFFE6"),Ink("#FFB858"),Ink("#FFB858"));
                var plaque=Node(_parade,"VictoryCount",800,823,430,66);
                plaque.gameObject.AddComponent<SiegeCombatTrim>().Plaque(Ink("#FFCE70"));
                Label(plaque,$"생존 아군  {_marchers.Length}마리",215,32,377,50,32,"#C5FFDD",true);
                if (_lastKingWave==50 && _lastKingStrike!=null)
                    Label(_parade,"마지막 일격   "+_lastKingStrike,278,824,515,54,27,"#FFE6AD");
                var skip=ButtonAt(_parade,"건너뛰기",1418,818,272,92,CloseVictoryParade);
                skip.GetComponent<SiegeButton>().EarliestPress=0;
                PoseParade();
                _modal.gameObject.SetActive(false);
                return true;
            }
            catch (System.Exception error)
            {
                CloseVictoryParade();
                Debug.LogWarning("[Siege] Victory art unavailable "+error.Message,this);
                return false;
            }
        }

        private void BuildRanks()
        {
            int count=_run.Survivors;
            _marchers=new ParadeMember[count];
            // Sort a private display list once. Keep both combat order and the saved
            // roster untouched. A potion or fallen finisher gets no stand-in.
            var order=new (Actor Actor,float Size)[count];
            int occupied=0;
            foreach (var actor in _actors)
            {
                var unit=actor.Unit;
                if (!unit.Ally || unit.Hp<=0) continue;
                order[occupied++]=(actor,FrameSize(unit.Key)*FigureScale(unit));
            }
            int finisher=_lastKingWave==50 ? _lastKingAttackerId : -1;
            System.Array.Sort(order,(a,b)=>
            {
                int idA=a.Actor.Unit.Id, idB=b.Actor.Unit.Id;
                if (idA==idB) return 0;
                if (idA==finisher) return 1;
                if (idB==finisher) return -1;
                int size=b.Size.CompareTo(a.Size);
                return size!=0 ? size : idA.CompareTo(idB);
            });
            bool headliner=order[count-1].Actor.Unit.Id==finisher;
            int rows=count<=8 ? 1 : count<=22 ? 2 : count<=44 ? 3 : count<=72 ? 4 : Mathf.CeilToInt(count/20f);
            int columns=(count+rows-1)/rows;
            float pitch=Mathf.Min(150,1360f/columns);
            float depth=rows==1 ? 0 : Mathf.Min(124,308f/(rows-1));
            float front=627+(rows-1)*depth*.36f;
            float sizeFactor=Mathf.Min(1.92f,pitch/86f);
            float limit=rows==1 ? (count==1 ? 210 : pitch) : Mathf.Min(pitch,depth);
            var ranks=Node(_parade,"SurvivorRanks",800,450,1600,900);
            for (int i=0;i<count;i++)
            {
                var actor=order[i].Actor;
                var unit=actor.Unit;
                // Fill each row alternately from the wings inward. Reserve the middle
                // for the actual last attacker, even when the front row has even length.
                int row=i*rows/count;
                int first=(row*count+rows-1)/rows;
                int n=((row+1)*count+rows-1)/rows-first;
                int seat=i-first;
                float column=((n-1)*.5f-seat/2)*(seat%2==0 ? -1 : 1);
                bool lead=headliner && i==count-1;
                if (headliner && row==rows-1 && n%2==0) column-=.5f;
                float x=Mathf.Round(800+column*pitch);
                float y=Mathf.Round(front-(rows-1-row)*depth-Mathf.Abs(column)*2.8f+(lead ? 14 : 0));
                float size=Mathf.Min(limit,order[i].Size*sizeFactor);
                if (lead) size=Mathf.Min(limit*1.08f,size*1.16f);
                var shade=Pic(ranks,null,x,y,pitch*.61f,14,"#110A23A8").GetComponent<Image>();
                shade.sprite=Footprint();
                var body=Pic(ranks,null,x,y,size,size).GetComponent<Image>();
                body.name="Marcher"+unit.Id;
                var rect=body.rectTransform;
                rect.pivot=new Vector2(.5f,0);
                if (column>0) rect.localScale=new Vector3(-1,1,1);
                _marchers[i]=new ParadeMember
                {
                    Body=body, Idle=actor.Idle, Salute=StrikePose(actor), Home=CanvasPoint(new Vector2(x,y)),
                    Jump=Mathf.Min(31,limit*.22f), Delay=.045f*row+Mathf.Abs(column)*.036f
                };
            }
        }

        private bool AdvanceVictoryParade()
        {
            if (!_parade) return false;
            var keys=Keyboard.current;
            _paradeAge+=Time.unscaledDeltaTime;
            if (_run!=_paradeRun || _paradeAge>=ParadeDuration ||
                keys!=null && (keys.escapeKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame ||
                    keys.spaceKey.wasPressedThisFrame))
                CloseVictoryParade();
            else PoseParade();
            return true;
        }

        private void PoseParade()
        {
            float t=_paradeAge;
            float cover=Mathf.Max(_overlaySize.x/1600,_overlaySize.y/900);
            _paradeSky.anchoredPosition=_overlayCenter;
            _paradeSky.localScale=Vector3.one*cover;
            _victoryGate.Loop(t*1.15f);
            _fireworks.Sample(t);
            for (int i=0;i<_marchers.Length;i++)
            {
                ref var member=ref _marchers[i];
                float time=t-member.Delay;
                float beat=Mathf.Clamp01((time-.23f)/.51f);
                if (time>1.98f) beat=Mathf.Clamp01((time-1.98f)/.51f);
                float lift=4*beat*(1-beat);
                var pose=lift>.52f ? member.Salute :
                    member.Idle[(int)(t*6+i*.63f)%member.Idle.Length];
                if (member.Body.sprite!=pose) member.Body.sprite=pose;
                var at=member.Home+Vector2.up*Mathf.Round(member.Jump*lift);
                var body=member.Body.rectTransform;
                if (body.anchoredPosition!=at) body.anchoredPosition=at;
            }
        }

        private void CloseVictoryParade()
        {
            if (!_parade) return;
            _parade.gameObject.SetActive(false);
            Destroy(_parade.gameObject);
            _parade=_paradeSky=null;
            _marchers=null;
            _fireworks=null;
            _victoryGate=default;
            _modal.gameObject.SetActive(true);
        }
    }
}
