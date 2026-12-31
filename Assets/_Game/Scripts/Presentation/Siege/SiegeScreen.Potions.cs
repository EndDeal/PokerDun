using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private const int BeltSize=3;
        private const int BeltX=375, BeltY=41, BeltPitch=82;
        private RectTransform _belt;
        private readonly SiegeButton[] _bottles=new SiegeButton[BeltSize];
        private readonly Image[] _bottleArt=new Image[BeltSize];
        private readonly TextMeshProUGUI[] _timerText=new TextMeshProUGUI[BeltSize];
        private readonly SiegePotion[] _slotEffects=new SiegePotion[BeltSize];
        private readonly int[] _tenths=new int[BeltSize];
        private static readonly string[] Hotkeys={"Q","W","E"};
        private static readonly string[] BottleNames={"빈칸","수호 물약","치유 물약","화염 물약","번개 물약","산성 물약","빙결 물약"};
        private static readonly string[] BottleColors={"#9789AC","#9DCFEC","#66F0BA","#FF9765","#FFE076","#B0ED71","#96EEFF"};

        private static string PotionName(SiegePotion kind) => BottleNames[(int)kind];
        private static string PotionTint(SiegePotion kind) => BottleColors[(int)kind];

        private string PotionSummary(SiegePotion kind) => kind switch
        {
            SiegePotion.Guard=>$"{_data.PotionSeconds:0.#}초간 받는 피해 -{Percent(_data.PotionReduction)}%",
            SiegePotion.Heal=>$"아군 전체 HP {Percent(_data.PotionHeal)}% 회복",
            SiegePotion.Fire=>$"최대 HP 1위에 {Percent(_data.PotionFire)}% 피해",
            SiegePotion.Lightning=>$"적 {_data.LightningTargets}명 HP -{Percent(_data.PotionLightning)}%",
            SiegePotion.Acid=>$"적 전체 HP -{Percent(_data.PotionAcid)}%",
            SiegePotion.Frost=>$"적 전체 {_data.FrostSeconds:0.#}초간 빙결",
            _=>"보부상에서 구매"
        };

        private string PotionHint(SiegePotion kind)
        {
            string extra=kind switch
            {
                SiegePotion.Fire=>"최대 HP가 가장 큰 적",
                SiegePotion.Lightning=>$"남은 HP가 많은 적 {_data.LightningTargets}명",
                SiegePotion.Acid=>"적 전체",
                _=>null
            };
            string title=$"<color={PotionTint(kind)}>{PotionName(kind)}</color>   ";
            if (extra!=null)
            {
                double amount=kind switch
                {
                    SiegePotion.Fire=>_data.PotionFire, SiegePotion.Acid=>_data.PotionAcid, _=>_data.PotionLightning
                };
                return title+(_run.IsMarket ? "\n" : "")+extra+$"\n최대 HP의 {Percent(amount)}% 피해\n엘리트와 보스 피해 {Percent(_data.PotionBossScale)}% 적용";
            }
            return title+"\n"+PotionSummary(kind);
        }

        private Image Bottle(RectTransform parent,SiegePotion kind,float x,float y,float size)
        {
            if (kind==SiegePotion.None) return null;
            // The original strips have different transparent margins and a detached floor shadow.
            string key="Potion"+kind;
            string icon=key+"Icon";
            if (!_sprites.TryGetValue(icon,out var sprite))
            {
                Rect region=kind switch
                {
                    SiegePotion.Fire=>new Rect(7,10,34,34),
                    SiegePotion.Lightning=>new Rect(7,11,35,35),
                    SiegePotion.Acid=>new Rect(9,12,30,30),
                    SiegePotion.Frost=>new Rect(6,10,36,36),
                    _=>new Rect(12,12,24,24)
                };
                _sprites[icon]=sprite=Sprite.Create(Art(key).texture,region,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            var image=Pic(parent,null,x,y,size,size).GetComponent<Image>();
            image.name=key;
            image.sprite=sprite;
            return image;
        }

        private void PotionInventory(RectTransform parent,float x,float y,int pitch)
        {
            var group=Node(parent,"InventoryBottles",x,y,pitch*3,pitch);
            for (int i=0;i<BeltSize;i++)
            {
                var kind=_run.PotionAt(i);
                int size=pitch-5;
                var cell=Pic(group,null,(i+.5f)*pitch,pitch*.5f,size,size,kind==SiegePotion.None ? "#3B3045B0" : "#987251");
                Pic(cell,null,size*.5f,size*.5f,size-4,size-4,"#1A1428");
                if (kind==SiegePotion.None)
                    Pic(cell,null,size*.5f,size*.5f,10,10,"#635373").localRotation=Quaternion.Euler(0,0,45);
                else
                {
                    Bottle(cell,kind,size*.5f,size*.5f,size-10);
                    Tip(cell,()=>PotionHint(kind),kind:_run.IsMarket ? TipKind.MarketPotion : TipKind.Normal);
                }
            }
        }

        private void PotionBelt(RectTransform bar)
        {
            _belt=Node(bar,"PotionBelt",BeltX,BeltY,BeltPitch*BeltSize,BeltPitch);
            const int size=BeltPitch-5;
            for(int i=0;i<BeltSize;i++)
            {
                int slot=i;
                var kind=_run.PotionAt(slot);
                var box=Pic(_belt,"Button",BeltPitch*(i+.5f),BeltPitch*.5f,size,size);
                Click(box,"PotionSlot"+i,()=>DrinkPotion(slot),false);
                _bottles[i]=box.GetComponent<SiegeButton>();
                _tenths[i]=-1;
                _bottleArt[i]=Bottle(box,kind,size*.5f,size*.5f,size-24);
                _timerText[i]=Label(box,"",size*.5f,size*.5f,size-8,44,24,Lilac);
                var line=Pic(box,null,size*.5f,size-5,size-20,4,Gold);
                line.gameObject.SetActive(false);
                Tip(box,()=>BeltHint(slot),kind:TipKind.BattlePotion,underline:line);
                // Separate slots are outside the start button. Do not lose the opening boss warning to its click guard.
                _bottles[i].EarliestPress=Time.unscaledTime;
                _bottles[i].InspectOnHold=true;
                if (_desktop)
                {
                    var cap=Pic(box,null,size-12,size-12,24,24,"#140D22ED");
                    Label(cap,Hotkeys[i],12,12,24,24,18,Gold);
                }
            }
            RefreshPotion();
        }

        private string BeltHint(int slot)
        {
            var item=_run.PotionAt(slot);
            var effect=_slotEffects[slot];
            if (effect!=SiegePotion.None)
                return $"<color={PotionTint(effect)}>{PotionName(effect)} 적용 중</color>\n{PotionSummary(effect)}";
            if (item==SiegePotion.Guard && _run.PotionSecondsLeft>0 ||
                item==SiegePotion.Frost && _run.FrostSecondsLeft>0)
                return PotionHint(item)+"\n효과가 끝난 뒤 사용 가능";
            if (item==SiegePotion.Heal && !_run.CanUsePotionAt(slot))
                return PotionHint(item)+"\n아군이 다친 뒤 사용 가능";
            return PotionHint(item);
        }

        private void RefreshPotion()
        {
            if (!_belt || _run.Phase!="battle") return;
            for(int i=0;i<BeltSize;i++)
            {
                var button=_bottles[i];
                bool enabled=!_settings && !_guide && !_paused && _run.CanUsePotionAt(i);
                if (button.interactable!=enabled) button.interactable=enabled;
                double left=_slotEffects[i] switch
                {
                    SiegePotion.Guard=>_run.PotionSecondsLeft,
                    SiegePotion.Frost=>_run.FrostSecondsLeft,
                    _=>0
                };
                int tenths=Mathf.CeilToInt((float)left*10);
                if (_tenths[i]==tenths) continue;
                _tenths[i]=tenths;
                bool empty=_run.PotionAt(i)==SiegePotion.None;
                if (_bottleArt[i]) _bottleArt[i].enabled=!empty;
                var label=_timerText[i];
                label.text=tenths>0 ? $"{tenths/10f:0.0}" : empty ? "-" : "";
                label.color=Ink(tenths>0 ? PotionTint(_slotEffects[i]) : "#867594");
                if(tenths==0) _slotEffects[i]=SiegePotion.None;
            }
        }

        private void DrinkPotion(int slot)
        {
            if (!_belt || _paused || _guide || _settings) return;
            var kind=_run.PotionAt(slot);
            if (!_run.UsePotion(slot)) return;
            _slotEffects[slot]=kind;
            _tenths[slot]=-1;
            HideTip();
            RefreshPotion();
            var pulse=Pic(_effects,null,411,200,294,53,"#170F25EB");
            Label(pulse,PotionName(kind),147,27,264,46,26,PotionTint(kind));
            Float(pulse,.74f,30);
        }
    }
}
