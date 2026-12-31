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
            public RectTransform Root, Bar, Track, Aura;
            public float HitUntil, HitStrength;
            public Vector2 Point, BarPoint, GroundPoint;
            public Image Figure, Shadow, HitArea;
            public CanvasGroup TrackFade;
            public Sprite[] Frames, Idle;
            public Vector2 LastPosition;
            public float MovingUntil;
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
        private readonly List<RectTransform> _floatingText = new();

        // Reserve the path up to the label's peak (41 or 52 units), including its scale pulse.
        private static bool CrossesSkillLabel(Vector2 gap,float width,bool critical) =>
            Mathf.Abs(gap.x)<160+width*.59f && gap.y<110 && gap.y>-(critical ? 145 : 120);

        private bool TextWouldOverlap(float x,float y,float width,bool priority=false)
        {
            var at=new Vector2(x-800,450-y);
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
                var gap=other.anchoredPosition-at;
                if (Mathf.Abs(gap.x)<(width+other.sizeDelta.x)*.5f+10 && Mathf.Abs(gap.y)<59)
                    return true;
            }
            return _floatingText.Count>=(priority ? 14 : 10);
        }

        // Damage uses two fixed styles. Each pool grows only to its concurrent high-water mark.
        private sealed class DamageLabel
        {
            public TMPro.TextMeshProUGUI Text;
            public CanvasGroup Fade;
            public bool Critical;
            public float Start;
            public Vector2 Origin;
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
            ink.SetFloat(TMPro.ShaderUtilities.ID_FaceDilate,critical ? .13f : .17f);
            ink.SetFloat(TMPro.ShaderUtilities.ID_OutlineWidth,critical ? .51f : .45f);
            ink.SetColor(TMPro.ShaderUtilities.ID_OutlineColor,Ink(critical ? "#48182A" : "#170D22"));
            ink.EnableKeyword(TMPro.ShaderUtilities.Keyword_Underlay);
            ink.SetColor(TMPro.ShaderUtilities.ID_UnderlayColor,Ink("#12091C"));
            ink.SetFloat(TMPro.ShaderUtilities.ID_UnderlayOffsetX,.2f);
            ink.SetFloat(TMPro.ShaderUtilities.ID_UnderlayOffsetY,-.72f);
            ink.SetFloat(TMPro.ShaderUtilities.ID_UnderlayDilate,.38f);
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
                critical ? (_desktop ? 38 : 40) : (_desktop ? 28 : 29),White,true);
            text.name=critical ? "CriticalDamage" : "Damage";
            text.enableAutoSizing=false;
            text.color=Color.white;
            text.fontSharedMaterial=DamageInk(critical);
            text.enableVertexGradient=true;
            text.extraPadding=true;
            var fade=text.gameObject.AddComponent<CanvasGroup>();
            fade.blocksRaycasts=false;
            return new DamageLabel { Text=text, Critical=critical, Fade=fade };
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
                float t=(now-number.Start)/(number.Critical ? .59f : .48f);
                if (t>=1) { RetireNumber(i); continue; }
                number.Fade.alpha=Mathf.Clamp01((1-t)*4);
                var rect=number.Text.rectTransform;
                float rise=t*(1.65f-.65f*t);
                rect.anchoredPosition=number.Origin+Vector2.up*Mathf.Round(rise*(number.Critical ? 52 : 41));
                float pulse=Mathf.Max(0,1-t*3.8f);
                rect.localScale=Vector3.one*(1+(number.Critical ? .17f : .11f)*pulse*pulse);
            }
        }

        private void DamageNumber(SiegeUnit unit,float x,float y,int diff,bool critical=false)
        {
            int side=unit.Ally ? -1 : 1;
            int width=(critical ? 150 : 86)+(diff>=1000 || diff<=-1000 ? 20 : 0);
            float ceiling=(_eliteStrike && _eliteStrike.gameObject.activeSelf || _bossSign && _bossSign.gameObject.activeSelf)
                ? 293 : 222;
            bool found=false;
            Vector2 best=default;
            for (int i=0;i<12;i++)
            {
                int direction=side;
                // Look above the target before falling back to a side slot for critical hits.
                float offset=critical ? 30+109*(i/6) : 46+98*(i%3);
                if (critical) direction=i%2==0 ? side : -side;
                float left=Mathf.Clamp(x+direction*offset,width/2+10,1590-width/2);
                float top=Mathf.Clamp(y-(critical ? 38+68*(i%6/2) : 68*(i/3)),ceiling,762);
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
                if (_actors.Count>15)
                    foreach(var actor in _actors)
                        if(actor.Unit.Hp>0 && Mathf.Abs(actor.Point.x-left)<(critical ? 46 : width*.42f+29) &&
                            Mathf.Abs(actor.Point.y-top-(critical ? 36 : 15))<(critical ? 39 : 60))
                        { coversFace=true; break; }
                if (!coversFace) { best=spot; found=true; break; }
            }
            if (!found) return;
            var number=TakeNumber(critical);
            var text=number.Text;
            text.SetText(critical ? "{0}!" : diff>0 ? "+{0}" : "{0}",diff);
            Color lit=critical ? new Color32(255,255,224,255) : diff>0 ? new Color32(222,255,228,255) :
                unit.Ally ? new Color32(255,224,204,255) : new Color32(255,254,223,255);
            Color shade=critical ? new Color32(255,154,29,255) : diff>0 ? new Color32(65,244,150,255) :
                unit.Ally ? new Color32(255,103,108,255) : new Color32(255,203,96,255);
            text.colorGradient=new TMPro.VertexGradient(lit,lit,shade,shade);
            if(text.rectTransform.sizeDelta.x!=width)
                text.rectTransform.sizeDelta=new Vector2(width,text.rectTransform.sizeDelta.y);
            text.rectTransform.anchoredPosition=number.Origin=best;
            text.rectTransform.localScale=Vector3.one*(critical ? 1.17f : 1.11f);
            number.Start=Time.unscaledTime;
            number.Fade.alpha=1;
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
            if (grade>=4)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    var star=Pic(aura,null,side*width*.45f,-6,4,4,tint);
                    star.localRotation=Quaternion.Euler(0,0,45);
                    if (grade>=5) Pic(aura,null,side*width*.38f,-11,2,grade==6 ? 7 : 3,tint);
                }
            }
            return aura;
        }

        private void SyncUnits()
        {
            // A formation reset can replace the field while a hand is still arriving.
            // Release the references before Clear schedules their destruction.
            EndSummon();
            Clear(_field);
            _flashes.Clear();
            _tracks=Node(_field,"Health",800,450,1600,900);
            _actors.Clear();
            _actorById.Clear();
            _formationDirty=true;
            _lastUnitId = 0;
            if (_run.Phase!="battle" || _formationWave!=_run.Wave) FitArmy();
            AddUnits();
            Animate();
        }

        // Keep the feet, drag area and formation anchors at the same positions.
        private static float FigureScale(SiegeUnit unit) => unit.Ally ? 1f + .02f * UnitGrade(unit.Key) : 1f;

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
            actor.LastPosition=new Vector2(unit.X,unit.Y);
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
                string visual=EnemyEntry(unit.Key,_run.Wave);
                string key = "Units/" + visual;
                float size=FieldSize(unit);
                var root = Node(_field,unit.Key,0,0,size,size);
                var shadow=Pic(root,null,size/2,size,size*.54f,11,"#00000066");
                shadow.GetComponent<Image>().sprite=Footprint();
                var aura=unit.Ally ? GradeAura(shadow,size,UnitGrade(unit.Key)) :
                    unit.Key=="king" && _run.Wave is 30 or 50 ? GradeAura(shadow,size,_run.Wave==30 ? 4 : 6) : null;
                var body = Pic(root,key,size/2,size/2,size,size,"#FFFFFF",0);
                body.anchorMin=body.anchorMax=body.pivot=new Vector2(.5f,0);
                body.anchoredPosition=Vector2.zero;
                body.localScale=Vector3.one*FigureScale(unit);
                // Only the centre of the sprite is clickable so adjacent units remain accessible.
                var hit = Pic(root,null,size/2,size*.56f,size*.86f,size*.9f,"#00000001");
                hit.name="UnitInfo";
                Tip(hit,()=>UnitTip(unit),kind:TipKind.Unit);
                if (unit.Ally && _run.Phase=="prepare") HookFormation(hit,unit.Id);
                var hp = Pic(_tracks,null,0,0,44,8,"#1B1125");
                var bar = Pic(hp,null,22,4,40,5,unit.Ally ? "#76EAAB" : "#FF776F");
                bar.pivot = new Vector2(0,.5f);
                bar.anchoredPosition = new Vector2(-20,0);
                var actor=new Actor { Unit=unit,Root=root,Aura=aura,Track=hp,Figure=body.GetComponent<Image>(),Bar=bar,
                    TrackFade=hp.gameObject.AddComponent<CanvasGroup>(), Idle=Strip("Idle/"+visual),
                    LastPosition=new Vector2(unit.X,unit.Y), Shadow=shadow.GetComponent<Image>(), HitArea=hit.GetComponent<Image>(),
                    Frames=Strip(key),Health=unit.Hp };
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
            string special=stats.HasSignature ? "첫 공격  "+Special(key) : Special(key);
            string detail=stats.HasSignature ? $"\n<size=82%>{SkillDetail(stats)}</size>" : "";
            if (u.Key=="king") race=BossRole(_run.Wave);
            string origin = u.SummonRelicId==RainbowLens ? " (렌즈 승급)" :
                u.SummonRelicId==1 ? " (복제)" :
                _run.SummonStatPercent(u.SummonRelicId,u.Key)<100 ? " (유물)" : "";
            int grade=u.Ally ? UnitGrade(u.Key) : -1;
            string color=u.Ally ? GradeColors[grade] : Gold;
            string rarity=u.Ally ? $"<color={color}>{Grades[grade]}</color>  " : "";
            // Leave room for a copied dragon's name and four-digit HP on a narrow touch tooltip.
            int statSize=u.MaxHp>=1000 ? 87 : 94;
            double attack=u.Attack*(u.Clan==0 ? 1+_run.RedMoonAttackPercent/100.0 : 1);
            return $"<color={color}>{UnitName(key)}</color><size=85%>{origin}  {race}</size>\n"+
                $"<size={statSize}%>HP {u.Hp} / {u.MaxHp}  공격력 {attack*(u.Ally && _run.CrownActive ? _data.CrownAttack : 1):0.#}</size>\n"+
                $"<size=94%>{rarity}{special}</size>{detail}";
        }

        // Separate overlapping sprites in screen space only. Combat still uses each unit's original X and Y.
        private void ProjectFormation()
        {
            foreach(var a in _actors)
                a.Point=a.GroundPoint=PreparationPoint(a.Unit.X,a.Unit.Y);
            // At battle start, keep even a tightly packed formation on its exact marks.
            // Ease in visual separation only as simulation time advances, never on a redraw.
            if (_run.Phase!="battle") return;
            float spread=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.06f,.42f,_clock-_formationClock));
            if (spread<=0) return;
            for(int pass=0;pass<5;pass++)
            {
                bool moved=false;
                for(int i=0;i<_actors.Count;i++)
                {
                    var a=_actors[i];
                    if(a.Unit.Hp<=0) continue;
                    for(int j=0;j<i;j++)
                    {
                        var b=_actors[j];
                        if(b.Unit.Hp<=0) continue;
                        // Opponents can close for melee without sharing the same footprint.
                        bool sameSide=a.Unit.Ally==b.Unit.Ally;
                        Vector2 delta=a.Point-b.Point;
                        float dx=(sameSide ? 63 : 42)-Mathf.Abs(delta.x);
                        float dy=(sameSide ? 64 : 50)-Mathf.Abs(delta.y);
                        if(dx<=0 || dy<=0) continue;
                        Vector2 push=dx<dy ? Vector2.right*(Mathf.Sign(delta.x)*dx*.5f) :
                            Vector2.up*(Mathf.Sign(delta.y)*dy*.5f);
                        moved=true;
                        a.Point+=push;
                        b.Point-=push;
                    }
                }
                if (!moved) break;
            }
            foreach(var a in _actors)
            {
                a.Point.x=Mathf.Clamp(a.Point.x,160,1510);
                a.Point.y=Mathf.Clamp(a.Point.y,PreparationTop-a.Point.x*.064f,755-CourtLift-a.Point.x*.073f);
                if (spread<1) a.Point=Vector2.LerpUnclamped(a.GroundPoint,a.Point,spread);
            }
        }

        private Vector2 PlaceTrack(int order,Vector2 anchor)
        {
            // Recheck earlier neighbours after each move. A single pass can push a bar onto a third unit.
            float original=anchor.y;
            for(int attempt=0;attempt<order;attempt++)
            {
                bool clear=true;
                for(int j=0;j<order;j++)
                {
                    var other=_actors[j];
                    if(other.Unit.Hp<=0) continue;
                    Vector2 gap=other.BarPoint-anchor;
                    if(Mathf.Abs(gap.x)>=44 || Mathf.Abs(gap.y)>=9) continue;
                    clear=false;
                    break;
                }
                if(clear) break;
                anchor.y=original+(attempt%2==0 ? -10 : 10)*(1+attempt/2);
            }
            return anchor;
        }

        private void Animate()
        {
            AdvanceNumbers();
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
            ShowEliteFloor(_formationDirty);
            _formationDirty=false;
            int order=0;
            foreach (var a in _actors)
            {
                var u = a.Unit;
                if (a.Health <= 0 && u.Hp<=0) {order++; continue;}
                float x = a.Point.x;
                float y = a.Point.y;
                float size = a.Root.sizeDelta.x;
                if(project)
                {
                    a.Root.anchoredPosition = new Vector2(x-800,450-y+size/2);
                    var anchor=new Vector2(x-800,450-y-5);
                    a.BarPoint=PlaceTrack(order,anchor);
                    a.Track.anchoredPosition=a.BarPoint;
                }
                order++;
                if (a.Health != u.Hp)
                {
                    int diff = Mathf.Max(0,u.Hp)-a.Health;
                    if(diff<0 && inBattle)
                    {
                        RegisterImpact(a,x,y,size,-diff);
                        PlayHit();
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
                if (u.Hp<=0)
                {
                    a.Root.gameObject.SetActive(false);
                    a.Track.gameObject.SetActive(false);
                    continue;
                }
                // Service targeting has its own stronger ring in the selected clan's colour.
                if (a.Aura && a.Aura.gameObject.activeSelf!=(_focus<0)) a.Aura.gameObject.SetActive(_focus<0);
                bool mark=_focus>=0 && Affected(u,_focus);
                a.Figure.color=mark ? Color.white : _focus<0 ? Color.white : new Color(.6f,.52f,.73f,.34f);
                a.Bar.localScale=new Vector3((float)u.Hp/u.MaxHp,1,1);
                var at=new Vector2(u.X,u.Y);
                if ((at-a.LastPosition).sqrMagnitude>.0001f) a.MovingUntil=_clock+.08f;
                a.LastPosition=at;
                var offset=Vector2.zero;
                Sprite pose;
                if (inBattle && !u.Ally && _run.FrostSecondsLeft>0)
                {
                    a.Figure.color=new Color(.49f,.89f,1f);
                    pose=a.Figure.sprite ? a.Figure.sprite : a.Idle[0];
                }
                else if (u.AttackTime>0) pose=a.Frames[u.AttackTime>.11f ? 2 : 3];
                else if (inBattle && u.Key=="king" && !string.IsNullOrEmpty(_run.BossTelegraph))
                    pose=a.Frames[2];
                else if (_run.Phase=="battle" && a.MovingUntil>_clock)
                    pose=a.Frames[(int)(_clock*5+u.Id)%2];
                else
                {
                    float t=_fxTime+u.Id*.347f;
                    pose=a.Idle[IdleFrame(u.Key,t,a.Idle.Length)];
                    // Match the source pivots of the six strips shifted for tail and wing clearance.
                    int shift=u.Key switch { "s2"=>4, "h1" or "h4" or "s5"=>2, "h3" or "h8"=>1, _=>0 };
                    offset.x=-shift*size/64;
                    if (u.Key is "c7" or "s2" or "s4" or "s5" or "s7" or "s9")
                        offset.y=Mathf.Round(Mathf.Sin(t*3.5f)*size*.037f);
                }
                if (a.HitUntil>_fxTime)
                {
                    float t=1-(a.HitUntil-_fxTime)/ImpactSeconds;
                    float recoil=t<.66f ? (1-t/.66f)*(1-t/.66f) : -.12f*Mathf.Sin((t-.66f)*9.24f);
                    float kick=a.HitStrength*recoil;
                    offset.x+=Mathf.Round((u.Ally ? -1 : 1)*kick);
                    offset.y+=Mathf.Round(Mathf.Max(0,kick*.38f));
                    a.Figure.color=Color.Lerp(a.Figure.color,new Color32(255,145,123,255),Mathf.Max(0,1-t*2));
                }
                a.Figure.rectTransform.anchoredPosition=offset;
                if (a.Figure.sprite!=pose) a.Figure.sprite=pose;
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
