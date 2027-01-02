using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        // Visual sizes normalized by each strip's mean opaque idle and walk height, at alpha >= 64.
        private static readonly float[] FrameSizes = { 76f, 74.97f, 77.58f, 92.44f, 76.8f, 79.06f, 90.88f, 123.73f, 83.56f, 112f, 56.47f, 59.81f, 67.12f, 89.87f, 65.16f, 59.38f, 84.95f, 115.2f, 92.6f, 112f, 72f, 77.33f, 74.11f, 90.35f, 76f, 83.69f, 86.46f, 97.14f, 86.94f, 98.71f, 67.05f, 71.62f, 69.82f, 86.2f, 70.27f, 69.49f, 98.85f, 115.2f, 93.22f, 102.88f, 54.4f, 72f, 49.65f, 110f, 47.12f, 62.37f, 47.12f };
        internal static float FrameSize(string key) => FrameSizes[key switch
        {
            "knight" => 40, "guard" => 41, "mage" => 42, "king" => 43,
            "raider" => 44, "bastion" => 45, "bomber" => 46,
            _ => Suits.IndexOf(key[0])*10+key[1]-'0'
        }];

        private sealed class Actor
        {
            public SiegeUnit Unit;
            public RectTransform Root, Track, Aura, Placement;
            public SiegeLifeBar Bar;
            public float HitUntil, HitStrength;
            public Vector2 Point, BarPoint, GroundPoint;
            public Image Figure, Shadow, HitArea;
            public CanvasGroup TrackFade;
            public Sprite[] Frames, Idle;
            public BodyMotion Motion;
            public int Health, PendingCritical;
            public float GuardUntil;
        }

        private readonly List<Actor> _actors = new();

        private int _lastUnitId;
        private bool _formationDirty;
        private readonly Dictionary<int,Actor> _actorById=new();
        private RectTransform _tracks;
        private float _sortAt;
        private Sprite _shadow;
        private readonly List<RectTransform> _floatingText = new(14);
        private bool _denseFight, _lanesReady;
        private bool _densePreparation;
        private SiegeUnit _inspectedAlly;
        private Vector2 _inspectionOrigin;
        private bool FastCrowd => _denseFight && _speed>=4;
        // One 32-bit vertical mask per 32 px column, built lazily only on crowded hit frames.
        private readonly uint[] _occupiedLanes=new uint[50];

        private static uint LaneMask(float top,float bottom)
        {
            int first=Mathf.Clamp(Mathf.FloorToInt(top/32),0,31);
            int last=Mathf.Clamp(Mathf.FloorToInt(bottom/32),0,31);
            return (uint.MaxValue<<first) & (uint.MaxValue>>(31-last));
        }

        private bool AcrossFighters(float x,float y,float width,bool critical)
        {
            if (!_lanesReady)
            {
                System.Array.Clear(_occupiedLanes,0,_occupiedLanes.Length);
                foreach (var a in _actors)
                {
                    if (a.Unit.Hp<=0) continue;
                    float barY=450-a.BarPoint.y;
                    bool selected=a==_battleTarget;
                    bool heal=a.Bar.Healing(_fxTime) || a.Unit.Hp>a.Health;
                    float radius=selected ? a.Root.sizeDelta.x*.5f+10 : 30;
                    uint body=LaneMask(a.Point.y-VisibleHeight(a)-(selected ? 22 : 0),a.Point.y+10);
                    if (ShowTrack(a)) body|=LaneMask(barY-(heal ? 12 : 4),barY+(heal ? 12 : 4));
                    int left=Mathf.Clamp((int)((a.Point.x-(heal ? Mathf.Max(45,radius) : radius))/32),0,49);
                    int right=Mathf.Clamp((int)((a.Point.x+radius)/32),0,49);
                    for (int i=left;i<=right;i++) _occupiedLanes[i]|=body;
                }
                _lanesReady=true;
            }
            uint path=LaneMask(y-(critical ? 94 : 72),y+(critical ? 42 : 31));
            int start=Mathf.Clamp((int)((x-width*.59f-8)/32),0,49);
            int end=Mathf.Clamp((int)((x+width*.59f+8)/32),0,49);
            for(int i=start;i<=end;i++)
                if ((_occupiedLanes[i]&path)!=0) return true;
            return false;
        }

        // Reserve the path up to the label's peak (41 or 52 units), including its scale pulse.
        private static bool CrossesSkillLabel(Vector2 gap,float width,bool critical) =>
            Mathf.Abs(gap.x)<212+width*.59f && gap.y<110 && gap.y>-(critical ? 145 : 120);

        private bool TextWouldOverlap(float x,float y,float width,bool priority=false) =>
            BlockedLabel(x,y,width,priority,null);

        private bool BlockedLabel(float x,float y,float width,bool priority,RectTransform replaced)
        {
            var at=new Vector2(x-800,450-y);
            if (CrossesEnemyCast(at,width,priority)) return true;
            if (_kingFinish && _fxTime-_kingAt<.67f)
            {
                var gap=at-_kingAnchor;
                if (Mathf.Abs(gap.x)<127+width*.59f && gap.y>-178 && gap.y<134) return true;
            }
            foreach (var entry in _pendingRelics)
            {
                if (entry.Cue.RelicId!=9) continue;
                var gap=at-CanvasPoint(entry.Point==Vector2.zero ? new Vector2(966,460) : entry.Point);
                if (Mathf.Abs(gap.x)<58+width/2 && gap.y>-46 && gap.y<220) return true;
            }
            foreach (var pulse in _pulses)
            {
                if (pulse.Id!=9 || !pulse.Crown || !pulse.Crown.enabled) continue;
                var gap=at-CanvasPoint(pulse.Source);
                if (Mathf.Abs(gap.x)<58+width/2 && gap.y>-46 && gap.y<220) return true;
            }
            if (_majorCue)
            {
                Vector2 gap=at-_majorCue.anchoredPosition;
                if (CrossesSkillLabel(gap,width,priority)) return true;
            }
            for(int i=_floatingText.Count-1;i>=0;i--)
            {
                var other=_floatingText[i];
                if (!other) { _floatingText.RemoveAt(i); continue; }
                if (other==replaced) continue;
                var gap=other.anchoredPosition-at;
                // At the opening pulse a critical is 118% wide, including its gold
                // glints. Keep the plus sign of a simultaneous heal visibly separate.
                float clearance=(width+other.sizeDelta.x)*(_denseFight ? .59f : .5f)+(_denseFight ? 14 : 10);
                if (Mathf.Abs(gap.x)<clearance && Mathf.Abs(gap.y)<(_denseFight ? 84 : 59))
                    return true;
            }
            return _floatingText.Count-(replaced ? 1 : 0)>=(priority ? 14 : 10);
        }

        // Damage uses two fixed styles. Each pool grows only to its concurrent high-water mark.
        private sealed class DamageLabel
        {
            public TMPro.TextMeshProUGUI Text;
            public CanvasGroup Fade;
            public SiegeCombatTrim Glints;
            public bool Critical, Healing;
            public int UnitId;
            public float Start, Drift, Duration;
            public Vector2 Origin;

            // Shape the Galmuri quads once when the number changes, not every frame.
            public static void Stamp(TMPro.TMP_TextInfo info)
            {
                for (int i=0;i<info.characterCount;i++)
                {
                    var ch=info.characterInfo[i];
                    if (!ch.isVisible) continue;
                    var vertices=info.meshInfo[ch.materialReferenceIndex].vertices;
                    for (int j=ch.vertexIndex;j<ch.vertexIndex+4;j++)
                    {
                        ref var v=ref vertices[j];
                        v.x+=v.y*.14f;
                    }
                }
            }
        }

        private readonly Stack<DamageLabel> _ordinaryPool=new(10), _criticalPool=new(14);
        private readonly List<DamageLabel> _numbers=new(14);
        private RectTransform _spareNumbers;
        private Material _damageInk, _criticalInk;
        private SiegeHitSparks _hitSparks;

        private void ReleaseDamageInk()
        {
            if (_damageInk) Destroy(_damageInk);
            if (_criticalInk) Destroy(_criticalInk);
        }

        // All pooled labels use one of two atlas-compatible inks. Leave the shared
        // Galmuri font (including the menu and HUD) untouched.
        private Material DamageInk(bool critical)
        {
            var ink=critical ? _criticalInk : _damageInk;
            if (ink) return ink;
            ink=new Material(_font.material) { name=critical ? "Galmuri Critical" : "Galmuri Damage" };
            ink.SetFloat(TMPro.ShaderUtilities.ID_FaceDilate,critical ? .19f : .15f);
            ink.SetFloat(TMPro.ShaderUtilities.ID_OutlineWidth,critical ? .55f : .5f);
            ink.SetColor(TMPro.ShaderUtilities.ID_OutlineColor,Ink(critical ? "#5F1729" : "#140B22"));
            ink.EnableKeyword(TMPro.ShaderUtilities.Keyword_Underlay);
            ink.SetColor(TMPro.ShaderUtilities.ID_UnderlayColor,Ink("#12091C"));
            ink.SetFloat(TMPro.ShaderUtilities.ID_UnderlayOffsetX,.26f);
            ink.SetFloat(TMPro.ShaderUtilities.ID_UnderlayOffsetY,-.95f);
            ink.SetFloat(TMPro.ShaderUtilities.ID_UnderlayDilate,.54f);
            if (critical) _criticalInk=ink;
            else _damageInk=ink;
            return ink;
        }

        private DamageLabel TakeNumber(bool critical)
        {
            var pool=critical ? _criticalPool : _ordinaryPool;
            if (pool.Count>0)
            {
                var slot=pool.Pop();
                slot.Text.rectTransform.SetParent(_effects,false);
                return slot;
            }
            var text=Label(_effects,"",0,0,critical ? 150 : 86,critical ? 65 : 51,
                critical ? (_desktop ? 40 : 42) : (_desktop ? 29 : 31),White,true);
            text.name=critical ? "CriticalDamage" : "Damage";
            text.fontStyle=TMPro.FontStyles.Bold;
            text.characterSpacing=critical ? 2.5f : 2f;
            text.enableAutoSizing=false;
            text.color=Color.white;
            text.fontSharedMaterial=DamageInk(critical);
            text.enableVertexGradient=true;
            text.extraPadding=true;
            var fade=text.gameObject.AddComponent<CanvasGroup>();
            fade.blocksRaycasts=false;
            var number=new DamageLabel { Text=text, Critical=critical, Fade=fade };
            if (critical)
            {
                var trim=Node(text.rectTransform,"Glints",75,32.5f,170,64);
                number.Glints=trim.gameObject.AddComponent<SiegeCombatTrim>();
                number.Glints.raycastTarget=false;
                text.OnPreRenderText+=DamageLabel.Stamp;
            }
            return number;
        }

        private void RetireNumber(int index)
        {
            var number=_numbers[index];
            _numbers.RemoveAt(index);
            _floatingText.Remove(number.Text.rectTransform);
            if (!_spareNumbers)
            {
                _spareNumbers=Layer("UnusedNumbers");
                _spareNumbers.gameObject.SetActive(false);
            }
            number.Text.gameObject.SetActive(false);
            number.Text.rectTransform.SetParent(_spareNumbers,false);
            (number.Critical ? _criticalPool : _ordinaryPool).Push(number);
        }

        private void RetireFloat(int index)
        {
            var view=_floatingText[index];
            for(int n=_numbers.Count-1;n>=0;n--)
                if (_numbers[n].Text.rectTransform==view) { RetireNumber(n); return; }
            _floatingText.RemoveAt(index);
            if (view) Destroy(view.gameObject);
        }

        private void ClearEffects()
        {
            ClearKingFinish();
            _enemyCaster=null;
            _majorCue=_signatureBadge=null;
            _shownBolt=_shownBomb=false;
            _boltCast=_bombCast=null;
            if (_hitSparks) _hitSparks.ClearHits();
            for(int i=_numbers.Count-1;i>=0;i--) RetireNumber(i);
            _floatingText.Clear();
            Clear(_effects);
        }

        private void AdvanceNumbers()
        {
            float now=Time.unscaledTime;
            for(int i=_numbers.Count-1;i>=0;i--)
            {
                var number=_numbers[i];
                float t=(now-number.Start)/number.Duration;
                if (t>=1) { RetireNumber(i); continue; }
                PoseNumber(number,t);
                // An inspection can start (or move) after this number was placed.
                if (!_denseFight || _battleTarget==null) continue;
                var rect=number.Text.rectTransform;
                var gap=rect.anchoredPosition-CanvasPoint(_battleTarget.Point);
                if (Mathf.Abs(gap.x)>rect.sizeDelta.x*.59f+_battleTarget.Root.sizeDelta.x*.5f+10) continue;
                float half=number.Critical ? 42 : 31;
                if (gap.y>=-half-10 && gap.y<=VisibleHeight(_battleTarget)+22+half ||
                    Mathf.Abs(rect.anchoredPosition.y-_battleTarget.BarPoint.y)<half+6) RetireNumber(i);
            }
        }

        private static void PoseNumber(DamageLabel number,float t)
        {
            var rect=number.Text.rectTransform;
            bool critical=number.Critical;
            // Fast impact, readable apex, then a short dissolve. Keep within the reserved lane.
            float rise=1-(1-t)*(1-t);
            float pulse=Mathf.Max(0,1-t*3.6f);
            float land=Mathf.Max(0,1-Mathf.Abs(t-.26f)*8);
            float pop=(critical ? .18f : .11f)*pulse*pulse;
            float end=Mathf.Clamp01((t-.78f)/.22f);
            number.Fade.alpha=1-end*end;
            rect.anchoredPosition=number.Origin+new Vector2(Mathf.Round(number.Drift*rise),
                Mathf.Round(rise*(critical ? 52 : 41)));
            rect.localScale=new Vector3(1+pop+.025f*land,1+pop*1.42f-.055f*land,1);
            if (critical) number.Glints.SetPhase(t);
        }

        // Reserve space for a heal and a critical even during a single, party-wide tick.
        // The inspected fighter can take the oldest ordinary slot if necessary.
        private bool CrowdSlot(SiegeUnit unit,bool critical,bool heal,out int replace)
        {
            replace=-1;
            bool selected=_battleTarget?.Unit==unit;
            int cap=FastCrowd ? 5 : 6;
            if (!selected && !critical && !heal && _numbers.Count>=(FastCrowd ? 2 : 4)) return false;
            int similar=0;
            for (int i=0;i<_numbers.Count;i++)
            {
                var n=_numbers[i];
                if (n.Critical==critical && n.Healing==heal)
                {
                    if (n.UnitId==unit.Id) return false;
                    similar++;
                }
                if (replace<0 && !n.Critical && !n.Healing && n.UnitId!=_battleTarget?.Unit.Id) replace=i;
            }
            if (!selected && similar>=2 && (critical || heal)) return false;
            if (_numbers.Count<cap) replace=-1;
            return _numbers.Count<cap || replace>=0;
        }

        private void DamageNumber(SiegeUnit unit,float x,float y,int diff,bool critical=false)
        {
            int replace=-1;
            if (_denseFight && !CrowdSlot(unit,critical,diff>0,out replace)) return;
            var replaced=replace<0 ? null : _numbers[replace].Text.rectTransform;
            bool priority=_denseFight && (critical || diff>0 || _battleTarget?.Unit==unit);
            int side=unit.Ally ? -1 : 1;
            int width=(critical ? 150 : 86)+(diff>=1000 || diff<=-1000 ? 20 : 0);
            float ceiling=(_eliteStrike && _eliteStrike.gameObject.activeSelf || _bossSign && _bossSign.gameObject.activeSelf)
                ? (_denseFight ? 300 : 293) : _denseFight ? 236 : 222;
            bool found=false;
            Vector2 best=default;
            for (int i=0;i<(priority ? 36 : 12);i++)
            {
                int direction=side;
                // Look above the target before falling back to a side slot for critical hits.
                float offset=critical ? 30+109*(i/6) : 58+86*(i%3);
                if (critical) direction=i%2==0 ? side : -side;
                float left=Mathf.Clamp(x+direction*offset,width/2+10,1590-width/2);
                float top=Mathf.Clamp(y-(critical ? 82+62*(i%6/2) : 68*(i/3)),ceiling,762);
                if (_denseFight)
                {
                    // Try the nearest open lane above a congested row. Never use the fallback
                    // over a face, or float through either portrait rail or the relic strip.
                    if (i>=12)
                    {
                        // A packed rear rank can reach the HUD. Probe both flanks at the
                        // level of the strike, then above and below it, using the same mask.
                        int probe=i-12;
                        left=x+(probe%2==0 ? side : -side)*(110+84*(probe/6));
                        top=y+(probe%6/2-1)*122;
                    }
                    else if (i>=10)
                    {
                        left=x+(i==10 ? 0 : side*104);
                        top=ceiling;
                    }
                    left=Mathf.Clamp(left,185+width*.6f,1490-width*.6f);
                    top=Mathf.Clamp(top,ceiling,critical ? 626 : 637);
                    if (AcrossFighters(left,top,width,critical) || BlockedLabel(left,top,width,critical,replaced))
                        continue;
                    best=new Vector2(left-800,450-top);
                    found=true;
                    break;
                }
                if (critical && i==0)
                {
                    // Give a new critical hit the closest slot ahead of an ordinary damage number.
                    for (int j=_numbers.Count-1;j>=0;j--)
                    {
                        if (_numbers[j].Critical) continue;
                        var other=_numbers[j].Text.rectTransform;
                        var gap=other.anchoredPosition-new Vector2(left-800,450-top);
                        if (Mathf.Abs(gap.x)>128 || Mathf.Abs(gap.y)>58) continue;
                        RetireNumber(j);
                    }
                }
                if (TextWouldOverlap(left,top,width,critical)) continue;
                var spot=new Vector2(left-800,450-top);
                if(!found && critical) { best=spot; found=true; }
                // Leave a path for the floating label. Only critical hits may use a crowded fallback.
                bool coversFace=false;
                foreach(var actor in _actors)
                {
                    if (actor.Unit.Hp<=0 || Mathf.Abs(actor.Point.x-left)>width*.42f+29) continue;
                    float above=actor.Point.y-top;
                    if (above>-(critical ? 96 : 76) && above<VisibleHeight(actor)+(critical ? 32 : 20))
                    { coversFace=true; break; }
                }
                if (!coversFace) { best=spot; found=true; break; }
            }
            if (!found) return;
            if (replace>=0) RetireNumber(replace);
            var number=TakeNumber(critical);
            number.UnitId=unit.Id;
            number.Healing=diff>0;
            number.Duration=critical ? .59f : FastCrowd && diff<0 && _battleTarget?.Unit!=unit ? .32f : .48f;
            var text=number.Text;
            int amount=Mathf.Abs(diff);
            text.fontSize=amount>=10000 ? (critical ? 30 : 23) : amount>=1000 ? (critical ? 36 : 27) : text.fontSizeMax;
            text.SetText(critical ? "{0}!" : diff>0 ? "+{0}" : "{0}",diff);
            Color lit=critical ? new Color32(255,255,220,255) : diff>0 ? new Color32(222,255,244,255) :
                unit.Ally ? new Color32(255,239,222,255) : new Color32(255,255,248,255);
            Color shade=critical ? new Color32(255,139,14,255) : diff>0 ? new Color32(56,250,168,255) :
                unit.Ally ? new Color32(255,102,118,255) : new Color32(255,209,118,255);
            text.colorGradient=new TMPro.VertexGradient(lit,lit,shade,shade);
            if(text.rectTransform.sizeDelta.x!=width)
                text.rectTransform.sizeDelta=new Vector2(width,text.rectTransform.sizeDelta.y);
            if (critical) number.Glints.SetExtent(text.preferredWidth*.5f);
            number.Origin=best;
            number.Drift=diff>0 ? 0 : (best.x<x-800 ? -1 : 1)*(critical ? 7 : 4);
            number.Start=Time.unscaledTime;
            PoseNumber(number,0);
            text.gameObject.SetActive(true);
            _numbers.Add(number);
            _floatingText.Add(text.rectTransform);
        }

        private Sprite Footprint()
        {
            if (_shadow) return _shadow;
            var tex = new Texture2D(32,8,TextureFormat.RGBA32,false) { filterMode=FilterMode.Point };
            for(int y=0;y<8;y++)
                for(int x=0;x<32;x++)
                    tex.SetPixel(x,y,new Vector2((x-15.5f)/16,(y-3.5f)/4).sqrMagnitude<1 ? Color.white : Color.clear);
            tex.Apply(false,true);
            _shadow=Sprite.Create(tex,new Rect(0,0,32,8),Vector2.one/2);
            return _shadow;
        }

        private RectTransform GradeAura(RectTransform shadow, float size, int grade)
        {
            // Anchor to the shadow so the summon animation hides every layer together.
            float width=Mathf.Clamp(size*.67f,38,76);
            var aura=Node(shadow,"GradeAura",shadow.sizeDelta.x/2,4,0,0);
            string tint=GradeColors[grade];
            Halo(aura,0,-grade,width*1.66f,22+grade*6,tint+(grade==0 ? "44" : grade<3 ? "7C" : "BD"));
            var ring=Pic(aura,null,0,0,width,10,tint+(grade==0 ? "66" : grade<3 ? "BE" : "F0"));
            ring.GetComponent<UnityEngine.UI.Image>().sprite=FocusRing();
            return aura;
        }

        // The prepare -> fight transition normally keeps the same roster. Only take
        // this path once, and fall back to a full rebuild on any change or redraw retry.
        private bool _startingBattle;
        private bool ReusePreparedArmy()
        {
            if (_run.Phase!="battle" || _formationWave!=_run.Wave || !_tracks ||
                _actors.Count==0 || _actors.Count!=_run.Units.Count || _flashes.Count!=0) return false;
            foreach (var u in _run.Units)
                if (u.Hp<=0 || !_actorById.TryGetValue(u.Id,out var a) || a.Unit!=u ||
                    !a.Root || !a.Track || !a.HitArea || !a.Bar) return false;
            foreach (var a in _actors)
            {
                if (a.HitArea.TryGetComponent<SiegeFormationInput>(out var drag))
                {
                    drag.enabled=false;
                    Destroy(drag);
                }
                if (a.Placement)
                {
                    a.Placement.gameObject.SetActive(false);
                    Destroy(a.Placement.gameObject);
                    a.Placement=null;
                }
                a.Health=a.Unit.Hp;
                a.Bar.enabled=true;
                a.TrackFade.alpha=1;
            }
            _formationDirty=true;
            Animate();
            return true;
        }

        private void SyncUnits()
        {
            // A formation reset can replace the field while a hand is still arriving.
            // Release the references before Clear schedules their destruction.
            EndSummon();
            if (_startingBattle)
            {
                _startingBattle=false;
                if (ReusePreparedArmy()) return;
            }
            // A pause or a settings overlay rebuilds the canvas, but must not restart a stride.
            if (_run.Phase=="battle")
                foreach (var actor in _actors) _redrawActors[actor.Unit]=actor;
            Clear(_field);
            _flashes.Clear();
            _tracks=Node(_field,"Health",800,450,1600,900);
            _actors.Clear();
            _actorById.Clear();
            _formationDirty=true;
            _lastUnitId = 0;
            if (_run.Phase!="battle" || _formationWave!=_run.Wave) FitArmy();
            try { AddUnits(); }
            finally { _redrawActors.Clear(); }
            Animate();
        }

        // Keep the feet, drag area and formation anchors at the same positions.
        private float FigureScale(SiegeUnit unit)
        {
            // Compensate for transparent space and equipment in the imported 64 px poses.
            // Do not scale roots, placement targets, tracks or ground shadows.
            float baseScale=unit.Ally ? 1f+.02f*UnitGrade(unit.Key) : 1f;
            return baseScale*(unit.Key switch
            {
                "s2"=>_run.Units.Count<=23 ? 1.36f : 1.20f,
                "s5"=>_run.Units.Count<=23 ? 1.20f : 1.08f,
                "knight"=>1.08f, "mage"=>1.18f,
                "c7" or "s7"=>.94f, "h7"=>.96f,
                "h8" or "d8"=>1.11f, "s8" or "c8"=>1.04f,
                "king" when _run.Wave==30=>1.12f,
                "king" when _run.Wave==50=>1.15f,
                _=>1f
            });
        }

        private static float VisibleHeight(Actor actor) =>
            actor.Root.sizeDelta.y*(actor.Unit.Key=="king" ? 1.03f : .83f)+3;

        private float FieldSize(SiegeUnit unit)
        {
            float size=FrameSize(unit.Key);
            if (_run.Units.Count>23) size*=Mathf.Clamp(1.04f-_run.Units.Count*.005f,.77f,.94f);
            return size;
        }

        // Deploy moves survivors on the fifth reveal. Keep their objects and hit targets.
        private void PrepareField()
        {
            _formationDirty=true;
            FitArmy();
            _actors.Clear();
            AddUnits(true);
            for (int i=0;i<_actors.Count;i++)
                if (_actors[i].Root.GetSiblingIndex()!=i) _actors[i].Root.SetSiblingIndex(i);
            Animate();
            // BeginSummon creates the result panel immediately after this first projection.
            if (_eliteWarning) _eliteWarning.gameObject.SetActive(false);
            _speakingWave=0;
        }

        private void PrepareSurvivor(Actor actor)
        {
            var unit=actor.Unit;
            actor.Health=unit.Hp;
            actor.Motion=StartMotion(unit);
            if (IsBat(unit.Key)) actor.Figure.rectTransform.localScale=Vector3.one*FigureScale(unit);
            var hit=actor.HitArea.rectTransform;
            float size=FieldSize(unit), oldSize=actor.Root.sizeDelta.x;
            if (!Mathf.Approximately(size,oldSize))
            {
                actor.Root.sizeDelta=actor.Figure.rectTransform.sizeDelta=new Vector2(size,size);
                hit.sizeDelta=new Vector2(size*.86f,size*.9f);
                hit.anchoredPosition=Vector2.down*(size*.06f);
                var shadow=actor.Shadow.rectTransform;
                shadow.anchoredPosition=Vector2.down*(size*.5f);
                shadow.localScale=new Vector3(size/oldSize,1,1);
            }
            if (unit.Ally)
            {
                HookFormation(hit,unit.Id);
                if (_run.IsPlaced(unit.Id)) PlaceMark(actor);
            }
        }

        private void AddUnits(bool preparing=false)
        {
            int cutoff = _lastUnitId;
            foreach (var unit in _run.Units.OrderBy(u=>u.Y-.085f*u.X))
            {
                if (unit.Hp<=0) continue;
                if (preparing && _actorById.TryGetValue(unit.Id,out var existing))
                {
                    PrepareSurvivor(existing);
                    _actors.Add(existing);
                    continue;
                }
                if (!preparing && unit.Id<=cutoff) continue;
                _lastUnitId = Mathf.Max(unit.Id,_lastUnitId);
                string visual=unit.Id==_run.VolleyShieldId ? "bastion" : EnemyEntry(unit.Key,_run.Wave);
                string key = "Units/" + visual;
                float size=FieldSize(unit);
                var root = Node(_field,unit.Key,0,0,size,size);
                var shadow=Pic(root,null,size/2,size,size*.54f,11,"#00000066");
                shadow.GetComponent<Image>().sprite=Footprint();
                var aura=unit.Ally ? GradeAura(shadow,size,UnitGrade(unit.Key)) :
                    unit.Key=="king" && _run.Wave is 30 or 50 ? GradeAura(shadow,size,_run.Wave==30 ? 4 : 6) : null;
                int tier=unit.Ally ? SiegeCombatTrim.SurvivalTier(unit.Survived) : 0;
                if (tier>0)
                {
                    var badge=Node(aura,"Survival",0,0,size,size);
                    badge.gameObject.AddComponent<SiegeCombatTrim>().Survival(tier,_run.Units.Count>=40);
                }
                var body = Pic(root,key,size/2,size/2,size,size,"#FFFFFF",0);
                body.anchorMin=body.anchorMax=body.pivot=new Vector2(.5f,0);
                body.anchoredPosition=Vector2.zero;
                body.localScale=Vector3.one*FigureScale(unit);
                // Only the centre of the sprite is clickable so adjacent units remain accessible.
                var hit = Pic(root,null,size/2,size*.56f,size*.86f,size*.9f,"#00000001");
                hit.name="UnitInfo";
                Tip(hit,()=>UnitTip(unit),kind:TipKind.Unit);
                if (unit.Ally && _run.Phase=="prepare") HookFormation(hit,unit.Id);
                var hp=Node(_tracks,"Life",0,0,44,8);
                var bar=hp.gameObject.AddComponent<SiegeLifeBar>();
                bar.raycastTarget=false;
                bar.color=Ink(unit.Ally ? "#65EAAD" : "#FF756C");
                var actor=new Actor { Unit=unit,Root=root,Aura=aura,Track=hp,Figure=body.GetComponent<Image>(),Bar=bar,
                    TrackFade=hp.gameObject.AddComponent<CanvasGroup>(), Idle=Strip("Idle/"+visual),
                    Shadow=shadow.GetComponent<Image>(), HitArea=hit.GetComponent<Image>(),
                    Frames=Strip(key),Health=unit.Hp };
                if (_redrawActors.TryGetValue(unit,out var previous))
                {
                    actor.Motion=previous.Motion;
                    actor.HitUntil=previous.HitUntil;
                    actor.HitStrength=previous.HitStrength;
                }
                else actor.Motion=StartMotion(unit);
                _actors.Add(actor);
                _actorById.Add(unit.Id,actor);
                if (_run.Phase=="prepare" && unit.Ally && _run.IsPlaced(unit.Id)) PlaceMark(actor);
            }
            _tracks.SetAsLastSibling();
        }

        private string UnitTip(SiegeUnit u)
        {
            string race = u.Ally ? Symbols[u.Clan]+" "+Tribes[u.Clan] : "인간";
            string key=EnemyEntry(u.Key,_run.Wave);
            var stats=_data[u.Key];
            bool tactics=stats.HasSignature && _run.TacticsEnabled;
            string special=tactics && key=="d7" ? "수호  "+TacticName(key) :
                stats.HasSignature ? "첫 공격  "+Special(key) : Special(key);
            string effect=!stats.HasSignature ? "" :
                tactics ? TacticDetail(stats,_data.GuardSharePercent) : SkillDetail(stats);
            if (u.Key=="king") race=BossRole(_run.Wave);
            if (u.Id==_run.VolleyShooterId)
            {
                race="사수";
                special="첫 화살이 붉은 띠를 관통";
            }
            if (u.Id==_run.VolleyShieldId)
            {
                race="사수 호위";
                special="사수 앞에서 전진";
            }
            string origin = u.SummonRelicId==RainbowLens ? " (렌즈 승급)" :
                u.SummonRelicId==1 ? " (복제)" :
                _run.SummonStatPercent(u.SummonRelicId,u.Key)<100 ? " (유물)" : "";
            int grade=u.Ally ? UnitGrade(u.Key) : -1;
            string color=u.Ally ? GradeColors[grade] : Gold;
            string rarity=u.Ally ? $"<color={color}>{Grades[grade]}</color>  " : "";
            double attack=u.Attack*(u.Clan==0 ? 1+_run.RedMoonAttackPercent/100.0 : 1);
            attack*=u.Ally && _run.CrownActive ? _data.CrownAttack : 1;
            if (_run.Phase=="battle")
            {
                string team=u.Ally ? "<color=#89FFE2>아군</color>" : "<color=#FF98A0>적군</color>";
                string survived=u.Survived>0 ? $"   {u.Survived}라운드 생존" : "";
                string skill=effect.Length==0 ? "" : $"\n<color=#FFE2A1>{effect.Replace("\n","   ")}</color>";
                return $"{team}   {UnitName(key)}   <size=87%>{rarity}{race}{origin}</size>    {special}{skill}\n"+
                    $"<size=88%>HP {u.Hp} / {u.MaxHp}    공격력 {attack:0.#}{survived}</size>";
            }
            string detail=effect.Length==0 ? "" : $"\n<size=82%>{effect}</size>";
            if (u.Ally && u.Survived>0)
            {
                string metal=u.Survived>=20 ? "#FFDA77" : u.Survived>=10 ? "#C5EDFF" : "#ABF3CD";
                detail+=$"\n<color={metal}><size=87%>{u.Survived}라운드 생존</size></color>";
            }
            detail+=PrepareRelicLine(u);
            // Leave room for a copied dragon's name and four-digit HP on a narrow touch tooltip.
            int statSize=u.MaxHp>=1000 ? 87 : 94;
            return $"<color={color}>{UnitName(key)}</color><size=85%>{origin}  {race}</size>\n"+
                $"<size={statSize}%>HP {u.Hp} / {u.MaxHp}  공격력 {attack:0.#}</size>\n"+
                $"<size=94%>{rarity}{special}</size>{detail}";
        }

        // Compact, actor-ordered working set. Resolve pushes immediately in the original
        // order, including when one push moves a unit into the next pair's footprint.
        private struct FootPoint
        {
            public float X, Y;
            public bool Ally;
        }
        private FootPoint[] _feet = new FootPoint[128];
        private int[] _trackNext = new int[128];
        // Horizontal bands are a broad phase only. The exact 44 by 9 overlap check
        // and alternating vertical search still choose the first valid position.
        private readonly int[] _trackHeads = new int[38];

        private void ProjectFormation()
        {
            if (_actors.Count > _feet.Length)
            {
                int capacity=Mathf.NextPowerOfTwo(_actors.Count);
                _feet=new FootPoint[capacity];
                _trackNext=new int[capacity];
            }
            System.Array.Clear(_trackHeads,0,_trackHeads.Length);
            int count=0;
            var points=_feet;
            foreach(var a in _actors)
            {
                var u=a.Unit;
                var p=PreparationPoint(u.X,u.Y);
                a.Point=a.GroundPoint=p;
                if (u.Hp>0) points[count++]=new FootPoint { X=p.x,Y=p.y,Ally=u.Ally };
            }
            _denseFight=_run.Phase=="battle" && count>=40;
            _densePreparation=_run.Phase=="prepare" && count>=40;
            _lanesReady=false;
            if (_run.Phase!="battle") return;
            float spread=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.06f,.42f,_clock-_formationClock));
            if (spread<=0) return;
            for(int pass=0;pass<5;pass++)
            {
                bool moved=false;
                for(int i=1;i<count;i++)
                {
                    ref var a=ref points[i];
                    for(int j=0;j<i;j++)
                    {
                        ref var b=ref points[j];
                        float x=a.X-b.X;
                        if(x<=-63 || x>=63) continue;
                        bool sameSide=a.Ally==b.Ally;
                        float dx=(sameSide ? 63f : 42f)-Mathf.Abs(x);
                        if(dx<=0) continue;
                        float y=a.Y-b.Y;
                        float dy=(sameSide ? 64f : 50f)-Mathf.Abs(y);
                        if(dy<=0) continue;
                        moved=true;
                        if(dx<dy)
                        {
                            float push=Mathf.Sign(x)*dx*.5f;
                            a.X+=push;
                            b.X-=push;
                        }
                        else
                        {
                            float push=Mathf.Sign(y)*dy*.5f;
                            a.Y+=push;
                            b.Y-=push;
                        }
                    }
                }
                if (!moved) break;
            }
            int active=0;
            foreach(var a in _actors)
            {
                if(a.Unit.Hp>0)
                {
                    ref var p=ref points[active++];
                    a.Point=new Vector2(p.X,p.Y);
                }
                a.Point.x=Mathf.Clamp(a.Point.x,160,1510);
                a.Point.y=Mathf.Clamp(a.Point.y,PreparationTop-a.Point.x*.064f,755-CourtLift-a.Point.x*.073f);
                if (spread<1) a.Point=Vector2.LerpUnclamped(a.GroundPoint,a.Point,spread);
            }
        }

        private bool TrackBlocked(int column,Vector2 anchor)
        {
            for(int bin=column-1;bin<=column+1;bin++)
                for(int entry=_trackHeads[bin];entry!=0;entry=_trackNext[entry-1])
                {
                    var other=_actors[entry-1].BarPoint;
                    if(Mathf.Abs(other.x-anchor.x)<44 && Mathf.Abs(other.y-anchor.y)<9) return true;
                }
            return false;
        }

        private Vector2 PlaceTrack(int order,Vector2 anchor)
        {
            // 48 exceeds the bar width, so only this column and its neighbours can touch.
            int column=Mathf.Clamp((int)((anchor.x+800)/48f)+1,1,_trackHeads.Length-2);
            float original=anchor.y;
            // Ring half-width 31 plus 22 for a bar. Leave the small recovery
            // crosses immediately below the ring clear as well.
            bool nearRing=_densePreparation && _inspectedAlly!=null && _actors[order].Unit!=_inspectedAlly &&
                Mathf.Abs(anchor.x-_inspectionOrigin.x)<55;
            for(int attempt=0;attempt<_actors.Count;attempt++)
            {
                bool overlapsRing=nearRing && anchor.y>_inspectionOrigin.y-31 && anchor.y<_inspectionOrigin.y+22;
                if (!overlapsRing && !TrackBlocked(column,anchor)) break;
                anchor.y=original+(attempt%2==0 ? -10 : 10)*(1+attempt/2);
            }
            if (_actors[order].Unit.Hp>0)
            {
                _trackNext[order]=_trackHeads[column];
                _trackHeads[column]=order+1;
            }
            return anchor;
        }

        // Full allied bars obscure the fighters behind them. Reserve tracks only for
        // real wounds, healing feedback, inspection and the boss in a packed fight.
        private bool ShowTrack(Actor a) => a==_battleTarget || a.Unit.Key=="king" ||
            a.Unit.Hp<a.Unit.MaxHp || (!a.Unit.Ally && !_denseFight) ||
            a.Bar.Healing(_fxTime) || (a.Unit.Ally && a.Unit.Hp>a.Health);

        // A long press, a drag and the danger counter all identify one real unit.
        // Repack visible tracks once on selection, never when the pointer moves.
        private void InspectPreparationAlly(SiegeUnit unit)
        {
            if (_inspectedAlly==unit) return;
            _inspectedAlly=unit;
            if (!_densePreparation || _run?.Phase!="prepare") return;
            if (unit!=null) _inspectionOrigin=CanvasPoint(PreparationPoint(unit.X,unit.Y));
            System.Array.Clear(_trackHeads,0,_trackHeads.Length);
            for (int i=0;i<_actors.Count;i++)
                if (_actors[i].Unit.Hp>0) PositionTrack(i,_actors[i],false);
        }

        private void PositionTrack(int index,Actor actor,bool battle)
        {
            var unit=actor.Unit;
            var foot=CanvasPoint(actor.Point);
            if (!_densePreparation || unit!=_inspectedAlly) foot.y-=5;
            bool shown=battle ? ShowTrack(actor) :
                !_densePreparation || !unit.Ally || unit.Hp<unit.MaxHp || unit==_inspectedAlly;
            // Arrival and service focus animate the parent alpha independently.
            if (!battle && actor.Bar.enabled!=shown) actor.Bar.enabled=shown;
            actor.BarPoint=shown ? PlaceTrack(index,foot) : foot;
            actor.Track.anchoredPosition=actor.BarPoint;
            if (battle && actor.TrackFade.alpha!=(shown ? 1 : 0)) actor.TrackFade.alpha=shown ? 1 : 0;
        }

        private void Animate()
        {
            if (_hitSparks && _hitSparks.gameObject.activeSelf) _hitSparks.Advance(_fxTime);
            bool inBattle=_run.Phase=="battle";
            bool live=inBattle && !_paused && !_settings && !_guide;
            if (live)
            {
                // Spawn appends monotonically increasing IDs. Removals preserve their order.
                var units=_run.Units;
                if (units.Count>0 && units[units.Count-1].Id>_lastUnitId) AddUnits();
            }
            if (live && _clock>=_sortAt)
            {
                _sortAt=_clock+.15f;
                _actors.Sort((a,b)=>(a.Unit.Y-.12f*a.Unit.X).CompareTo(b.Unit.Y-.12f*b.Unit.X));
                int index=0;
                foreach (var actor in _actors)
                {
                    if (actor.Health<=0) continue;
                    if (actor.Root.GetSiblingIndex()!=index) actor.Root.SetSiblingIndex(index);
                    index++;
                }
                _tracks.SetAsLastSibling();
            }
            bool project=live || _formationDirty;
            if(project) ProjectFormation();
            if (_enemyCaster!=null && _enemyCaster.Unit.Hp<=0) ClearEnemyBanner();
            ShowEliteFloor(_formationDirty);
            _formationDirty=false;
            float motionScale=Mathf.Lerp(1f,.58f,Mathf.InverseLerp(15,42,_actors.Count));
            // Resolve all bar offsets before the first number reserves a lane. A displaced
            // bar can sit above or below its unit when many front liners pile up.
            if (project)
            {
                // Resolve inspected and boss bars first, even when they sort to the front.
                if (inBattle)
                    for (int i=0;i<_actors.Count;i++)
                    {
                        var a=_actors[i];
                        if (a.Unit.Hp>0 && (a==_battleTarget || a.Unit.Key=="king")) PositionTrack(i,a,true);
                    }
                for (int i=0;i<_actors.Count;i++)
                {
                    var actor=_actors[i];
                    if (actor.Health<=0 && actor.Unit.Hp<=0) continue;
                    var point=CanvasPoint(actor.Point);
                    actor.Root.anchoredPosition=point+Vector2.up*(actor.Root.sizeDelta.x*.5f);
                    if (!inBattle || actor!=_battleTarget && actor.Unit.Key!="king")
                        PositionTrack(i,actor,inBattle);
                }
            }
            AdvanceNumbers();
            foreach (var a in _actors)
            {
                var u = a.Unit;
                if (a.Health <= 0 && u.Hp<=0) continue;
                float size=a.Root.sizeDelta.x;
                if (a.Health != u.Hp)
                {
                    float x=a.Point.x, y=a.Point.y;
                    int diff = Mathf.Max(0,u.Hp)-a.Health;
                    if(diff>0 && inBattle && u.Ally && a.Health>0) a.Bar.ShowHeal(_fxTime);
                    if(diff<0 && inBattle)
                    {
                        RegisterImpact(a,x,y,size,-diff);
                        if (u.Key=="bastion") SkillAudio("plate");
                        else PlayHit();
                    }
                    // The simulation can advance several strikes in one frame. Split out only critical HP loss.
                    if (a.PendingCritical>0)
                    {
                        DamageNumber(u,x,y-size*.77f,-a.PendingCritical,true);
                        diff+=a.PendingCritical;
                        a.PendingCritical=0;
                    }
                    if(diff!=0) DamageNumber(u,x,y-size*.77f,diff);
                    a.Health=u.Hp;
                }
                // Never apply a blocked shot's bearing to a later, unrelated HP change.
                a.Motion.Incoming=default;
                if (u.Hp<=0)
                {
                    a.Root.gameObject.SetActive(false);
                    a.Track.gameObject.SetActive(false);
                    continue;
                }
                // Service targeting has its own stronger ring in the selected clan's colour.
                if (a.Aura && a.Aura.gameObject.activeSelf!=(_focus<0)) a.Aura.gameObject.SetActive(_focus<0);
                bool mark=_focus>=0 && Affected(u,_focus);
                var tint=mark || _focus<0 ? Color.white : new Color(.6f,.52f,.73f,.34f);
                a.Bar.Display((float)u.Hp/u.MaxHp,_fxTime,inBattle);
                AnimateBody(a,size,motionScale,inBattle,tint);
                if (u.Id==_picked) UpdateHeldPose(a);
            }
        }

        private static int IdleFrame(string key,float time,int count)
        {
            if (key is "h6" or "h9")
            {
                float t=Mathf.Repeat(time,1);
                return t<.17f ? 0 : t<.32f ? 1 : t<.49f ? 2 : t<.68f ? 3 : t<.85f ? 4 : 5;
            }
            int ms=key switch
            {
                "s2" or "s5"=>90, "d0" or "d1" or "d4"=>200, "d6" or "d9"=>140,
                "h7"=>130, "c4"=>170, _=>count==4 ? 180 : count==6 ? 160 : 150
            };
            return (int)(time*1000/ms)%count;
        }

        private void Float(RectTransform rect,float seconds,float dy) => StartCoroutine(Rise(rect,seconds,dy));

        private static IEnumerator Rise(RectTransform rect,float seconds,float dy)
        {
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            var start = rect.anchoredPosition;
            for (float t=0;t<1 && rect;t+=Time.unscaledDeltaTime/seconds)
            {
                group.alpha=Mathf.Clamp01((1-t)*3);
                rect.anchoredPosition=start+Vector2.up*(t*dy);
                rect.localScale=Vector3.one*(1+.17f*Mathf.Sin(Mathf.Min(1,t*4)*Mathf.PI));
                yield return null;
            }
            if (rect) Destroy(rect.gameObject);
        }
    }
}
