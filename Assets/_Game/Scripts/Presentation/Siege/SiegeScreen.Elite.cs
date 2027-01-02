using PokerDungeon.Application.Siege;
using TMPro;
using System.Linq;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private const float EliteDuration=.75f;
        private RectTransform _eliteWarning, _eliteStrike, _eliteNotice, _eliteImpact;
        private TextMeshProUGUI _eliteRisk, _eliteResult, _eliteDamageHint;
        private bool? _eliteShielded;
        private int OpeningPattern => _run.VolleyActive || _run.VeteranPattern==30 ? _run.Wave : _run.ElitePattern;
        private SiegeVeteranZone _veteranPreview, _veteranImpact;
        private int _warningVariant, _warningPercent;
        private RectTransform _enemyStrikePlate, _dodgePlate;
        private TextMeshProUGUI _dodgedAttack;
        private bool _warningIsVolley;
        private RectTransform _shooterPointer;
        private CanvasGroup _eliteFade, _impactFade;
        private readonly SiegeEliteLane[] _eliteSlashes=new SiegeEliteLane[2];
        private int _eliteCount=-1, _elitePlayed;
        private float _eliteStart;
        private RectTransform _eliteSpeech;
        private TextMeshProUGUI _eliteTaunt;
        private CanvasGroup _speechFade;
        private int _speakingWave;
        private float _speechStart;
        private SiegeUnit _practiceAlly;
        private float _practiceBandY;
        private RectTransform _practiceWarning;
        private SiegeEliteLane _practiceLane;
        private TextMeshProUGUI _practiceDrop;

        private bool InPracticeBand(float y) => Mathf.Abs(y-_practiceBandY)<=SiegeRun.EliteHalfWidth;

        // This lesson reuses the projected floor only. It never arms the king or
        // changes the run's formation, damage, timing or ability to begin battle.
        private void ShowPracticeBand(bool formationChanged)
        {
            bool preparing=Practice && _run.Wave==1 && _run.Phase=="prepare";
            if (preparing && _practiceAlly==null)
            {
                // Remember the first deployment, even if the player drags before upgrading.
                foreach (var actor in _actors)
                {
                    if (!actor.Unit.Ally) continue;
                    _practiceAlly=actor.Unit;
                    _practiceBandY=actor.Unit.Y;
                    break;
                }
            }
            bool show=preparing && _practiced && _practiceAlly!=null && !_guide && !_settings && !ShowingHand;
            if (!show)
            {
                if (_practiceWarning && _practiceWarning.gameObject.activeSelf) _practiceWarning.gameObject.SetActive(false);
                return;
            }
            if (!_practiceWarning)
            {
                _practiceWarning=Layer("PracticeWarning");
                _practiceWarning.SetSiblingIndex(_field.GetSiblingIndex());
                _practiceLane=Node(_practiceWarning,"PracticeLane",800,450,1600,900)
                    .gameObject.AddComponent<SiegeEliteLane>();
                _practiceLane.raycastTarget=false;
                var plate=Pic(_practiceWarning,null,1210,162,342,53,"#160F24F5");
                plate.name="PracticeDrop";
                _practiceDrop=Label(plate,"",171,26,320,46,25);
                formationChanged=true;
            }
            if (formationChanged || !_practiceWarning.gameObject.activeSelf)
            {
                const float radius=(float)SiegeRun.EliteHalfWidth;
                float top=_practiceBandY-radius, bottom=_practiceBandY+radius;
                _practiceLane.Configure(PreparationPoint(240,top),PreparationPoint(44,top),
                    PreparationPoint(44,bottom),PreparationPoint(240,bottom),0);
                _practiceWarning.gameObject.SetActive(true);
            }
            var hint=_practiceDrop.transform.parent.gameObject;
            if (hint.activeSelf!=DraggingArmy) hint.SetActive(DraggingArmy);
        }

        private bool PreviewPracticeDrop(bool valid,float y)
        {
            bool danger=valid && InPracticeBand(y);
            if (_coachLine) _coachLine.gameObject.SetActive(false);
            _practiceDrop.text=!valid ? "놓을 수 없는 자리" : danger ? "검기가 지나갈 자리" : "안전한 자리";
            _practiceDrop.color=!valid || danger ? new Color32(255,157,125,255) : new Color32(138,255,202,255);
            _practiceDrop.transform.parent.gameObject.SetActive(true);
            return danger;
        }

        // The king's head is visible only after the card table has cleared. Keep the
        // parchment below the warning and point the stepped tail at the crown.
        private void BuildEliteSpeech()
        {
            _eliteSpeech=Node(_eliteNotice,"EliteSpeech",0,0,326,66);
            _speechFade=_eliteSpeech.gameObject.AddComponent<CanvasGroup>();
            _speechFade.blocksRaycasts=false;
            const string ink="#241427", paper="#FFF0C2";
            var tail=Node(_eliteSpeech,"EliteSpeechTail",163,72,38,20);
            for (int i=0;i<4;i++)
            {
                float w=30-i*8;
                Pic(tail,null,19,i*5+2.5f,w,5,ink);
                if (i<3) Pic(tail,null,19,i*5+2.5f,w-8,5,paper);
            }
            Pic(_eliteSpeech,null,163,33,310,66,ink);
            Pic(_eliteSpeech,null,163,33,326,50,ink);
            Pic(_eliteSpeech,null,163,33,316,41,paper);
            Pic(_eliteSpeech,null,163,33,302,56,"#DFAB6F");
            Pic(_eliteSpeech,null,163,30,302,50,paper);
            Pic(_eliteSpeech,null,163,59,28,17,paper);
            _eliteTaunt=Label(_eliteSpeech,"",163,30,298,46,26,ink);
            _eliteTaunt.name="EliteTaunt";
        }

        private void EliteSpeech(int pattern,bool changed)
        {
            if (_run.VolleyActive)
            {
                if (_eliteSpeech && _eliteSpeech.gameObject.activeSelf) _eliteSpeech.gameObject.SetActive(false);
                if (!_shooterPointer)
                {
                    _shooterPointer=Node(_eliteNotice,"VolleyShooter",800,450,38,23);
                    for (int i=0;i<4;i++)
                        Pic(_shooterPointer,null,19,4+i*5,35-i*9,6,i==0 ? "#7E293C" : "#FFCA65");
                }
                if (_actorById.TryGetValue(_run.VolleyShooterId,out var archer))
                {
                    if (!_shooterPointer.gameObject.activeSelf) _shooterPointer.gameObject.SetActive(true);
                    _shooterPointer.anchoredPosition=CanvasPoint(archer.Point-Vector2.up*
                        (VisibleHeight(archer)+18+3*Mathf.Sin(_fxTime*5)));
                }
                return;
            }
            if (_shooterPointer && _shooterPointer.gameObject.activeSelf) _shooterPointer.gameObject.SetActive(false);
            if (!_eliteSpeech) BuildEliteSpeech();
            bool first=_speakingWave!=pattern;
            if (first)
            {
                _speakingWave=pattern;
                _speechStart=_fxTime;
                _eliteTaunt.text=_run.VeteranPattern switch
                {
                    20=>"검기를 펼쳐 주마!",
                    30=>"뒤를 조심해라!",
                    40=>"벼락이 내리리라!",
                    _ when pattern==10=>"중앙을 가르겠다!",
                    _ when pattern==20=>"양 날개를 베어 주마!",
                    _=>"십자로 베어 주마!"
                };
            }
            if (first || changed)
            {
                foreach (var actor in _actors)
                {
                    if (actor.Unit.Key!="king") continue;
                    // Keep a gap above the tallest pose, below the warning strip (bottom 196).
                    float y=Mathf.Clamp(actor.Point.y-VisibleHeight(actor)-62,238,248);
                    _eliteSpeech.anchoredPosition=new Vector2(actor.Point.x-800,450-y);
                    break;
                }
            }
            float elapsed=_fxTime-_speechStart;
            bool show=elapsed<4 && !DraggingArmy && _focus<0 && _getTip==null &&
                !(_tacticClip && _tacticClip.gameObject.activeSelf);
            if (_eliteSpeech.gameObject.activeSelf!=show) _eliteSpeech.gameObject.SetActive(show);
            if (show) _speechFade.alpha=Mathf.Clamp01((4-elapsed)*3);
        }

        // Use independent floor layers. Redrawing buttons or moving an actor must not
        // change the drawing order of the marks or restart an opening strike.
        private RectTransform EliteFloor(bool preview)
        {
            var floor=Layer(preview ? "EliteWarning" : "EliteStrike");
            floor.SetSiblingIndex(_field.GetSiblingIndex());
            for (int i=0;i<2;i++)
            {
                string key=preview ? "EliteLane" : "EliteSlash";
                var lane=Node(floor,key+i,800,450,1600,900).gameObject.AddComponent<SiegeEliteLane>();
                lane.raycastTarget=false;
                if (!preview) _eliteSlashes[i]=lane;
            }
            // Keep the left side free for potion hints and the right edge for invaders.
            float width=preview ? 872 : 528;
            // The lanes belong on the ground, but a tall actor must never cover the text.
            var notice=Layer(preview ? "EliteNotice" : "EliteImpact");
            notice.SetSiblingIndex(_field.GetSiblingIndex()+1);
            var plate=Pic(notice,null,preview ? 1032 : 870,170,width,52,"#160F24F5");
            Pic(plate,null,width*.5f,1,width,3,preview ? "#FF836D" : Gold);
            TeamTag(plate,width-51,27,false);
            if (preview)
            {
                _eliteNotice=notice;
                _eliteRisk=Label(plate,"",139,26,266,47,24,Gold);
                _eliteRisk.name="EliteRisk";
                Pic(plate,null,310,26,2,29,"#905F63");
                _eliteDamageHint=Label(plate,"",545,26,458,47,22);
                _eliteDamageHint.name="EliteDamageHint";
                CreateRiskControls();
                _eliteShielded=null;
            }
            else
            {
                _eliteImpact=notice;
                _enemyStrikePlate=plate;
                _impactFade=notice.gameObject.AddComponent<CanvasGroup>();
                _impactFade.blocksRaycasts=false;
                _eliteResult=Label(plate,"",218,26,422,46,26);
                _eliteResult.name="EliteStrikeResult";
                _eliteFade=floor.gameObject.AddComponent<CanvasGroup>();
                _eliteFade.blocksRaycasts=false;
            }
            return floor;
        }

        private static string OpeningName(int wave) => wave switch
        {
            20=>"부채꼴 검기", 30=>"후열 기습", 40=>"낙뢰", _=>"선제 검기"
        };

        // Keep the miss at the same height as the hostile cast. It grants no status effect.
        private void ShowDodgePlate(int pattern)
        {
            if (!_dodgePlate)
            {
                _dodgePlate=Pic(_eliteImpact,null,870,170,384,52,"#0D1B2AF5");
                _dodgePlate.name="OpeningDodge";
                Pic(_dodgePlate,null,192,1,376,3,"#77F4D0");
                Pic(_dodgePlate,null,192,51,376,2,"#39897F");
                for (int edge=0;edge<2;edge++)
                {
                    float x=edge==0 ? 5 : 379;
                    Pic(_dodgePlate,null,x,26,5,38,"#428D8B");
                    Pic(_dodgePlate,null,x,26,11,11,Gold).localEulerAngles=new Vector3(0,0,45);
                }
                _dodgedAttack=Label(_dodgePlate,"",98,26,160,46,23,"#CEF0EF");
                Pic(_dodgePlate,null,186,26,2,26,"#48777F");
                Label(_dodgePlate,"전원 회피!",279,26,176,46,30,"#8FFFD4");
            }
            _dodgedAttack.text=OpeningName(pattern);
            _dodgePlate.gameObject.SetActive(true);
        }

        private void RefreshEliteDamageHint()
        {
            // The persistent warning can outlive both an offer and the previous run.
            if (_warningIsVolley!=_run.VolleyActive || _warningVariant!=_run.VeteranPattern ||
                _warningPercent!=_run.OpeningHpPercent)
            {
                _warningIsVolley=_run.VolleyActive;
                _warningVariant=_run.VeteranPattern;
                _warningPercent=_run.OpeningHpPercent;
                _eliteCount=-1;
                _eliteShielded=null;
            }
            if (_warningIsVolley)
            {
                _eliteDamageHint.text="붉은 띠 밖으로 옮기세요";
                return;
            }
            if (_warningPercent>0)
            {
                bool reduced=_warningVariant!=30 && _run.Relics.Contains(59);
                if (_eliteShielded==reduced) return;
                _eliteShielded=reduced;
                double rate=_warningPercent*(reduced ? 1-_data.EliteStrikeReduction : 1);
                string cue=_warningVariant==30 ? $"{_data.LanceWindup:0.#}초 뒤" : reduced ? "검흔 방패 적용" : "전투 시작 시";
                _eliteDamageHint.text=$"{cue}   최대 체력의 {rate:0.#}% 피해";
                return;
            }
            if (_warningVariant==30)
            {
                _eliteDamageHint.text=$"시작 때 표적 고정    {_data.LanceWindup:0.#}초 뒤 공격 ({Percent(_data.LanceDamage)}%)";
                return;
            }
            bool shielded=_run.Relics.Contains(59);
            if (_eliteShielded==shielded) return;
            _eliteShielded=shielded;
            if (_warningVariant!=0)
            {
                string zone=_warningVariant==20 ? "부채꼴" : "원 세 곳";
                double damage=_data.EliteStrikeDamage*(shielded ? 1-_data.EliteStrikeReduction : 1);
                _eliteDamageHint.text=$"{zone} 밖으로 이동  {(shielded ? "방패 적용 " : "")}({damage*100:0.#}%)";
                return;
            }
            _eliteDamageHint.text=shielded
                ? $"검흔 방패 적용  (성왕 공격력의 {_data.EliteStrikeDamage * (1 - _data.EliteStrikeReduction) * 100:0.#}%)"
                : $"붉은 띠를 피하세요  (성왕 공격력의 {Percent(_data.EliteStrikeDamage)}%)";
        }

        private void EliteLanes(RectTransform floor,int state)
        {
            int pattern=OpeningPattern;
            bool shaped=_run.VeteranPattern is 20 or 40;
            var zone=state==0 ? _veteranPreview : _veteranImpact;
            if (shaped && !zone)
            {
                zone=Node(floor,"VeteranZone",800,450,1600,900).gameObject.AddComponent<SiegeVeteranZone>();
                zone.raycastTarget=false;
                if (state==0) _veteranPreview=zone;
                else _veteranImpact=zone;
            }
            if (zone) zone.gameObject.SetActive(shaped);
            if (shaped) zone.Configure(this,pattern,state);
            for (int i=0;i<2;i++)
            {
                var child=floor.GetChild(i);
                bool visible=!shaped && (i==0 || pattern is 20 or 40);
                child.gameObject.SetActive(visible);
                if (!visible) continue;
                bool vertical=pattern==40 && i==1;
                float axis=(float)(vertical ? SiegeRun.EliteFrontX : pattern!=20 ? SiegeRun.EliteCenterY :
                    i==0 ? SiegeRun.EliteUpperY : SiegeRun.EliteLowerY);
                float radius=(float)(pattern==30 ? _run.AmbushHalfWidth : SiegeRun.EliteHalfWidth);
                // The warning and the first strike share the exact same footprint.
                Vector2 Corner(float along,float across)
                {
                    float x=vertical ? axis+across : along;
                    float y=vertical ? along : axis+across;
                    return PreparationPoint(x,y);
                }
                float start=vertical ? 10 : _run.VolleyActive ? SiegeRun.VolleyFront : 240, end=vertical ? 126 : 44;
                if (pattern==30) { start=(float)SiegeRun.AmbushFront; end=(float)SiegeRun.AmbushBack; }
                child.GetComponent<SiegeEliteLane>().Configure(Corner(start,-radius),Corner(end,-radius),
                    Corner(end,radius),Corner(start,radius),state);
            }
        }

        private Material _riskRim;
        private bool _showRisk;
        private int _deployedRisk;

        private bool Threatened(SiegeUnit unit) => Practice
            ? InPracticeBand(unit.Y) : _run.ThreatensAlly(unit);

        private void ShowRiskOutlines(bool show,bool formationChanged)
        {
            if (show && !_riskRim)
                _riskRim=new Material(Resources.Load<Shader>("SiegeDangerRim"));
            if (show!=_showRisk || show && formationChanged)
            {
                _showRisk=show;
                _deployedRisk=0;
                foreach (var actor in _actors)
                {
                    var unit=actor.Unit;
                    if (!unit.Ally) continue;
                    bool exposed=show && unit.Hp>0 && Threatened(unit);
                    actor.Figure.material=exposed ? _riskRim : null;
                    if (exposed) _deployedRisk++;
                }
                if (show && !Practice) SetRiskCount(_deployedRisk);
            }
            // A single slow pulse follows the existing presentation clock. The
            // shader follows each sprite's animation without adding hit targets.
            if (show) _riskRim.SetFloat("_Pulse",.5f-.5f*Mathf.Cos(_fxTime*Mathf.PI));
        }

        private void PreviewRisk(Actor held,bool valid,bool exposed)
        {
            if (!_showRisk) return;
            bool original=Threatened(held.Unit);
            held.Figure.material=!valid && original ? _riskRim : null;
            _dragFigure.material=valid && exposed ? _riskRim : null;
            if (!Practice)
                SetRiskCount(valid ? _deployedRisk-(original ? 1 : 0)+(exposed ? 1 : 0) : _deployedRisk);
        }

        private void RestoreRisk()
        {
            _dragFigure.material=null;
            if (!_showRisk) return;
            if (_actorById.TryGetValue(_picked,out var actor))
                actor.Figure.material=Threatened(actor.Unit) ? _riskRim : null;
            if (!Practice) SetRiskCount(_deployedRisk);
        }

        private void SetRiskCount(int count)
        {
            if (_eliteCount==count) return;
            _eliteCount=count;
            _eliteRisk.color=Ink(count>0 ? "#FFAF91" : "#94FFD7");
            if (count==0 && _run.OpeningHpPercent>0)
            {
                _eliteRisk.text=OpeningName(OpeningPattern)+"   안전";
                return;
            }
            _eliteRisk.SetText(_run.VeteranPattern switch
            {
                20=>"부채꼴 검기   위험 {0}마리",
                30=>"후열 기습   표적 {0}마리",
                40=>"낙뢰   위험 {0}마리",
                _=>_run.VolleyActive ? "후열 사격   위험 {0}마리" : "선제 검기   위험 {0}마리"
            },count);
        }

        private void ResetEliteFloor()
        {
            if (_riskControls) _riskControls.gameObject.SetActive(false);
            if (_showRisk) ShowRiskOutlines(false,false);
            if (_practiceWarning) _practiceWarning.gameObject.SetActive(false);
            _practiceAlly=null;
            _eliteShielded=null;
            if (_eliteWarning) _eliteWarning.gameObject.SetActive(false);
            if (_eliteStrike) _eliteStrike.gameObject.SetActive(false);
            if (_eliteNotice) _eliteNotice.gameObject.SetActive(false);
            if (_eliteImpact) _eliteImpact.gameObject.SetActive(false);
            _elitePlayed=0;
            _speakingWave=0;
            _eliteCount=-1;
        }

        private void ShowEliteFloor(bool formationChanged)
        {
            if (Practice || _practiceWarning && _practiceWarning.gameObject.activeSelf)
                ShowPracticeBand(formationChanged);
            int pattern=OpeningPattern;
            bool prepare=pattern!=0 && _run.Phase=="prepare";
            bool preview=prepare && !_settings && !_guide && !ShowingHand;
            if (prepare && (formationChanged || !_eliteWarning))
            {
                if (!_eliteWarning) _eliteWarning=EliteFloor(true);
                RefreshEliteDamageHint();
                EliteLanes(_eliteWarning,0);
            }
            ShowRiskOutlines(preview || (_practiceWarning && _practiceWarning.gameObject.activeSelf),formationChanged);
            if (_eliteWarning && _eliteWarning.gameObject.activeSelf!=preview)
                _eliteWarning.gameObject.SetActive(preview);
            if (_eliteNotice && _eliteNotice.gameObject.activeSelf!=preview)
                _eliteNotice.gameObject.SetActive(preview);
            if (_riskControls && _riskControls.gameObject.activeSelf!=(preview && _deployedRisk>0))
                _riskControls.gameObject.SetActive(preview && _deployedRisk>0);
            if (preview) EliteSpeech(pattern,formationChanged);

            bool dodge=_run.OpeningMissed;
            int state=pattern!=0 && _run.Phase=="battle" && !_openingSeenOnResume
                ? (dodge ? SiegeEliteLane.Dodged : _run.VolleyActive ? _run.VolleyState : _run.EliteStrikeState) : 0;
            if (state==0) _elitePlayed=0;
            else if (_elitePlayed!=pattern)
            {
                _elitePlayed=pattern;
                _eliteStart=_fxTime;
                if (!_eliteStrike) _eliteStrike=EliteFloor(false);
                EliteLanes(_eliteStrike,state);
                _enemyStrikePlate.gameObject.SetActive(!dodge);
                if (_dodgePlate) _dodgePlate.gameObject.SetActive(dodge);
                if (dodge) ShowDodgePlate(pattern);
                else if (_run.VolleyActive)
                {
                    _eliteResult.text=state<0 ? "후열 사격   빙결로 무효" :
                        _run.VolleyHits==0 ? "후열 사격   회피 성공" : $"후열 사격   {_run.VolleyHits}마리 피격";
                    if (state>0 && _actorById.TryGetValue(_run.VolleyShooterId,out var shooter))
                        Flash("royalBolt",SkillPoint(shooter),PreparationPoint(SiegeRun.VolleyFront,
                            (float)SiegeRun.EliteCenterY),"#FFAB69",.24f);
                }
                else if (_run.VeteranPattern!=0)
                {
                    string attack=pattern==20 ? "부채꼴 검기" : "낙뢰";
                    _eliteResult.text=state<0 ? attack+"   빙결로 무효" : "성왕의 "+attack;
                }
                else _eliteResult.text=state<0 ? "선제 검기   빙결로 무효" : "성왕의 선제 검기";
                _eliteResult.color=Ink(state<0 ? "#96EEFF" : Gold);
            }
            if (!_eliteStrike) return;
            float age=(_fxTime-_eliteStart)/(dodge ? 1f : EliteDuration);
            bool visible=state!=0 && age<1 && !_guide && !_settings;
            if (_eliteStrike.gameObject.activeSelf!=visible) _eliteStrike.gameObject.SetActive(visible);
            if (_eliteImpact.gameObject.activeSelf!=visible) _eliteImpact.gameObject.SetActive(visible);
            if (!visible) return;
            _impactFade.alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,1,age));
            if (dodge)
            {
                float scale=age<.10f ? Mathf.SmoothStep(.86f,1.06f,age*10) :
                    Mathf.SmoothStep(1.06f,1,Mathf.InverseLerp(.10f,.24f,age));
                _dodgePlate.localScale=Vector3.one*scale;
                age=Mathf.Min(1,age/EliteDuration);
            }
            _eliteFade.alpha=dodge ? 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,1,age)) : _impactFade.alpha;
            if (_run.VeteranPattern is 20 or 40) { _veteranImpact.Advance(age); return; }
            for (int i=0;i<(pattern is 20 or 40 ? 2 : 1);i++)
                _eliteSlashes[i].Advance(age);
        }
    }
}
