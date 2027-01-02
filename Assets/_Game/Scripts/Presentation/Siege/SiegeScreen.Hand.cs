using System;
using System.Linq;
using PokerDungeon.Application.Siege;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private bool Highlight(string card)
        {
            if (card == null) return false;
            if (_run.Rank == 0)
                return _run.Cards.Where(c=>c!=null).Max(c=>"23456789TJQKA".IndexOf(c[0])) == "23456789TJQKA".IndexOf(card[0]);
            if (_run.Rank == 7 || _run.Rank < 4) return _run.Cards.Count(c=>c!=null && c[0]==card[0])>1;
            return true;
        }

        private void SummonMark(RectTransform face,float side)
        {
            var size=face.sizeDelta;
            var mark=Pic(face,null,size.x*.5f,size.y+4,side,side,"#FFB638");
            mark.name="SummoningSuit";
            mark.localRotation=Quaternion.Euler(0,0,45);
        }

        // Touch targets keep their two-row layout. Desktop uses one bottom strip.
        private const float ServiceScale=.75f;
        private const float HandScale=.88f;

        private void Hand()
        {
            bool draw = _run.Phase != "prepare" || _turnSlot>=0;
            float scale=_desktop ? 1 : HandScale;
            var tray=Node(_controls,"HandTray",800,900-450*scale,1600,900);
            tray.localScale=Vector3.one*scale;
            _tray=tray;
            if (draw) { DealHand(tray); return; }
            _dealing=false;
            var panel=_desktop ? DesktopPanel(tray) : TouchPanel(tray);
            if (!_desktop) _touchCards=Node(panel,"CardRow",800,55,1600,110);
            int w=_desktop ? 42 : 56;
            float h=w*1.4f;
            var sources=_run.SummonCards.ToArray();
            for (int i=0; i<5; ++i)
            {
                string card=_run.Cards[i];
                bool active=Highlight(card);
                int source=card==null ? -1 : Array.IndexOf(sources,card);
                float x=_desktop ? 80+i*57 : 64+i*72;
                float y=(_desktop ? 781 : 55)-(active ? 4 : 0);
                // Keep the frame and marker together when the summoning card rises.
                var slot=Node(_desktop ? panel : _touchCards,"PlayedCard",x,y,w,h);
                _playedCards[i]=slot;
                if (active) Pic(slot,null,w*.5f,h*.5f,w+7,h+7,"#FFDE75").name="RankBorder";
                var b=Pic(slot,"Face",w*.5f,h*.5f,w,h);
                if (source>=0) SummonMark(b,11);
                if(!active && _run.Rank>=0) b.GetComponent<UnityEngine.UI.Image>().color=Ink("#B7ACC0");
                int c=Suits.IndexOf(card[1]);
                string ink=c==0 || c==2 ? "#A72746" : "#21172E";
                Label(b,card[0]=='T' ? "10" : card[0].ToString(),w/2f,h*.29f,w-10,h*.42f,_desktop ? 19 : 25,ink);
                Label(b,Symbols[c].ToString(),w/2f,h*.69f,w-10,h*.48f,_desktop ? 22 : 29,ink);
                if(source>=0)
                {
                    string key=_run.Summons[source];
                    int grade=UnitGrade(key);
                    Tip(b,()=>$"{Symbols[c]}  {Tribes[c]}\n<color={GradeColors[grade]}>{Grades[grade]}  {UnitName(key)}</color>");
                }
                else Tip(b,()=>$"{Symbols[c]}  {Tribes[c]}");
            }
            string rank=_run.Rank < 0 ? "" : Ranks[_run.Rank];
            var results=SummonGroups();
            var groups=results.Where(g=>FromHand(g.Id)).ToArray();
            string roster=SummonBreakdown(results);
            // A single summary replaces the repeated roster. Inspect it for the individual counts.
            var summary=Pic(panel,null,_desktop ? 196 : 822,_desktop ? 849 : 55,484,106,"#00000001");
            if (_desktop) summary.localScale=Vector3.one*.66f;
            _summaryFade=summary.gameObject.AddComponent<CanvasGroup>();
            string headline="";
            bool promoted=groups.Length>0 && groups[0].Id==RainbowLens;
            if (groups.Length>0)
            {
                var first=groups[0];
                string previewKey=!_desktop && _run.MobileReviveUsed && _run.LastBattle is { Won:false } last &&
                    last.Wave==_run.Wave && last.FirstDeathKey!=null ? last.FirstDeathKey : first.Key;
                Pic(summary,"Units/"+previewKey,54,54,85,85,"#FFFFFF",0).name="SummonPreview";
                if (promoted)
                {
                    rank+="  무지개 렌즈 승급";
                    headline=Promotion(first.Key);
                }
                else
                {
                    headline=SummonLine(first.Key,first.Count);
                    if (groups.Length>1) headline+=$"   외 {groups.Length-1}종";
                }
            }
            if (_phoenixWave==_run.Wave && _run.PhoenixUsed)
            {
                roster="불사조 깃털 발동\n배치와 물약을 바꿀 수 있어요.\n"+roster;
                Label(summary,"불사조 깃털 발동",279,30,366,47,29,Gold,true);
                Label(summary,"다시 정비하세요",279,76,366,46,26);
            }
            else if (!_desktop && _run.MobileReviveUsed && _run.LastBattle is { Won:false } review &&
                review.Wave==_run.Wave && review.FirstDeathKey!=null)
            {
                Label(summary,"먼저 쓰러진 아군",279,30,366,47,26,Gold);
                Label(summary,UnitName(review.FirstDeathKey),279,76,366,46,29,White,true);
                roster=ReviewAdvice(review)+"\n"+roster;
                RetryMarker();
            }
            else
            {
                int center=groups.Length>0 ? 279 : 242;
                Label(summary,rank,center,33,361,48,promoted ? 24 : 28,RankColor(_run.Rank),true);
                Label(summary,headline,center,77,361,44,23);
            }
            Tip(summary,()=>roster);
            FormationControls(tray);
            bool wounded=_run.Units.Any(u=>u.Ally && u.Hp>0 && u.Hp<u.MaxHp);
            if (_desktop)
            {
                AttachServices(tray,wounded);
                DesktopActions(tray);
            }
            else
            {
                _touchGuide=ButtonAt(tray,"족보",1348,664,130,89,ShowGuide,true,White,27);
                _touchBase=Pic(tray,null,800,809,1600/HandScale,182,"#181224");
                AttachServices(tray,wounded);
                _touchFight=TouchAction("전투 시작",BeginBattle,!Practice || _practiced);
                if (Practice && _practiced) _practiceFight=_touchFight;
            }
        }

        private RectTransform TouchAction(string label,Action action,bool enabled=true) =>
            ButtonAt(_tray,label,1418,814,272,143,action,enabled,White,30);

        private RectTransform _resultShade;

        // Retain all service hit targets and the separate touch skip action.
        private void FocusHandResult(bool showing)
        {
            if (!_desktop && _touchBar && _touchRule)
            {
                // Keep the wide backgrounds fitted to the safe area. Let the
                // stonework show through while the summary row is empty.
                _touchBar.GetComponent<UnityEngine.UI.Image>().color=Ink(showing ? "#21193130" : "#211931");
                _touchRule.GetComponent<UnityEngine.UI.Image>().color=Ink(showing ? "#71548500" : "#715485");
            }
            if (!showing)
            {
                if (_resultShade) _resultShade.gameObject.SetActive(false);
                _resultShade=null;
                return;
            }
            if (_desktop)
            {
                _resultShade=Pic(_tray,null,800,812,1540,148,"#100D1C74");
                var close=Pic(_resultShade,"Panel",157,74,229,68,"#503853");
                Click(close,"결과 닫기",DismissResult,true);
                Label(_resultShade,"Space   닫기",157,74,221,54,29,Gold).name="DismissHand";
            }
            else
            {
                _resultShade=Pic(_tray,null,800,809,1600/HandScale,182,"#100D1C74");
                _resultShade.anchoredPosition=_touchBase.anchoredPosition;
                _resultShade.sizeDelta=_touchBase.sizeDelta;
                _touchSkip.SetAsLastSibling();
            }
            _resultShade.name="ResultShade";
        }

        private int _phoenixWave;

        private void ReturnWithFeather()
        {
            _phoenixWave=_run.Wave;
            PrepareAfterRetry();
        }

        private void PrepareAfterRetry()
        {
            _battleStart=_run.Mana;
            _readySince=Time.unscaledTime;
            _protectUntil=_readySince+.35f;
            Array.Clear(_slotEffects,0,_slotEffects.Length);
            ClearRelics();
            ResetEliteFloor();
            _nextCue.Clear();
            _nextLabel=0;
            Fx("Revive",.25f);
        }

        private void ShowGuide() { _guide=true; Redraw(); }

        private void BeginBattle()
        {
            if (_run.Phase!="prepare" || _turnSlot>=0) return;
            ClearEffects();
            _battleStart=_run.Mana;
            StartBattleCursor();
            BeginHonors();
            _run.Fight();
            SaveProgress();
            // Reserved bottles open together. Their shared cork transient adds coherently.
            int consumed=0;
            for (int slot=0;slot<BeltSize;slot++)
                if (_run.OpeningPotionAt(slot)!=SiegePotion.None) consumed++;
            for (int slot=0;slot<BeltSize;slot++)
            {
                _slotEffects[slot]=_run.OpeningPotionAt(slot);
                if (_slotEffects[slot]==SiegePotion.None) continue;
                if (Practice) _practiceDrank=true;
                ShowDrink(_slotEffects[slot],slot,.26f/consumed);
            }
            RecordDiscoveries();
            _startingBattle=true;
            try { Redraw(); }
            finally { _startingBattle=false; }
        }

        private RectTransform TouchPanel(RectTransform tray)
        {
            var panel=Node(tray,"Hand",800,664,1600,110);
            _touchBar=Pic(panel,null,800,panel.sizeDelta.y*.5f,1600/HandScale,panel.sizeDelta.y,"#211931");
            _touchRule=Pic(panel,null,800,1,1600/HandScale,2,"#715485");
            return panel;
        }

        private RectTransform DesktopPanel(RectTransform tray)
        {
            var panel=Node(tray,"Hand",800,450,1600,900);
            const int w=1544;
            Pic(panel,null,800,816,w+10,156,"#0D0918AC");
            Pic(panel,null,800,812,w,152,"#926748");
            Pic(panel,null,800,812,w-4,148,"#171126");
            Pic(panel,null,800,812,w-12,140,"#251C36");
            Pic(panel,null,350,812,2,120,"#7C608C");
            for(int i=-1;i<=1;i+=2)
            {
                float x=800+i*(w/2-8);
                Pic(panel,null,x,812,3,120,"#51364A");
                for(int j=-1;j<=1;j+=2)
                    Pic(panel,null,x,812+j*68,8,8,Gold).localRotation=Quaternion.Euler(0,0,45);
            }
            return panel;
        }

        private void DesktopActions(RectTransform tray)
        {
            const int x=1432;
            ButtonAt(tray,"족보",1370,777,112,66,ShowGuide,true,White,23);
            var action=ButtonAt(tray,"전투 시작",x,847,237,66,
                BeginBattle,!Practice || _practiced,White,23);
            if (Practice && _practiced) _practiceFight=action;
            _primary=action.GetComponent<SiegeButton>();
            RectTransform Shortcut(RectTransform button,string key)
            {
                var label=button.GetComponentInChildren<TMPro.TMP_Text>().rectTransform;
                label.anchoredPosition=Vector2.left*38;
                label.sizeDelta=new Vector2(140,35);
                var cap=Pic(button,null,193,33,59,26,"#1D132FD9");
                Label(cap,key,29,13,55,24,15);
                return cap;
            }
            _battleKeycap=Shortcut(action,"Space");
        }

        private RectTransform _pendingServices;
        private int _builtServices, _serviceMask;
        private bool _hadWounds;

        private RectTransform NewServices(RectTransform parent)
        {
            if (!_desktop) return Node(parent,"TouchServices",800,450,1600,900);
            var row=Node(parent,"Services",833,812,1250,172);
            row.localScale=Vector3.one*ServiceScale;
            return row;
        }

        // A hand can award mana or heal survivors. Invalidate previews only if a displayed
        // price changes affordability or the heal label changes. Levels cannot change in draw.
        private int ServiceMask(bool wounded)
        {
            int mask=wounded ? 32 : 0;
            for (int i=0;i<4;i++) if (_run.Mana>=_run.UpgradeCost(i)) mask|=1<<i;
            if (wounded && !_run.HealingLocked && _run.Mana>=_run.HealCost) mask|=16;
            return mask;
        }

        private void WarmService()
        {
            if (_builtServices==5) return;
            if (!_pendingServices)
            {
                _hadWounds=_run.Units.Any(u=>u.Ally && u.Hp>0 && u.Hp<u.MaxHp);
                _serviceMask=ServiceMask(_hadWounds);
                _pendingServices=NewServices(_controls);
                _pendingServices.gameObject.SetActive(false);
            }
            ServiceTile(_pendingServices,_builtServices++,_hadWounds);
        }

        private void AttachServices(RectTransform tray,bool wounded)
        {
            if (_pendingServices && _serviceMask!=ServiceMask(wounded))
            {
                Destroy(_pendingServices.gameObject);
                _pendingServices=null;
                _builtServices=0;
            }
            var row=_pendingServices ? _pendingServices : NewServices(tray);
            if (_pendingServices) row.SetParent(tray,false);
            // Immediate "reveal all" works even if no idle frame was available.
            for (int i=_builtServices;i<5;i++) ServiceTile(row,i,wounded);
            row.gameObject.SetActive(true);
            _pendingServices=null;
            _builtServices=0;
        }

        private void ServiceTile(RectTransform tray,int c,bool wounded)
        {
            bool heal=c==4;
            string tint=heal ? "#8DE6DD" : Tints[c];
            string name=heal ? "전체 회복" : $"{Symbols[c]} {Tribes[c]}";
            int cost=heal ? _run.HealCost : _run.UpgradeCost(c);
            bool eligible=(!heal || wounded && !_run.HealingLocked) && (!Practice || c==3 && !_practiced);
            bool can=eligible && _run.Mana>=cost;
            int amount=Percent(_run.Relics.Contains(31) ? _data.SalveHeal : _data.Heal);
            float x=(_desktop ? 125 : 137)+250*c;
            float y=_desktop ? 86 : 809;
            int height=_desktop ? 166 : 176;
            float payY=(85+height)*.5f;
            _focusTiles[c]=Pic(tray,null,x,y,246,height+6,tint);
            _focusTiles[c].gameObject.SetActive(false);
            string panel=c switch
            {
                0=>"#3D1D2D", 1=>"#12342F", 2=>"#3E2C20", 3=>"#2D2045", _=>"#12303C"
            };
            var box=Pic(tray,null,x,y,240,height,panel);
            Click(box,name,()=>{
                int oldHp=_run.Units.Where(u=>u.Ally).Sum(u=>u.Hp);
                if(heal) _run.Heal(); else _run.Upgrade(c);
                SaveProgress();
                Fx(heal ? "Heal" : "Upgrade"+c, .21f);
                _practiced=true;
                Redraw();
                if (Practice) return;
                string result = heal ? $"회복  +{_run.Units.Where(u=>u.Ally).Sum(u=>u.Hp)-oldHp} HP" :
                    $"{Tribes[c]}  Lv. {_run.Levels[c]}";
                float center=_desktop ? 800+(33+(x-625)*ServiceScale)*_uiScale : 800+box.anchoredPosition.x*HandScale;
                var pulse=Pic(_effects,null,Mathf.Max(center,319),_desktop ? 900-208*_uiScale : 601,252,57,"#171024EB");
                pulse.localScale=Vector3.one*(HandScale*_uiScale);
                Label(pulse,result,126,28,228,47,25,tint);
                Float(pulse,.82f,34);
            },can);

            string primary;
            string detail;
            if (heal)
            {
                Label(box,name,120,27,209,39,25);
                primary=_run.HealingLocked ? "회복 봉인" : wounded ? $"체력 +{amount}%" : "체력 가득";
                detail=$"부상자 전체    최대 체력의 {amount}% 회복";
            }
            else
            {
                Label(box,Symbols[c].ToString(),31,27,46,39,32,tint);
                Label(box,Tribes[c],101,27,95,40,25);
                var level=Label(box,$"Lv. {_run.Levels[c]}",191,27,86,40,24,"#DBD0EE");
                if (can) level.color=Color.Lerp(Ink(tint),Color.white,.52f);
                string[] attributes = { "체력", "공격력", "공속" };
                int[] values = { _data.HpGrowth[c], _data.AttackGrowth[c], _data.SpeedGrowth[c] };
                int strongest=Array.IndexOf(values,values.Max());
                string Stat(int j) => $"{attributes[j]} +{values[j]}%";
                primary=Stat(strongest);
                detail=string.Join("   ",Enumerable.Range(0,3).Select(j=>j==strongest ?
                    $"<color={tint}>{Stat(j)}</color>" : Stat(j)))+$"      <color={tint}>{Trait(c)}</color>";
            }
            if (!heal && _run.Relics.Contains(44+c))
            {
                int now=_run.SuitFavoritePercent(44+c), next=_data.FavoritePercent(44+c,_run.Levels[c]+1);
                detail+=$"    <color={tint}>첫 소환 {now}%"+(next>now ? $" → {next}%" : " 최대")+"</color>";
            }
            _bars[c]=Gauge(box,120,48,201,tint);
            _bars[c].parent.name="ServiceGauge";
            Label(box,primary,120,69,213,37,23,tint);
            // The face and bevel share the gauge's margins even when the landscape tray widens.
            var priceBand=Node(box,"ServicePrice",120,payY,201,height-99);
            priceBand.anchorMin=new Vector2(0,.5f);
            priceBand.anchorMax=new Vector2(1,.5f);
            priceBand.sizeDelta=new Vector2(-39,height-99);
            string face=c switch
            {
                0=>"#BA4160", 1=>"#197958", 2=>"#9C6020", 3=>"#7C4FB3", _=>"#13747B"
            };
            SiegeInlay.Ribbon(priceBand,Ink(can ? face : "#211B2D"),Ink(can ? tint : "#674F77"));
            Label(box,heal ? "회복" : "강화",74,payY,79,46,26,can ? White : "#CEC3DA");
            var price=ManaLabel(box,166,payY,cost,true,can);
            // Reserve the red cost for insufficient mana. Full health and lesson locks are neutral.
            if (can) price.color=Ink("#C7FBFF");
            else if (!eligible) price.color=Ink("#BEB0CD");
            string info=null;
            string Info() => info ??= $"<color={tint}>{name}</color>     HP {_current[c]} / {_maximum[c]}      {detail}\n{FocusRoster(c)}";
            Tip(box,Info,c);
            var inspect=Pic(box,null,120,42.5f,240,85,"#00000001");
            Tip(inspect,Info,c);
            if (Practice && can) MarkLesson(_practiceUpgrade=priceBand);
            if (!_desktop)
            {
                _touchTiles[c]=box;
                _touchInspect[c]=inspect;
            }
        }

        private string Trait(int c) => c switch
        {
            0 => $"연타마다 공속 +{Percent(_run.Relics.Contains(33) ? _data.ClawSpeed : _data.StreakSpeed)}%",
            1 => $"{Percent(_run.Relics.Contains(34) ? _data.NeedleChance : _data.ReviveChance)}% 확률로 부활",
            2 => $"받는 피해 {Percent(1-(_run.Relics.Contains(36) ? _data.ArmorDamage : _data.GolemDamage))}% 감소",
            _ => $"{Percent(_data.CritChance)}% 확률로 {(_run.Relics.Contains(35) ? _data.EyeDamage : _data.CritDamage)}배 피해"
        };

        // The panel changes on each reveal. Keep the HUD and other battlefield layers alive.
        private void RefreshHand()
        {
            HideTip();
            _tray.gameObject.SetActive(false);
            Destroy(_tray.gameObject);
            if (_coachLine)
            {
                _coachLine.gameObject.SetActive(false);
                if (_turnSlot<0)
                {
                    Destroy(_coachLine.gameObject);
                    _coachLine=null;
                }
            }
            Hand();
            if (_coach && _turnSlot<0 && !_settings && !_guide) CoachLine();
            LayoutControls(new Vector2(Screen.width,Screen.height));
        }

        private void Reveal(int slot)
        {
            if (_run.Phase!="draw" || ShowingAdventure || _run.AwaitingSummon) return;
            int firstNew=_run.Units.Count;
            _run.Reveal(slot);
            Fx(slot<0 ? "OpenAll" : Flips[_cardIndex++%3], .20f, true);
            if (_run.Phase=="prepare") Duck(.54f);
            if (_run.Phase=="draw") { SaveProgress(); RefreshHand(); return; }
            RecordDiscoveries();
            SaveProgress();
            if (_turnSlot>=0)
            {
                _firstTurnUnit=firstNew;
                RefreshHand();
                return;
            }
            PresentSummon(firstNew);
        }

        private void FinishSpecialReveal()
        {
            if (_run == null || !_run.AwaitingSummon || _turnSlot >= 0 || _guide || _settings) return;
            int firstNew = _run.Units.Count;
            _run.ConfirmSummon();
            if (_run.Phase != "prepare") return;
            _protectUntil = Time.unscaledTime + .22f;
            PlayCardMagic(true);
            Duck(.54f);
            RecordDiscoveries();
            SaveProgress();
            PresentSummon(firstNew);
        }

        private void PresentSummon(int firstNew)
        {
            TraceState("summon");
            _readySince=Time.unscaledTime;
            // The same run and wave are already displayed. Reveal only appends units.
            HideTip();
            _procFx.SetSiblingIndex(_controls.GetSiblingIndex());
            PrepareField();
            PreparePotionBelt();
            if (ShowingInterest)
            {
                _income=Label(_topBar,$"이자 +{_run.InterestEarned}",0,28,92,41,20,"#9EF0C2");
                _income.name="InterestIncome";
                _income.rectTransform.anchorMin=_income.rectTransform.anchorMax=new Vector2(1,.5f);
                _income.rectTransform.anchoredPosition=new Vector2(IncomeX-1600,0);
            }
            RefreshHand();
            _refreshAt=0;
            Stats();
            ShowRelicCues();
            BeginSummon(firstNew);
            RefreshCoach();
        }
    }
}
