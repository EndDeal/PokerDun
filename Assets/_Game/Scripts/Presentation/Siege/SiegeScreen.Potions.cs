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
        private static readonly string[] BottleNames={"빈칸","수호 물약","치유 물약","화염 물약","번개 물약","산성 물약","빙결 물약","격노 물약","재생 물약"};
        private static readonly string[] BottleColors={"#9789AC","#9DCFEC","#66F0BA","#FF9765","#FFE076","#B0ED71","#96EEFF","#FF8774","#6EFBD1"};

        private static string PotionName(SiegePotion kind) =>
            SiegeRun.IsSpecial(kind) ? SpecialName(kind) : BottleNames[(int)kind];
        private static string PotionTint(SiegePotion kind) =>
            SiegeRun.IsSpecial(kind) ? SpecialTint(kind) : BottleColors[(int)kind];

        private string PotionSummary(SiegePotion kind) => kind switch
        {
            SiegePotion.Guard=>$"{_data.PotionSeconds:0.#}초간 받는 피해 {Percent(_data.PotionReduction)}% 감소",
            SiegePotion.Heal=>$"아군 모두\n최대 체력의 {Percent(_data.PotionHeal)}% 회복",
            SiegePotion.Fire=>$"최대 체력이 가장 높은 적\n최대 체력의 {Percent(_data.PotionFire)}% 피해",
            SiegePotion.Lightning=>$"남은 체력이 많은 적 {_data.LightningTargets}명\n최대 체력의 {Percent(_data.PotionLightning)}% 피해",
            SiegePotion.Acid=>$"적 전체에 최대 체력의 {Percent(_data.PotionAcid)}% 피해",
            SiegePotion.Frost=>$"{_data.FrostSeconds:0.#}초간 적 전체 빙결",
            SiegePotion.Rage=>$"{_data.RageSeconds}초간 아군 공격력 +{Percent(_data.RageBonus)}%",
            SiegePotion.Regen=>$"{_data.RegenSeconds}초간 매초 아군 모두\n최대 체력의 {Percent(_data.RegenHeal)}% 회복",
            _=>"보부상에서 구매"
        };

        private string PotionHint(SiegePotion kind)
        {
            if (SiegeRun.IsSpecial(kind))
            {
                string timing=_run?.SpecialsBlocked==true ? $"특수 카드 봉인 · {_run.SpecialSealRounds}R 남음" :
                    "다섯 장 공개 후 사용";
                return $"<color={SpecialTint(kind)}>{SpecialName(kind)}</color>   특수 카드\n{SpecialEffect(kind)}\n{timing}";
            }
            string extra=kind switch
            {
                SiegePotion.Fire=>"최대 체력이 가장 높은 적",
                SiegePotion.Lightning=>$"남은 체력이 많은 적 {_data.LightningTargets}명",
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
                return title+(_run.IsMarket ? "\n" : "")+extra+$"\n최대 체력의 {Percent(amount)}% 피해\n엘리트·보스는 피해 {Percent(_data.PotionBossScale)}%만 받음";
            }
            return title+"\n"+PotionSummary(kind);
        }

        private Image Bottle(RectTransform parent,SiegePotion kind,float x,float y,float size)
        {
            if (kind==SiegePotion.None) return null;
            if (SiegeRun.IsSpecial(kind))
            {
                var card=Pic(parent,"Face",x,y,size*.81f,size,SpecialTint(kind));
                card.name="Special"+kind;
                var glyph=Node(card,"Emblem",size*.405f,size*.5f,size*.75f,size*.75f);
                var specialIcon=glyph.gameObject.AddComponent<SiegeSpecialIcon>();
                specialIcon.raycastTarget=false;
                specialIcon.Item=kind;
                return card.GetComponent<Image>();
            }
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
                    SiegePotion.Rage or SiegePotion.Regen=>new Rect(6,6,36,36),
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
            if (!_run.IsMarket) _belt=group;
            if (_run.Phase=="prepare") { PreparePotionBelt(); return; }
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
                    if (_run.IsMarket) EnableSale(cell,i,kind);
                    else Tip(cell,()=>PotionHint(kind));
                }
            }
        }

        // The status bar survives the fifth reveal. Replace only its read-only bottle cells.
        private void PreparePotionBelt()
        {
            if (!_belt) return;
            Clear(_belt);
            const int size=BeltPitch-5;
            for (int i=0;i<BeltSize;i++)
            {
                int slot=i;
                var kind=_run.PotionAt(slot);
                var box=Pic(_belt,"Button",BeltPitch*(slot+.5f),BeltPitch*.5f,size,size);
                bool special=SiegeRun.IsSpecial(kind);
                Click(box,"PotionSlot"+slot,()=>PressBottle(slot),kind!=SiegePotion.None && !special);
                _bottles[slot]=box.GetComponent<SiegeButton>();
                if (kind==SiegePotion.None) continue;
                Bottle(box,kind,size*.5f,27,46);
                Pic(box,null,size*.5f,60,size-10,24,"#140D22ED");
                if (special)
                {
                    Label(box,"특수",size*.5f,60,size-12,25,19,SpecialTint(kind));
                    Tip(box,()=>PotionHint(kind),kind:TipKind.BattlePotion);
                    continue;
                }
                _timerText[slot]=Label(box,"",size*.5f,60,size-12,25,19);
                if (_desktop)
                {
                    var cap=Pic(box,null,size-13,14,23,23,"#140D22ED");
                    Label(cap,Hotkeys[slot],11,11,23,23,18,Gold);
                }
                Tip(box,()=>PotionHint(kind)+"\n전투 시작 시 사용"+(_run.IsPotionReserved(slot) ?
                    "   다시 눌러 취소" : "   눌러서 예약")+"\n효과가 없으면 소모 안 함",kind:TipKind.BattlePotion);
                _bottles[slot].InspectOnHold=true;
                ShowReservation(slot);
            }
        }

        private void ShowReservation(int slot)
        {
            bool selected=_run.IsPotionReserved(slot);
            _timerText[slot].text=selected ? "예약" : "수동";
            _timerText[slot].color=Ink(selected ? Gold : Lilac);
            _bottles[slot].image.color=Ink(selected ? "#FFD364" : White);
        }

        private void PressBottle(int slot)
        {
            if (!_belt || _paused || _settings || _guide || _turnSlot>=0 || DraggingArmy ||
                SiegeRun.IsSpecial(_run.PotionAt(slot))) return;
            if (_run.Phase=="battle") { DrinkPotion(slot); return; }
            if (!_run.TogglePotionReservation(slot)) return;
            SaveProgress();
            HideTip();
            ShowReservation(slot);
            if (Practice) RefreshCoach();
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
                if (Practice && slot==0 && !_practiceDrank) _drinkMark=MarkLesson(box);
                _tenths[i]=-1;
                _bottleArt[i]=Bottle(box,kind,size*.5f,size*.5f,size-24);
                _timerText[i]=Label(box,"",size*.5f,size*.5f,size-8,44,24,Lilac);
                var line=Pic(box,null,size*.5f,size-5,size-20,4,Gold);
                line.gameObject.SetActive(false);
                Tip(box,()=>BeltHint(slot),kind:TipKind.BattlePotion,underline:line);
                // Separate slots are outside the start button. Do not lose the opening boss warning to its click guard.
                _bottles[i].EarliestPress=Time.unscaledTime;
                _bottles[i].InspectOnHold=true;
                if (_desktop && !SiegeRun.IsSpecial(kind))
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
            if (SiegeRun.IsSpecial(item)) return PotionHint(item);
            var effect=_slotEffects[slot];
            if (effect!=SiegePotion.None)
                return $"<color={PotionTint(effect)}>{PotionName(effect)} 적용 중</color>\n{PotionSummary(effect)}";
            if (_run.EffectSecondsLeft(item)>0)
                return PotionHint(item)+"\n효과가 끝나면 다시 사용 가능";
            if (item==SiegePotion.Heal && !_run.CanUsePotionAt(slot))
                return PotionHint(item)+"\n다친 아군이 있을 때만 사용 가능";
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
                double left=_run.EffectSecondsLeft(_slotEffects[i]);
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
            SaveDrink(slot);
            ShowDrink(kind,0);
            if (Practice)
            {
                _practiceDrank=true;
                if (_drinkMark) _drinkMark.gameObject.SetActive(false);
                if (_coachLine) { _coachLine.gameObject.SetActive(false); Destroy(_coachLine.gameObject); }
                PracticeLine();
            }
            _slotEffects[slot]=kind;
            _tenths[slot]=-1;
            HideTip();
            RefreshPotion();
        }

        private void ShowDrink(SiegePotion kind,int row,float gain=.26f)
        {
            Fx("Drink"+(int)kind, gain, true);
            var pulse=Pic(_effects,null,411,200+row*56,294,53,"#170F25EB");
            Label(pulse,PotionName(kind),147,27,264,46,26,PotionTint(kind));
            Float(pulse,.74f,30);
        }
    }
}
