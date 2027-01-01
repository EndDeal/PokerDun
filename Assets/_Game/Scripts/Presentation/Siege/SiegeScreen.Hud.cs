using System.Linq;
using PokerDungeon.Domain.Siege;
using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;
using Inlay = PokerDungeon.Presentation.Siege.SiegeHudInlay.Part;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private int _battleStart;
        private TextMeshProUGUI _income, _stage;
        private TextMeshProUGUI _survivorCount;
        private int _shownSurvivors, _shownMana, _shownGain;
        private bool _shownPause, _shownCrown;
        private readonly RectTransform[] _bars = new RectTransform[5];
        private readonly int[] _current = new int[5], _maximum = new int[5];
        private float _refreshAt;

        private static string Icon(int id) => "Relics/"+(id is >=40 and <=43 ? "Suit"+(id-40) : id.ToString());

        private RectTransform Gauge(RectTransform p,float x,float y,float width,string color)
        {
            var track = Pic(p,null,x,y,width,10,"#0C0A15");
            var bar = Pic(track,null,width/2,5,width,9,color);
            bar.pivot = new Vector2(0,.5f);
            bar.anchoredPosition = new Vector2(-width/2,0);
            return bar;
        }

        private TextMeshProUGUI ManaLabel(RectTransform p,float x,float y,int amount,bool price=false,bool affordable=true)
        {
            const int size=24;
            float side=price ? 28 : 33;
            float prefix=price ? 0 : 122;
            var badge=Node(p,price ? "Price" : "Purse",x,y,price ? 86 : 250,price ? 36 : 49);
            float half=badge.sizeDelta.x/2, center=badge.sizeDelta.y/2;
            if (!price) Label(badge,"보유 마력",57,center,114,40,22,"#E4D6EB");
            Pic(badge,"Mana",prefix+side/2,center,side,side,affordable ? "#FFFFFF" : "#AC95A0");
            var value=Label(badge,amount.ToString(),half+prefix*.5f+side*.56f,center,half*2-prefix-side-3,badge.sizeDelta.y,
                size,affordable ? "#B3F3FF" : "#FFACA9");
            value.name=price ? "ManaCost" : "ManaBalance";
            value.alignment=TextAlignmentOptions.MidlineLeft;
            if (!price)
            {
                var hit=Pic(badge,null,half,center,half*2,54,"#00000001");
                Tip(hit,()=>"보유 마력\n적을 쓰러뜨리거나 유물로 얻어요.\n상점, 종족 강화, 전체 회복에 써요.");
            }
            return value;
        }

        private void Gear(RectTransform bar,float x,float y)
        {
            var gear=Pic(bar,null,x,y,90,62,"#00000001");
            Click(gear,"설정",OpenSettings);
            for(int i=0;i<8;i++)
            {
                float t=i*Mathf.PI/4;
                Pic(gear,null,45+Mathf.Sin(t)*15,31+Mathf.Cos(t)*15,8,8,White).localRotation=Quaternion.Euler(0,0,-45*i);
            }
            Pic(gear,null,45,31,26,26,White).localRotation=Quaternion.Euler(0,0,45);
            Pic(gear,null,45,31,26,26,White);
            Pic(gear,null,45,31,13,13,"#2D213E");
        }

        private readonly string[] _waveTips=new string[Waves.Length];

        private string WaveTip(int wave)
        {
            if (Practice) return "연습 전투\n성왕 ×1    왕국 검사 ×1";
            int index=wave-1;
            if (_waveTips[index]!=null) return _waveTips[index];
            var enemies=_run.Layout(wave).Select(SiegeBalance.EnemyKey)
                .GroupBy(key=>key).OrderByDescending(group=>group.Key=="king")
                .Select(group=>$"{UnitName(EnemyEntry(group.Key,wave))} ×{group.Count()}").ToArray();
            string title=wave%10==0 ? BossRole(wave) : Waves[index];
            if (wave%5==0) title+="  보부상";
            string line=string.Join("    ",enemies.Take(2));
            if (enemies.Length>2) line+="\n"+string.Join("    ",enemies.Skip(2));
            return _waveTips[index]=$"<color={Gold}>{wave}라운드  {title}</color>\n"+line;
        }

        private void WaveTarget(RectTransform parent,float x,float y,float width,int wave)
        {
            var hit=Pic(parent,null,x,y,width,52,"#00000001");
            hit.name="WaveInfo"+wave;
            var line=Pic(hit,null,width/2,50,Mathf.Min(width-12,160),3,Gold);
            line.name="WaveLine";
            line.gameObject.SetActive(false);
            Tip(hit,()=>WaveTip(wave),kind:TipKind.Wave,underline:line);
        }

        // Short stepped brass edges echo the pixel-art battlements. Keep the sky between groups.
        private static void Crest(RectTransform parent,float x,float y,int w,int h,Inlay part)
        {
            SiegeHudInlay.Attach(Node(parent,"Crest",x,y,w,h),part);
        }

        private const float RelicStart=40, RelicPitch=60, RelicSide=52;
        private RectTransform _waveTrack;

        // Fit the track beside a single left-anchored inventory. The logical strip
        // widens on desktop and landscape phones, often leaving the track centered.
        private void FitWaveTrack()
        {
            if (!_waveTrack) return;
            float lastEdge=RelicStart+RelicPitch*(_iconCount-1)+RelicSide*.5f;
            const float crestHalfWidth=281, gap=16;
            float shift=Mathf.Max(0,lastEdge+gap+crestHalfWidth-_strip.rect.width*.5f);
            // Shifted crests sit below the top row rather than behind the mana counter.
            _waveTrack.anchoredPosition=new Vector2(shift,shift>0 ? -26 : 2);
        }

        private void WaveTrack(RectTransform strip)
        {
            const int step=52;
            var row=Node(strip,"WaveTrack",800,25,550,52);
            _waveTrack=row;
            Crest(row,275,13,562,66,Inlay.Route);
            Pic(row,null,260,23,468,3,"#68536A");
            int start=(_run.Wave-1)/10*10;
            float length=(_run.Wave-start-1)*step;
            if (length>0) Pic(row,null,26+length/2,23,length,3,"#D89C54");
            for(int i=0;i<10;i++)
            {
                int wave=start+i+1;
                float x=26+i*step;
                bool current=wave==_run.Wave, past=wave<_run.Wave, elite=i==9;
                bool market=i==4;
                string color=current ? "#FFE298" : past ? "#D59854" : elite ? "#FF807E" : market ? "#81DBC8" : "#89748E";
                float side=current ? 22 : elite || market ? 17 : 13;
                if (current) Pic(row,null,x,11,24,22,"#8C3D50");
                void Gem(float size,string tone) =>
                    Pic(row,null,x,23,size,size,tone).localRotation=Quaternion.Euler(0,0,45);
                Gem(side+4,"#150D22");
                Gem(side,color);
                if (!past) Gem(side-6,current ? "#F4AC44" : "#22172E");
                if (current) Gem(8,"#FFF7CA");
                if (elite)
                {
                    Pic(row,Icon(9),x+34,23,31,31,_run.Wave>=wave-1 ? "#FFFFFF" : "#FFAC95").name="EliteWave";
                    WaveTarget(row,x+15,26,step+30,wave);
                }
                else WaveTarget(row,x,26,step,wave);
            }
        }

        // _readySince is set only by the final reveal, never by a purchase or a HUD rebuild.
        private bool ShowingInterest => _run.Phase=="prepare" && _run.InterestEarned>0 &&
            Time.unscaledTime-_readySince<2.4f;

        private RectTransform _synergyRail, _invaderRail;
        private float _sideRoom;
        private sealed class InvaderGroup
        {
            public SiegeUnit[] Units;
            public TextMeshProUGUI Count;
            public RectTransform Health;
            public CanvasGroup Fade;
            public int Max, Alive=-1;
        }
        private readonly System.Collections.Generic.List<InvaderGroup> _invaders=new(4);

        private void InvaderPortraits()
        {
            if (_run.Phase is not ("draw" or "prepare" or "battle")) return;
            _invaderRail=Node(_controls,"Invaders",1549,367,94,352);
            foreach(var group in _run.Units.Where(u=>!u.Ally && u.Hp>0).GroupBy(u=>u.Key)
                .OrderByDescending(g=>g.Key=="king"))
            {
                string key=group.Key;
                bool boss=key=="king";
                var units=group.ToArray();
                var slot=Pic(_invaderRail,null,47,45+_invaders.Count*88,86,84,"#00000001");
                slot.name="Invader-"+key;
                Crest(slot,43,39,69,61,boss ? Inlay.King : Inlay.Foe);
                var portrait=Pic(slot,null,44,39,62,62).GetComponent<Image>();
                portrait.sprite=Strip("Idle/"+EnemyEntry(key,_run.Wave))[0];
                var count=Pic(slot,null,16,58,33,27,"#110C1E");
                var info=new InvaderGroup
                {
                    Units=units, Max=units.Sum(u=>u.MaxHp),
                    Count=Label(count,"",16,13,32,27,22,White),
                    Health=Gauge(slot,43,76,65,boss ? "#FF994F" : "#EB6D77"),
                    Fade=slot.gameObject.AddComponent<CanvasGroup>()
                };
                _invaders.Add(info);
                Tip(slot,()=>info.Alive==0 ? UnitName(EnemyEntry(key,_run.Wave))+"  격파" :
                    UnitTip(System.Array.Find(units,u=>u.Hp>0) ?? units[0]),kind:TipKind.Unit);
            }
            UpdateInvaders();
        }

        private void UpdateInvaders()
        {
            foreach(var info in _invaders)
            {
                int living=0, hp=0;
                foreach(var unit in info.Units)
                    if (unit.Hp>0) { living++; hp+=unit.Hp; }
                if (living!=info.Alive)
                {
                    info.Alive=living;
                    info.Count.text=living.ToString();
                    info.Fade.alpha=living>0 ? 1 : .26f;
                }
                float health=(float)hp/info.Max;
                if (info.Health.localScale.x!=health) info.Health.localScale=new Vector3(health,1,1);
            }
        }

        // Midpoint between the purse's right edge (1405) and the gear's left edge (1505).
        private const float IncomeX=1455;

        private void Hud()
        {
            bool live=_run.Phase=="battle";
            var bar=Node(_controls,"StatusCrests",800,28,1600,56);
            Crest(bar,126,36,234,68,Inlay.Army);
            Crest(bar,800,28,572,74,Inlay.Round);
            Crest(bar,1268,32,274,60,Inlay.Purse);
            Crest(bar,1543,32,76,62,Inlay.Gear);
            _survivorCount=Label(bar,"",126,35,216,48,26,"#A4F3D0");
            _survivorCount.name="Survivors";
            _shownSurvivors=-1;
            _shownMana=_run.Mana;
            _shownGain=0;
            _shownPause=_shownCrown=false;
            Label(bar,Practice ? "연습 전투" : $"라운드  {_run.Wave:00} / {_data.Layouts.Length}",673,28,227,46,24,Gold,true);
            Label(bar,Practice ? "엘리트   성왕" : (_run.Wave%10==0 ? BossRole(_run.Wave)+"  " : "")+Waves[_run.Wave-1],935,28,276,44,24);
            WaveTarget(bar,800,28,516,_run.Wave);
            _mana=ManaLabel(bar,1268,28,_run.Mana);
            _income=null;
            if (live || ShowingInterest)
            {
                _income=Label(bar,live ? "" : $"이자 +{_run.InterestEarned}",IncomeX,28,92,41,20,"#9EF0C2");
                _income.name=live ? "BattleIncome" : "InterestIncome";
            }

            var strip=Node(_controls,"RelicStrip",800,83,1600,54);
            _waveTrack=null;
            if (!Practice) WaveTrack(strip);
            // Status names and hit boxes stay above the progress crest.
            bar.SetAsLastSibling();
            Gear(bar,1543,31);
            _topBar=bar;
            _strip=strip;
            if (live) PotionBelt(bar);
            else if (_run.Phase is "draw" or "prepare")
                PotionInventory(bar,BeltX,BeltY,BeltPitch);
            PinHud(bar);
            PinHud(strip);
            // Keep icons directly under RelicStrip so inspection and proc FX share a target.
            _iconCount=_run.Relics.Count;
            int n=0;
            foreach(int id in _run.Relics)
            {
                int firstLayer=strip.childCount;
                float x=RelicStart+RelicPitch*n++;
                int grade=RelicGrade(id);
                string color=GradeColors[grade];
                Pic(strip,null,x,53,54,46,"#160E22D6");
                Pic(strip,null,x,77,39,3,color);
                var relic=Pic(strip,Icon(id),x,53,RelicSide,RelicSide);
                _relicIcons[id]=relic;
                string info=OwnedRelicInfo(id,grade);
                Tip(relic,()=>info);
                for (int i=firstLayer;i<strip.childCount;i++)
                {
                    var child=(RectTransform)strip.GetChild(i);
                    child.anchorMin=child.anchorMax=new Vector2(0,.5f);
                    child.anchoredPosition+=Vector2.right*800;
                }
            }
            ActiveSynergies();
            InvaderPortraits();
            if (_run.Wave%10==9 && _run.Phase!="offer")
            {
                var warning=Pic(_controls,null,1358,160,425,46,"#310F24DC");
                Label(warning,$"다음 라운드에 {BossRole(_run.Wave+1)} 등장",212,23,408,41,21,"#FFCB80");
            }
            if (live)
            {
                _stage=Label(_controls,"",800,849,552,55,23,Gold);
                _stage.outlineWidth=.28f;
                _stage.outlineColor=Ink("#100B19");
            }
            _refreshAt=0;
        }

        private void Stats()
        {
            if (_refreshAt>Time.unscaledTime) return;
            _refreshAt=Time.unscaledTime+.08f;
            if (_shownMana!=_run.Mana)
            {
                _shownMana=_run.Mana;
                _mana.text=_shownMana.ToString();
            }
            int living=_run.Survivors;
            if (_shownSurvivors!=living)
            {
                _shownSurvivors=living;
                _survivorCount.SetText("아군 {0}마리",living);
            }
            if (_run.Phase=="battle")
            {
                UpdateInvaders();
                if (_shownPause!=_paused || _shownCrown!=_run.CrownActive)
                {
                    _shownPause=_paused;
                    _shownCrown=_run.CrownActive;
                    _stage.text=_paused ? "일시 정지" : _shownCrown ? $"왕관    공격력 ×{_data.CrownAttack:0.#}" : "";
                }
                int gain=_run.Mana-_battleStart;
                if (_shownGain!=gain)
                {
                    _shownGain=gain;
                    _income.text=gain>0 ? $"+{gain}" : "";
                }
                return;
            }
            if (_run.Phase!="prepare") return;
            if (_income && !ShowingInterest) _income.enabled=false;
            for (int i=0;i<5;i++) _current[i]=_maximum[i]=0;
            foreach(var u in _run.Units)
            {
                if (!u.Ally || u.Hp<=0) continue;
                _current[u.Clan]+=u.Hp; _maximum[u.Clan]+=u.MaxHp;
                _current[4]+=u.Hp; _maximum[4]+=u.MaxHp;
            }
            for(int i=0;i<5;i++)
                _bars[i].localScale=new Vector3(_maximum[i]==0 ? 0 : (float)_current[i]/_maximum[i],1,1);
        }
    }
}
