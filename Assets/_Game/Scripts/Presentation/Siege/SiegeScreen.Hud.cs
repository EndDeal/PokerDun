using System.Linq;
using PokerDungeon.Domain.Siege;
using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private int _battleStart;
        private TextMeshProUGUI _income, _stage;
        private RectTransform _lifeBar;
        private readonly RectTransform[] _bars = new RectTransform[5];
        private readonly int[] _current = new int[5], _maximum = new int[5];
        private AudioSource _audio;
        private AudioClip _clickSound, _strikeSound, _summonSound, _guardSound, _rankCrash;
        private float _lastImpact;
        private bool _sound;
        private float _refreshAt;

        private void SetupSound()
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 0;
            _clickSound = AudioClip.Create("Card flick",2205,1,44100,false);
            var random = new System.Random(19);
            var noise = new float[2205];
            for(int i=1;i<noise.Length;i++)
                noise[i]=.7f*noise[i-1]+(float)(random.NextDouble()-.5)*.14f*Mathf.Exp(-i/390f);
            _clickSound.SetData(noise,0);
            _strikeSound = Thump(random, .11f, .25f, 145);
            _summonSound = Thump(random, .34f, .33f, 96);
            // Short, inharmonic metal impact with a fast attack and a damped tail.
            var ping = new float[11025];
            for (int i = 0; i < ping.Length; i++)
            {
                float t = i / 44100f;
                float ring = Mathf.Sin(2 * Mathf.PI * 1140 * t) + .48f * Mathf.Sin(2 * Mathf.PI * 2631 * t)
                    + .22f * Mathf.Sin(2 * Mathf.PI * 3883 * t);
                ping[i] = .14f * ring * Mathf.Min(1, t * 1000) * Mathf.Exp(-24 * t);
            }
            _guardSound = AudioClip.Create("Shield impact", ping.Length, 1, 44100, false);
            _guardSound.SetData(ping, 0);
            // An isolated low impact with a short noise tail. Independent of combat and shuffle seeds.
            _rankCrash=AudioClip.Create("Royal impact",30870,1,44100,false);
            var samples=new float[_rankCrash.samples];
            float rumble=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/44100f;
                float n=(float)random.NextDouble()*2-1;
                rumble=.945f*rumble+.055f*n;
                float slam=Mathf.Sin(6.283f*(45*t+3*(1-Mathf.Exp(-27*t))));
                samples[i]=(.32f*slam*Mathf.Exp(-7*t)+(.7f*rumble+.11f*n)*Mathf.Exp(-5*t))
                    *Mathf.Min(t*700,1)*Mathf.Min(1,(samples.Length-i)/1102f);
            }
            _rankCrash.SetData(samples,0);
        }

        private static AudioClip Thump(System.Random random,float seconds,float volume,float freq)
        {
            int n=(int)(44100*seconds);
            var clip=AudioClip.Create("Impact",n,1,44100,false);
            var samples=new float[n];
            for(int i=0; i<n; i++)
            {
                float t=(float)i/n;
                float click=(float)(random.NextDouble()-.5)*Mathf.Exp(-17*t);
                float body=Mathf.Sin(6.283f*freq*seconds*(t-.32f*t*t));
                samples[i]=(body+click)*volume*Mathf.Exp(-6*t);
            }
            clip.SetData(samples,0);
            return clip;
        }

        private void PlayImpact(bool summon)
        {
            if (!_sound || !summon && Time.unscaledTime<_lastImpact+.125f) return;
            _lastImpact=Time.unscaledTime;
            _audio.PlayOneShot(summon ? _summonSound : _strikeSound);
        }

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
            if (!price) Label(badge,"보유 마력",57,center,114,40,22,"#D5C5EF");
            Pic(badge,"Mana",prefix+side/2,center,side,side,affordable ? "#FFFFFF" : "#AC95A0");
            var value=Label(badge,amount.ToString(),half+prefix*.5f+side*.56f,center,half*2-prefix-side-3,badge.sizeDelta.y,
                size,affordable ? "#B3F3FF" : "#FFACA9");
            value.name=price ? "ManaCost" : "ManaBalance";
            value.alignment=TextAlignmentOptions.MidlineLeft;
            if (!price)
            {
                var hit=Pic(badge,null,half,center,half*2,54,"#00000001");
                Tip(hit,()=>"보유 마력\n용사 처치와 유물로 획득\n유물과 물약 구매, 강화와 회복에 사용");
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
            int index=wave-1;
            if (_waveTips[index]!=null) return _waveTips[index];
            var enemies=_data.Layouts[index].Select(SiegeBalance.EnemyKey)
                .GroupBy(key=>key).OrderByDescending(group=>group.Key=="king")
                .Select(group=>$"{UnitName(EnemyEntry(group.Key,wave))} ×{group.Count()}").ToArray();
            string title=wave%10==0 ? BossRole(wave) : Waves[index];
            if (wave%5==0) title+="  보부상";
            string line=string.Join("    ",enemies.Take(2));
            if (enemies.Length>2) line+="\n"+string.Join("    ",enemies.Skip(2));
            return _waveTips[index]=$"<color={Gold}>{wave}웨이브  {title}</color>\n"+line;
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
        private void Crest(RectTransform parent, float x,float y,int w,int h)
        {
            var badge=Node(parent,"Crest",x,y,w,h);
            void Cut(int inset,string ink)
            {
                Pic(badge,null,w/2f,h/2f,w-18-2*inset,h-2*inset,ink);
                Pic(badge,null,w/2f,h/2f,w-8-2*inset,h-8-2*inset,ink);
                Pic(badge,null,w/2f,h/2f,w-2*inset,h-18-2*inset,ink);
            }
            Cut(0,"#0D0B18");
            Cut(2,"#966F4A");
            Cut(4,"#191426");
            Pic(badge,null,w/2f,h-3,w-52,2,"#D5A565");
        }

        private void WaveTrack(RectTransform strip)
        {
            const int step=52;
            var row=Node(strip,"WaveTrack",800,25,550,52);
            Crest(row,275,13,562,66);
            Pic(row,null,260,23,468,3,"#5A465E");
            int start=(_run.Wave-1)/10*10;
            float length=(_run.Wave-start-1)*step;
            if (length>0) Pic(row,null,26+length/2,23,length,3,"#D89C54");
            for(int i=0;i<10;i++)
            {
                int wave=start+i+1;
                float x=26+i*step;
                bool current=wave==_run.Wave, past=wave<_run.Wave, elite=i==9;
                bool market=i==4;
                string color=current ? "#FFE298" : past ? "#C19259" : elite ? "#FF807E" : market ? "#81DBC8" : "#756984";
                float side=current ? 22 : elite || market ? 17 : 13;
                if (current) Halo(row,x,23,77,52,"#FFB548BA");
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
                string ink=boss ? "#FFC979" : "#A6858A";
                Pic(slot,null,43,39,64,61,ink);
                Pic(slot,null,43,39,69,52,ink);
                Pic(slot,null,43,39,60,57,"#20192C");
                Pic(slot,null,43,39,65,48,"#20192C");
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

        private void Hud()
        {
            bool live=_run.Phase=="battle";
            var bar=Node(_controls,"StatusCrests",800,28,1600,56);
            Crest(bar,126,36,234,68);
            Crest(bar,800,28,572,74);
            Crest(bar,1268,32,274,60);
            Crest(bar,1543,32,76,62);
            _hp=Label(bar,"",126,24,216,35,22,"#FFB0B8");
            _lifeBar=Gauge(bar,126,49,190,"#F06788");
            Label(bar,$"WAVE  {_run.Wave:00} / {_data.Layouts.Length}",673,28,227,46,24,Gold,true);
            Pic(bar,null,790,28,2,21,"#655070");
            Label(bar,(_run.Wave%10==0 ? BossRole(_run.Wave)+"  " : "")+Waves[_run.Wave-1],935,28,276,44,24);
            WaveTarget(bar,800,28,516,_run.Wave);
            _mana=ManaLabel(bar,1268,28,_run.Mana);
            _income=null;
            if (live || ShowingInterest)
            {
                _income=Label(bar,live ? "" : $"이자 +{_run.InterestEarned}",1447,28,98,41,20,"#9EF0C2");
                _income.name=live ? "BattleIncome" : "InterestIncome";
            }

            var strip=Node(_controls,"RelicStrip",800,83,1600,54);
            WaveTrack(strip);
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
            // Keep the middle clear of relics even when all sixteen slots are full.
            _iconCount=_run.Relics.Count;
            int n=0;
            foreach(int id in _run.Relics)
            {
                int firstLayer=strip.childCount;
                bool right=n>=8;
                float x=(right ? 1151 : 39)+58*(n++%8);
                int grade=RelicGrade(id);
                string color=GradeColors[grade];
                Pic(strip,null,x,52,52,44,"#100D1CB5");
                Pic(strip,null,x,74,35,3,color);
                var relic=Pic(strip,Icon(id),x,51,50,50);
                _relicIcons[id]=relic;
                string info=OwnedRelicInfo(id,grade);
                Tip(relic,()=>info);
                for (int i=firstLayer;i<strip.childCount;i++)
                {
                    var child=(RectTransform)strip.GetChild(i);
                    child.anchorMin=child.anchorMax=new Vector2(right ? 1 : 0,.5f);
                    child.anchoredPosition+=Vector2.right*(right ? -800 : 800);
                }
            }
            ActiveSynergies();
            InvaderPortraits();
            if (_run.Wave%10==9 && _run.Phase!="offer")
            {
                var warning=Pic(_controls,null,1358,147,425,46,"#310F24DC");
                Label(warning,$"다음 웨이브에 {BossRole(_run.Wave+1)} 등장",212,23,408,41,21,"#FFCB80");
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
            _mana.text=_run.Mana.ToString();
            _hp.text=$"마왕성  {_run.CastleHp} / 100";
            _lifeBar.localScale=new Vector3(_run.CastleHp/100f,1,1);
            if (_run.Phase=="battle")
            {
                UpdateInvaders();
                _stage.text=_paused ? "일시 정지" : _run.CrownActive ? $"왕관    공격력 ×{_data.CrownAttack:0.#}" : "";
                _income.text=_run.Mana>_battleStart ? $"+{_run.Mana-_battleStart}" : "";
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
