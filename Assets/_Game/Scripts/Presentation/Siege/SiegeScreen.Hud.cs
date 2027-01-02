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
        private TextMeshProUGUI _armyPercent;
        private RectTransform _armyHealth, _manaTitle, _manaCrystal;
        private int _shownHealth, _shownMana, _shownGain;
        private bool _shownPause, _shownCrown;
        private readonly RectTransform[] _bars = new RectTransform[5];
        private readonly int[] _current = new int[5], _maximum = new int[5];
        private float _refreshAt;

        private static string Icon(int id) => "Relics/"+(id is >=40 and <=43 ? "Suit"+(id-40) : id.ToString());

        private RectTransform Gauge(RectTransform p,float x,float y,float width,string color,float height=10)
        {
            var track = Pic(p,null,x,y,width,height,"#0C0A15");
            var bar = Pic(track,null,width/2,height/2,width,height-1,color);
            bar.pivot = new Vector2(0,.5f);
            bar.anchoredPosition = new Vector2(-width/2,0);
            return bar;
        }

        private TextMeshProUGUI ManaLabel(RectTransform p,float x,float y,int amount,bool price=false,bool affordable=true)
        {
            if (price)
            {
                var badge=Node(p,"Price",x,y,86,36);
                Pic(badge,"Mana",14,18,28,28,affordable ? "#FFFFFF" : "#AC95A0");
                var cost=Label(badge,amount.ToString(),58.68f,18,55,36,24,affordable ? "#B3F3FF" : "#FFACA9");
                cost.name="ManaCost";
                cost.alignment=TextAlignmentOptions.MidlineLeft;
                return cost;
            }
            var purse=Node(p,"Purse",x,y,250,54);
            var title=Label(purse,"마력",125,27,80,40,24,"#E4D6EB");
            title.alignment=TextAlignmentOptions.Midline;
            _manaTitle=title.rectTransform;
            _manaTitle.sizeDelta=new Vector2(Mathf.Ceil(title.GetPreferredValues(title.text).x)+6,40);
            _manaCrystal=Pic(purse,"Mana",125,27,33,33);
            var value=Label(purse,amount.ToString(),125,27,100,40,24,"#B3F3FF");
            value.name="ManaBalance";
            value.alignment=TextAlignmentOptions.Midline;
            CenterMana(value);
            var hit=Pic(purse,null,125,27,250,54,"#00000001");
            Tip(hit,()=>"마력\n적을 쓰러뜨리거나 유물로 얻어요.\n구매, 강화, 회복에 써요.");
            return value;
        }

        private void CenterMana(TextMeshProUGUI value)
        {
            float title=_manaTitle.sizeDelta.x-6;
            float digits=Mathf.Ceil(value.GetPreferredValues(value.text).x);
            float side=_manaCrystal.sizeDelta.x;
            float half=(title+15+side+7+digits)*.5f;
            _manaTitle.anchoredPosition=Vector2.right*(title*.5f-half);
            _manaCrystal.anchoredPosition=Vector2.right*(title+15+side*.5f-half);
            value.rectTransform.anchoredPosition=Vector2.right*(half-digits*.5f);
            value.rectTransform.sizeDelta=new Vector2(digits+6,40);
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

        private void WaveTarget(RectTransform parent,float x,float y,float width,int wave,float height=39)
        {
            var hit=Pic(parent,null,x,y,width,height,"#00000001");
            hit.name="WaveInfo"+wave;
            var line=Pic(hit,null,width/2,height-3,Mathf.Min(width-12,160),3,Gold);
            line.name="WaveLine";
            line.gameObject.SetActive(false);
            Tip(hit,()=>WaveTip(wave),kind:TipKind.Wave,underline:line);
        }

        // Short stepped brass edges echo the pixel-art battlements. Keep the sky between groups.
        private static RectTransform Crest(RectTransform parent,float x,float y,int w,int h,Inlay part)
        {
            var crest=Node(parent,"Crest",x,y,w,h);
            SiegeHudInlay.Attach(crest,part);
            return crest;
        }

        private const float RelicStart=40, RelicPitch=60, RelicSide=52;

        // The ten targets occupy the lower half of the round crest, above the inventory.
        private void WaveTrack(RectTransform strip)
        {
            const int step=52;
            const float mid=19.5f;
            var row=Node(strip,"WaveTrack",800,3.5f,550,39);
            Pic(row,null,260,mid,468,3,"#68536A");
            int start=(_run.Wave-1)/10*10;
            float length=(_run.Wave-start-1)*step;
            if (length>0) Pic(row,null,26+length/2,mid,length,3,"#D89C54");
            for(int i=0;i<10;i++)
            {
                int wave=start+i+1;
                float x=26+i*step;
                bool current=wave==_run.Wave, past=wave<_run.Wave, elite=i==9;
                bool market=i==4;
                string color=current ? "#FFE298" : past ? "#D59854" : elite ? "#FF807E" : market ? "#81DBC8" : "#89748E";
                float side=current ? 22 : elite || market ? 17 : 13;
                if (current) Pic(row,null,x,mid-10,18,15,"#8C3D50");
                void Gem(float size,string tone) =>
                    Pic(row,null,x,mid,size*.8f,size*.8f,tone).localRotation=Quaternion.Euler(0,0,45);
                Gem(side+4,"#150D22");
                Gem(side,color);
                if (!past) Gem(side-6,current ? "#F4AC44" : "#22172E");
                if (current) Gem(8,"#FFF7CA");
                if (elite)
                {
                    Pic(row,Icon(9),x+34,mid,27,27,_run.Wave>=wave-1 ? "#FFFFFF" : "#FFAC95").name="EliteWave";
                    WaveTarget(row,x+15,mid,step+30,wave);
                }
                else WaveTarget(row,x,mid,step,wave);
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
            var bar=Node(_controls,"StatusCrests",800,BeltY,1600,2*BeltY);
            const int height=BeltPitch-5;
            var army=Crest(bar,126,BeltY,234,height,Inlay.Army);
            var round=Crest(bar,800,BeltY,572,height,Inlay.Round);
            Crest(bar,1268,BeltY,274,height,Inlay.Purse);
            Crest(bar,1543,BeltY,76,height,Inlay.Gear);
            const float healthY=height*.5f;
            Label(army,"♥",28,healthY,34,40,30,Tints[0]).name="ArmyHeart";
            _armyHealth=Gauge(army,100,healthY,102,"#76EDB2",14);
            _armyHealth.name="ArmyHealth";
            _armyPercent=Label(army,"",189,healthY,68,40,24,White);
            _armyPercent.name="ArmyPercent";
            _shownHealth=-1;
            _shownMana=_run.Mana;
            _shownGain=0;
            _shownPause=_shownCrown=false;
            if (!Practice)
            {
                Pic(round,null,286,56,556,36,"#1B1329");
                Pic(round,null,286,37.5f,556,1.6f,"#725036");
            }
            float titleY=Practice ? BeltY : 21.5f;
            Label(bar,Practice ? "연습 전투" : $"라운드  {_run.Wave:00} / {_data.Layouts.Length}",673,titleY,227,35,24,Gold,true);
            Label(bar,Practice ? "엘리트   성왕" : (_run.Wave%10==0 ? BossRole(_run.Wave)+"  " : "")+Waves[_run.Wave-1],935,titleY,276,35,24);
            WaveTarget(bar,800,titleY,516,_run.Wave,Practice ? 64 : 37);
            _mana=ManaLabel(bar,1268,BeltY,_run.Mana);
            _income=null;
            if (live || ShowingInterest)
            {
                _income=Label(bar,live ? "" : $"이자 +{_run.InterestEarned}",IncomeX,BeltY,92,41,20,"#9EF0C2");
                _income.name=live ? "BattleIncome" : "InterestIncome";
            }

            var strip=Node(_controls,"RelicStrip",800,83,1600,54);
            if (!Practice) WaveTrack(strip);
            Gear(bar,1543,BeltY);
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
            DisplayEncounterEffects();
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
                CenterMana(_mana);
            }
            // Only living allies contribute to both sides of the health ratio.
            bool preparing=_run.Phase=="prepare";
            if (preparing)
                for (int i=0;i<4;i++) _current[i]=_maximum[i]=0;
            int hp=0, max=0;
            var units=_run.Units;
            for (int i=0;i<units.Count;i++)
            {
                var unit=units[i];
                if (!unit.Ally || unit.Hp<=0) continue;
                hp+=unit.Hp;
                max+=unit.MaxHp;
                if (!preparing) continue;
                _current[unit.Clan]+=unit.Hp;
                _maximum[unit.Clan]+=unit.MaxHp;
            }
            _current[4]=hp;
            _maximum[4]=max;
            float ratio=max==0 ? 0 : Mathf.Clamp01((float)hp/max);
            // A zero bar before the first summon reads like a defeat. Keep it for a real wipe.
            var crest=_armyPercent.transform.parent.gameObject;
            bool showArmy=hp>0 || _run.Wave!=1 || _run.Phase is "prepare" or "battle" or "lost" or "revive";
            if (crest.activeSelf!=showArmy) crest.SetActive(showArmy);
            if (_armyHealth.localScale.x!=ratio) _armyHealth.localScale=new Vector3(ratio,1,1);
            // Reserve 0% for an empty army and 100% for genuinely full health.
            int percent=hp==0 ? 0 : hp>=max ? 100 : Mathf.Clamp((int)((100L*hp+max/2)/max),1,99);
            if (_shownHealth!=percent)
            {
                _shownHealth=percent;
                _armyPercent.SetText("{0}%",percent);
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
            if (!preparing) return;
            if (_income && !ShowingInterest) _income.enabled=false;
            for(int i=0;i<5;i++)
                _bars[i].localScale=new Vector3(_maximum[i]==0 ? 0 : (float)_current[i]/_maximum[i],1,1);
        }
    }
}
