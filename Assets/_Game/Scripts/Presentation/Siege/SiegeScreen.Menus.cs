using System;
using System.Linq;
using PokerDungeon.Application.Siege;
using PokerDungeon.Infrastructure;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private void Title()
        {
            LoadCosmetics();
            _titleArt=Pic(_modal,"Title",800,450,1600,900);
            if (_confirmQuit) { QuitPrompt(); return; }
            if (_replacePrompt) { ConfirmReplacement(_modal); return; }
            if (_difficultyOpen) { DifficultyPage(); return; }
            if (_historyOpen) { HistoryPage(); return; }
            if (_codexOpen) { CodexPage(); return; }
            if (_settings) { Settings(); return; }
            var title=Node(_modal,"TitleMenu",800,450,1600,900);
            Dialog(title,1);
            int baseline=_desktop ? 268 : 290;
            if (EquippedTitle>=0 || EquippedBack>=0)
            {
                baseline-=32;
                TitleInsignia(title,baseline+81);
            }
            SiegeInlay.Place(title,SiegeInlay.Motif.Crown,800,baseline-130,470,106,Color.white);
            Pic(title,"TornCard",800,baseline-130,128,128);
            var logo=Label(title,"POKER DUNGEON",800,baseline,790,150,_desktop ? 80 : 74,"#FFFFFF",true);
            logo.outlineColor=Ink("#27122B");
            logo.outlineWidth=.22f;
            logo.enableVertexGradient=true;
            var glint=Ink("#FFF5B8");
            var amber=Ink("#FFAD47");
            logo.colorGradient=new TMPro.VertexGradient(glint,glint,amber,amber);
            int y=_desktop ? 406 : 432, step=_desktop ? 92 : 106, h=step-10;
            if (HasResume) ContinueMenu(title,y,h,step);
            else
            {
                var start=ButtonAt(title,"게임 시작",800,y,510,h+10,StartFromTitle,true,Gold,33);
                for(int s=-1;s<=1;s+=2)
                {
                    Pic(start,null,255+s*153,(h+10)/2,62,3,"#A55934");
                    Pic(start,null,255+s*113,(h+10)/2,11,11,"#8E402F").localRotation=Quaternion.Euler(0,0,45);
                }
                ButtonAt(title,"연습 전투",800,y+step+5,510,h,StartPractice,true,White,26);
                if (_progressFailed || _progressStore?.Unreadable == true)
                    Label(title,"이어하기 실패   도감과 전적은 그대로예요",800,y+3*step+h,1120,42,23,"#FFACA2");
            }
            var book=ButtonAt(title,"도감",669,y+2*step+5,248,h,OpenCodex,true,Gold,27);
            Pic(book,"CodexBook",66,h/2,39,39);
            ButtonAt(title,"전적",931,y+2*step+5,248,h,OpenHistory,true,Gold,27);
            ButtonAt(title,"설정",_desktop ? 669 : 800,y+3*step+5,_desktop ? 248 : 510,h,OpenSettings,true,White,26);
            if (_desktop) ButtonAt(title,"게임 종료",931,y+3*step+5,248,h,QuitGame,true,"#E5D6EF",25);
        }

        private int _availableAtStart;

        private void StartFromTitle()
        {
            if (!_practiceDone) StartPractice();
            else OpenDifficulty();
        }

        private void StartPractice() => StartSession(true);

        private void StartSession(bool practice)
        {
            FlushProfile();
            Array.Clear(_waveTips,0,_waveTips.Length);
            _difficulty=Math.Min(_difficulty,_codex.HighestDifficulty);
            _unlockedDifficulty=false;
            _coach=practice || !_learned;
            _run=practice ? SiegeRun.CreatePractice(_json) :
                SiegeRun.CreateForProfile(Environment.TickCount,_json,_retryOpening,_codex,difficulty:_difficulty);
            _run.EnableAdventures().EnableVeterans().EnableTactics().EnablePercentOpenings();
            ClearEventDisplay();
            _retryOpening=null;
            _speed=1;
            _newUnlocks=0;
            CaptureUnlockBaseline();
            _practiced=_practiceSold=_practiceDrank=false;
            _settings = _guide = _paused = false;
            _clock = 0;
            _nextLabel=0; _nextCue.Clear();
            _lastSpend=-1;
            _battleStart=0;
            _phoenixWave=0;
            BeginProgress();
            ClearEffects();
            Redraw();
        }

        private bool _screenRecovery;

        private void Redraw()
        {
            // Repeat only presentation. The command that changed the run has already completed.
            ResetMobileOffers();
            _turnSlot=-1;
            _screenRecovery=false;
            for (int attempt=1;attempt<=2;attempt++)
            {
                try
                {
                    double started=Time.realtimeSinceStartupAsDouble;
                    DrawAndLayout();
                    if (_drawingResume) _resumeCost.Layout=Time.realtimeSinceStartupAsDouble;
                    TraceSlowOperation("redraw",started);
                    Presented();
                    return;
                }
                catch (Exception error)
                {
                    TraceState("redraw-"+attempt+" "+error.GetType().Name);
                    Debug.LogError($"[Siege] Redraw attempt={attempt} wave={_run?.Wave} phase={_run?.Phase}\n{error}",this);
                }
            }
            ShowRecovery();
        }

        private void DrawAndLayout()
        {
            CloseVictoryParade();
            _lessonExit=_lessonHands=_lessonWords=null;
            _lessonSpot=null;
            _lessonChoices=null;
            _lessonFront=_lessonBack=null;
            _contributionPanel=null;
            _contributions.Clear();
            CloseFormation();
            ReleaseGroupPlacement();
            Clear(_formationFloor);
            _dragFigure=null;
            _dialog=_tray=_topBar=_strip=_actions=null;
            _belt=null;
            _synergyRail=_invaderRail=null;
            _invaders.Clear();
            _bossSign=null;
            if (_danger) _danger.gameObject.SetActive(false);
            _resolution=null;
            DrawScreen();
            LayoutControls(new Vector2(Screen.width,Screen.height));
        }

        // Keep the offer playable without unit, castle, merchant or relic artwork.
        private void ShowRecovery()
        {
            _screenRecovery=true;
            _battleOnScreen=null;
            TraceState("fallback");
            Clear(_controls);
            Clear(_modal);
            var panel=Pic(_modal,null,800,450,1600,900,"#110B22F5");
            panel.GetComponent<Image>().raycastTarget=true;
            bool offer=_run?.Phase=="offer";
            if (!offer)
            {
                Label(panel,"화면을 불러오지 못했어요",800,357,1250,78,40,Gold,true);
                Label(panel,"진행 중인 판은 그대로예요.",800,443,1320,58,28,White);
            }
            ButtonAt(panel,"다시 시도",800,offer ? 751 : 573,386,90,Redraw);
            if (_desktop) Label(panel,"Esc  다시 시도",800,offer ? 833 : 654,660,52,24,Lilac);
            if (offer) Label(panel,"아래에서 바로 선택할 수 있어요.",800,77,1250,53,24,Lilac);
            if (_run?.Phase!="offer") return;
            bool shop=_run.IsMarket;
            Label(panel,shop ? $"보부상     마력 {_run.Mana}" : "유물 선택",800,151,920,65,36,Gold);
            for (int i=0;i<_run.Offer.Count;i++)
            {
                int id=_run.Offer[i], price=_run.RelicPrice(id);
                string caption=!shop ? Names[id] : !_run.BoughtRelic ? $"{Names[id]}     마력 {price}" :
                    _run.Relics.Contains(id) ? $"{Names[id]}     구매 완료" : "판매 종료";
                ButtonAt(panel,caption,800,248+i*96,780,82,()=>ChooseOffer(id),
                    !shop || (!_run.BoughtRelic && _run.Mana>=price));
            }
            if (!shop) return;
            for(int i=0;i<SiegeRun.ShopPotionCount;i++)
            {
                int slot=i;
                ButtonAt(panel,$"{PotionName(_run.ShopPotionAt(i))}  마력 {_run.PotionPriceAt(i)}",
                    444+356*i,536,344,82,()=>BuyStock(slot),_run.CanBuyPotionAt(slot),Gold,21);
                if (_run.CanSellPotionAt(slot))
                    ButtonAt(panel,$"{PotionName(_run.PotionAt(slot))} 판매",1445,260+i*93,281,76,()=>AskSale(slot),true,Lilac,22);
            }
            ButtonAt(panel,LeaveCaption,800,640,386,86,LeaveShop,!Practice || _practiceSold);
        }

        private void DrawScreen()
        {
            HideTip();
            ClearShopTurn();
            _offerArt=null;
            ResetChoiceFocus();
            _offerIntro=_offerIdle=null;
            _coachLine=null;
            _holdFocus=false;
            _pendingServices=null;
            _builtServices=0;
            _battleKeycap=null;
            _touchSkip=_touchFight=_titleArt=_modalDim=null;
            Clear(_controls);
            Clear(_modal);
            SetCourtVisible(_run!=null);
            if (_run==null) { Title(); return; }
            // A relic can still be glowing when the next hand arrives.
            bool drawing=_run.Phase=="draw";
            if (drawing!=(_procFx.GetSiblingIndex()<_controls.GetSiblingIndex()))
                _procFx.SetSiblingIndex(_controls.GetSiblingIndex());
            if (_wired!=_run)
            {
                DetachRun();
                _wired=_run;
                Array.Clear(_seenTraits,0,_seenTraits.Length);
                _wired.Cue+=ShowCue;
                _wired.RelicTriggered+=CountHonorRelic;
                _wired.RelicTriggered+=QueueRelic;
                ResetEffects();
            }
            if (_drawingResume) _resumeCost.Setup=Time.realtimeSinceStartupAsDouble;
            UpdateCastle();
            _relicIcons.Clear();
            if (_drawingResume) SyncResumedUnits();
            else SyncUnits();
            if (_confirmQuit) { QuitPrompt(); return; }
            if (_run.CanMobileRevive)
            {
                ShowMobileRevive();
                return;
            }
            if (_guide)
            {
                Guide();
                return;
            }
            if (_run.Phase=="offer")
            {
                if (_settings) Settings();
                else
                {
                    Offers();
                    if (_desktop || !Practice) Gear(_modal,1535,56);
                }
                return;
            }
            if (ShowingAdventure)
            {
                if (_settings) Settings();
                else
                {
                    DrawAdventureEvent();
                    SoundNewEncounter();
                }
                return;
            }
            Hud();
            if (_drawingResume) _resumeCost.Hud=Time.realtimeSinceStartupAsDouble;
            switch (_run.Phase)
            {
                case "draw": case "prepare": Hand(); break;
                case "battle": Battle(); break;
                default: Result(); break;
            }
            if (_drawingResume) _resumeCost.Hand=Time.realtimeSinceStartupAsDouble;
            if (_settings) Settings();
            else if (_coach) CoachLine();
            if (_settings || _run.Phase=="won" || _run.Phase=="lost")
            {
                foreach (var button in _controls.GetComponentsInChildren<Button>()) button.interactable=false;
            }
            Stats();
            ShowRelicCues();
        }

        private void Shade()
        {
            _modalDim=Pic(_modal,null,800,450,1600,900,"#080611DC");
            _modalDim.GetComponent<Image>().raycastTarget=true;
            CoverView(_modalDim);
        }

        private string RelicCopy(int id) => Effect(id, _data, _data.SummonStatPercent(id));

        private Image _offerArt;
        private Sprite[] _offerIntro, _offerIdle;
        private float _offerSince;
        // Tiny Tileset timings. The first motion plays once, then the original four-frame idle loops.
        private static readonly int[] MerchantEnds={90,190,300,410,520,640};
        private static readonly int[] MerchantTalkEnds={140,260,380,500,640,800};
        private int[] _offerEnds;
        private static readonly int[] ChestEnds={80,170,250,350,460,600};

        private void OfferArt(RectTransform display,bool reward,float chestX)
        {
            bool thanked=!reward && (_run.BoughtRelic || _run.BoughtPotion);
            _offerEnds=reward ? ChestEnds : thanked ? MerchantTalkEnds : MerchantEnds;
            _offerIntro=Strip(reward ? "RewardChest" : thanked ? "MerchantTalk" : "MerchantWave");
            _offerIdle=Strip(reward ? "RewardOpened" : "MerchantIdle");
            _offerSince=_fxTime;
            if (!reward)
            {
                var canopy=Pic(display,null,208,194,314,69).GetComponent<Image>();
                if (!_sprites.TryGetValue("StallRoof",out var roof))
                {
                    var source=Art("MerchantStall").texture;
                    _sprites["StallRoof"]=roof=Sprite.Create(source,new Rect(0,42,64,14),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                }
                canopy.sprite=roof;
                Pic(display,"MerchantShelf",208,340,314,157);
            }
            _offerArt=Pic(display,null,reward ? chestX : 208,reward ? 55 : 302,reward ? 112 : 262,reward ? 112 : 262).GetComponent<Image>();
            _offerArt.name=reward ? "RewardChest" : "Merchant";
            _offerArt.sprite=_offerIntro[0];
            if (reward) return;
            if (!_sprites.TryGetValue("StallCounter",out var counter))
                _sprites["StallCounter"]=counter=Sprite.Create(Art("MerchantStall").texture,new Rect(3,0,58,24),
                    Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            Pic(display,null,208,450,314,130).GetComponent<Image>().sprite=counter;
            Pic(display,"MerchantSeal",208,456,68,68);
        }

        private void AnimateOffer()
        {
            AnimateChoiceFocus();
            if (!_offerArt) return;
            if (_turningCount>0) AnimateShopCards();
            bool reward=_run.EliteReward;
            int elapsed=Mathf.Max(0,(int)((_fxTime-_offerSince)*1000));
            var ends=_offerEnds;
            int i=0;
            while(i<ends.Length && elapsed>=ends[i]) i++;
            var pose=i<ends.Length ? _offerIntro[i] :
                _offerIdle[((elapsed-ends[ends.Length-1])/(reward ? 130 : 180))%_offerIdle.Length];
            if (_offerArt.sprite!=pose) _offerArt.sprite=pose;
        }

        private void ChooseOffer(int id)
        {
            if (_lessonExit) return;
            int picked=-1;
            if (Practice && !_run.IsMarket)
                for (int i=0;i<_run.Offer.Count;i++)
                    if (_run.Offer[i]==id) picked=i;
            if (_run.IsMarket)
            {
                if (!_run.BuyRelic(id)) return;
                _turnAfterPurchase=true;
                if (Practice) _protectUntil=Time.unscaledTime+ShopTurnSeconds;
                PurchaseAudio();
            }
            else _run.Choose(id);
            if (!CelebrateRelic(id)) Fx("Relic", .22f);
            RecordDiscoveries();
            SaveProgress();
            if (picked>=0 && ShowLessonPickup(id,picked)) return;
            Redraw();
        }

        private void LeaveShop()
        {
            if (Practice) { FinishPractice(); return; }
            _run.Choose(-1);
            SaveProgress();
            if (_coach && _run.Wave>=5) { _coach=false; RememberLesson(true); }
            Redraw();
        }

        private string LeaveCaption => Practice ? "실전으로" :
            _run.BoughtRelic || _run.BoughtPotion ? "계속" : "지나가기";

        private void Offers()
        {
            bool turn=_turnAfterPurchase;
            _turnAfterPurchase=false;
            Shade();
            var display=Node(_modal,"Offer",800,450,1600,900);
            bool free=!_run.IsMarket;
            Dialog(display,free ? .90f : .95f);
            string title=_run.EliteReward ? BossRole(_run.Wave)+" 보상" : free ? "시작 유물 선택" : "보부상의 유물";
            if (Practice) title=free ? _run.EliteReward ? "성왕 보상" : "연습 전투" : "보부상 거래 연습";
            var heading=Label(display,title,!free ? 984 : _run.EliteReward ? 862 : 800,73,866,67,39,Gold,true);
            if (_run.EliteReward || !free)
            {
                // Centre the chest and the variable-width Korean reward title as a pair.
                float chestX=_run.EliteReward ? 800-(heading.preferredWidth+12)*.5f : 0;
                OfferArt(display,_run.EliteReward,chestX);
            }
            if (!free)
            {
                _mana=ManaLabel(display,984,139,_run.Mana);
                ShopPotion(display);
            }
            else if (!Practice && _run.EliteReward) Label(display,"무료 선택",800,139,360,48,25,"#9DF0CC");
            else if (!Practice && _coach)
                LessonStep(display,1,"유물 하나를 고르세요.",823);
            if (MobileOffersEnabled) MobileOfferButtons(display);
            // Opening choices have the full width. Rewards leave room for the trophy.
            int cardSpacing = _run.EliteReward ? 445 : 510;
            var choices=Practice && (free || !_run.BoughtRelic) ? new RectTransform[3] : null;
            for (int i=0; i<3; i++)
            {
                int id=_run.Offer[i], cost=_run.RelicPrice(id);
                int centerX = free ? 800 + (i - 1) * cardSpacing : 582 + i * 400;
                var card=Pic(display,"RelicFrame",centerX,433,406,502);
                if (!free)
                {
                    card.localScale=Vector3.one*ShopCardScale;
                    if (_run.BoughtRelic && !_run.Relics.Contains(id))
                    {
                        ClosedShopCard(card,i,turn);
                        continue;
                    }
                }
                bool affordable=_run.Mana>=cost;
                Click(card,"Relic"+i,()=>ChooseOffer(id),free || (!_run.BoughtRelic && affordable));
                int grade=RelicGrade(id);
                string color=GradeColors[grade];
                Halo(card,203,83,218,147,color+"66");
                SiegeInlay.Place(card,SiegeInlay.Motif.Relic,203,83,266,92,Ink(color));
                Pic(card,Icon(id),203,82,93,93);
                Label(card,Grades[grade],203,147,172,34,21,color).name="RelicGrade";
                Label(card,Names[id],203,188,346,55,31,color,true);
                Pic(card,null,203,222,260,2,color+"66");
                var body=Label(card,RelicCopy(id),203,302,352,149,26);
                body.lineSpacing=24;
                // Paint the price and availability on top of the hover shade.
                AddChoiceFocus(card,i);
                RectTransform actionButton=null;
                if (free)
                {
                    actionButton=CardAction(card,203,424,338,88,true);
                    var select=Label(card,"선택",203,424,255,54,30,"#401C23",true);
                    if (choices!=null) choices[i]=select.rectTransform;
                }
                else if (_run.BoughtRelic)
                {
                    Pic(card,null,203,424,286,64,"#171126");
                    Label(card,"구매 완료",203,424,266,53,26,Gold);
                }
                else
                {
                    actionButton=CardAction(card,203,424,354,88,affordable);
                    if (choices!=null && affordable) choices[i]=actionButton;
                    int standard=_run.VisitPrice(_data.Prices[id]);
                    bool sale=cost<standard;
                    if (sale) SaleTag(card,standard,affordable);
                    Label(card,affordable ? "구매" : "부족",sale ? 148 : 146,424,71,46,26,
                        affordable ? "#401C23" : "#FFACA9",true).name="BuyStatus";
                    int priceX=sale ? 310 : 253;
                    Pic(card,null,priceX-3,424,100,46,affordable ? "#23192C" : "#291930");
                    ManaLabel(card,priceX,424,cost,true,affordable);
                }
                if (actionButton)
                    Tip(card,()=>Names[id]+"\n"+RelicCopy(id),kind:TipKind.OfferSet);
                OfferSynergies(card,id);
            }
            if (free && Practice)
                PracticePrompt(display,_run.EliteReward ? PracticeStage.Reward : PracticeStage.Opening,_run.EliteReward ?
                    "성왕을 이겼어! 보상 유물은 공짜야.\n원하는 유물 아래 ‘선택’을 눌러 봐!" :
                    "반갑다냥! 유물은 이번 판 내내 힘을 보태 줘.\n마음에 드는 유물 아래 ‘선택’을 눌러 봐!",choices);
            if (!free)
            {
                var leave=ButtonAt(display,LeaveCaption,Practice ? 1422 : 985,Practice ? 830 : 816,
                    290,94,LeaveShop,!Practice || _practiceSold);
                RerollButton(display);
                if (Practice) PracticeShopPrompt(display,leave,choices);
                else if (_coach && _run.Wave==5 && !MobileOffersEnabled)
                    Label(display,"7 / 7   "+MarketHint,601,817,450,46,22,Gold).name="MarketHint";
            }
        }

        private void SaleTag(RectTransform panel,int amount,bool affordable)
        {
            string color=affordable ? "#663024" : "#D6CADB";
            Label(panel,$"-{_data.SalePercent}%",79,424,76,44,23,affordable ? "#7E231B" : "#FFAD92",true);
            Label(panel,amount.ToString(),205,424,44,44,23,color);
            Label(panel,"→",240,424,32,44,23,color);
        }



        private static string RankColor(int rank) => GradeColors[Domain.Siege.SiegeHand.Grade(rank)];

        private static readonly string[] SummonRules =
        {
            "가장 높은 카드", "짝에서 맨 왼쪽 카드", "두 쌍에서 각각 맨 왼쪽 카드",
            "세 장 중 맨 왼쪽 카드", "가장 높은 두 장   A2345는 5와 4",
            "다섯 장의 공통 문양", "트리플과 페어에서 각각 맨 왼쪽 카드",
            "네 장 중 맨 왼쪽 카드", "다섯 장의 공통 문양", "다섯 장의 공통 문양"
        };

        private RectTransform ResultCard(RectTransform parent,string card,float x,float y,bool big,bool used,bool source)
        {
            int c=Suits.IndexOf(card[1]);
            int w=big ? 78 : 44, h=big ? 108 : 64;
            string ink=c==0 || c==2 ? "#AB1C42" : "#21172F";
            if (used)
            {
                Pic(parent,null,x,y,w+(big ? 12 : 8),h+(big ? 12 : 8),"#FFA833");
                Pic(parent,null,x,y,w+(big ? 7 : 4),h+(big ? 7 : 4),"#FFE277").name="RankBorder";
            }
            var face=Pic(parent,"Face",x,y,w,h,used ? "#FFFFFF" : "#93899E");
            face.name=big ? "ResultCard" : "Example";
            Label(face,card[0]=='T' ? "10" : card[0].ToString(),w*.5f,h*.28f,w-3,h*.47f,big ? 36 : 23,ink);
            Label(face,Symbols[c].ToString(),w*.5f,h*.69f,w-3,h*.5f,big ? 41 : 26,ink);
            if (source) SummonMark(face,big ? 14 : 10);
            return face;
        }

        private void Guide()
        {
            Shade();
            var page=Pic(_modal,"Panel",800,450,1544,848);
            Dialog(page,.92f);
            ArchiveRule(page,772,106,1428);
            Label(page,"포커 족보",166,61,257,68,36,Gold,true);
            Label(page,"금테  족보에 쓰인 카드     마름모  종족을 정하는 카드",735,62,868,49,25,Lilac);
            ButtonAt(page,"닫기",1413,63,160,76,()=>{_guide=false;Redraw();},true,White,28);
            string[] examples={"AK952","77Q93","KK773","888J2","45678","KJ752","777KK","9999A","56789","TJQKA"};
            int[] used={1,2,4,3,5,5,5,4,5,5};
            Pic(page,null,772,351,2,490,"#9481A957");
            Pic(page,null,772,603,1430,2,"#9481A9");
            var footer=Node(page,"GuideRoster",772,713,1544,220);
            var markers=new RectTransform[10];
            int selected=-1;
            void SelectRank(int r)
            {
                if (selected==r) return;
                if (selected>=0) markers[selected].gameObject.SetActive(false);
                selected=r;
                markers[r].gameObject.SetActive(true);
                Clear(footer);
                string tint=RankColor(r);
                int grade=Domain.Siege.SiegeHand.Grade(r);
                Label(footer,$"{Ranks[r]}    {Grades[grade]} {Domain.Siege.SiegeHand.SummonCount(r)}마리",
                    400,45,692,58,29,tint,true);
                Label(footer,SummonRules[r],1133,45,720,51,26);
                for (int c=0;c<4;c++)
                {
                    string key=Suits[c].ToString()+r;
                    float x=231+c*360;
                    var slot=Pic(footer,null,x,143,346,125,"#161025");
                    Pic(slot,null,173,2,346,3,tint+"89");
                    Halo(slot,67,72,156,94,tint+"6E");
                    float side=Mathf.Clamp(FrameSize(key)*1.2f,82,116);
                    Pic(slot,"Units/"+key,67,112-side*.5f,side,side,"#FFFFFF",0).name="Guide_"+key;
                    Label(slot,$"{Symbols[c]}  {Tribes[c]}",226,41,213,43,23,Tints[c]);
                    Label(slot,UnitName(key),226,83,226,50,26,tint);
                }
            }

            var pointer=UnityEngine.InputSystem.Pointer.current;
            var start=pointer==null ? Vector2.zero : pointer.position.ReadValue();
            for (int r=9; r>=0; --r)
            {
                int rank=r;
                int x=42+748*((9-r)/5), y=154+99*((9-r)%5);
                string tint=RankColor(r);
                var row=Pic(page,null,x+356,y,712,96,"#00000001");
                Click(row,"Rank"+r,()=>SelectRank(rank));
                var hover=row.gameObject.AddComponent<SiegePointer>();
                hover.Enter=(pos,pressed)=>{
                    if (!pressed && (!_desktop || (pos-start).sqrMagnitude<36)) return false;
                    SelectRank(rank);
                    return true;
                };
                markers[r]=Pic(row,null,356,48,712,94,tint+"20");
                Pic(markers[r],null,3,47,5,90,tint);
                markers[r].gameObject.SetActive(false);
                if(r%5!=0) Pic(row,null,356,97,696,2,"#BBA5E32A");
                Label(row,$"×{Domain.Siege.SiegeHand.SummonCount(r)}",45,48,77,54,28,tint);
                var name=Label(row,Ranks[r],241,28,308,46,27,tint,true);
                name.alignment=TMPro.TextAlignmentOptions.MidlineLeft;
                var rule=Label(row,r==0 ? "다른 족보가 없는 패" : Hands[r],241,68,308,41,23,"#F3EAE1");
                rule.alignment=TMPro.TextAlignmentOptions.MidlineLeft;
                string suits=r switch { 9=>"sssss",8=>"ccccc",5=>"hhhhh",_=>"shcds" };
                string[] hand=examples[r].Select((v,j)=>v.ToString()+suits[j]).ToArray();
                var picks=Domain.Siege.SiegeHand.SummonCards(hand,r);
                for(int j=0;j<5;j++)
                    ResultCard(row,hand[j],440+j*57,47,false,j<used[r],picks.Contains(hand[j]));
            }
            SelectRank(_run.Rank<0 ? 2 : _run.Rank);
        }

        private void OpenSettings() { _settings=true; Redraw(); }

        private void Settings()
        {
            Shade();
            if (_desktop) { DesktopSettings(); return; }
            if (_diagnosticPage) { DiagnosticsPage(); return; }
            bool live=_run?.Phase=="battle";
            int pauseRow=live ? 107 : 0;
            int bottom=394+pauseRow+(CanSuspend ? 105 : 0);
            var box=Pic(_modal,"Panel",800,450,590,bottom+103);
            box.localScale=Vector3.one*.89f;
            ArchiveTitle(box,295,74,410,130);
            Label(box,"설정",295,74,470,60,36,Gold,true);
            ButtonAt(box,_music ? "음악 켬" : "음악 끔",182,170,207,94,ToggleMusic,true,White,26);
            ButtonAt(box,_sound ? "효과음 켬" : "효과음 끔",408,170,207,94,ToggleSound,true,White,26);
            if (live) ButtonAt(box,_paused ? "계속" : "정지",295,277,426,94,TogglePause,true,Gold,28);
            ButtonAt(box,Practice ? "연습 진행 중" : _coach ? "첫 안내 켬" : "첫 안내 끔",182,277+pauseRow,207,94,ToggleCoach,!Practice,White,25);
            ButtonAt(box,"진단 기록",408,277+pauseRow,207,94,()=>{ _diagnosticPage=true; Redraw(); },true,Lilac,25);
            if (CanSuspend) SaveButton(box,295,394+pauseRow,426,90);
            ButtonAt(box,"게임 종료",182,bottom,207,90,AskToQuit,true,"#FFB3AA",26);
            ButtonAt(box,"닫기",408,bottom,207,90,CloseSettings,true,White,26);
        }

        private void ChangeBattleSpeed()
        {
            _speed=_speed>=SiegeCheckpoint.MaxSpeed ? 1 : _speed+1;
            SaveProgress();
            Redraw();
        }

        private void Battle()
        {
            _actions=Node(_controls,"BattleActions",800,450,1600,900);
            BuildBossSign();
            var pause=ButtonAt(_actions,_paused ? "계속" : "일시정지",1211,846,150,_desktop ? 76 : 88,
                TogglePause,true,_paused ? Gold : White,23);
            if (_paused) pause.name="전투 재개";
            ButtonAt(_actions,_speed+"배속",1366,846,132,_desktop ? 76 : 88,ChangeBattleSpeed,true,White,23);
            if (_paused && !Practice && !_settings) ContributionButton();
            ButtonAt(_actions,"족보",1511,846,132,_desktop ? 76 : 88,()=>{_guide=true;Redraw();},true,Gold,23);
        }

        private void Result()
        {
            if (DrawShare()) return;
            Shade();
            SettleHistory();
            if (ShowNextUnlock()) return;
            bool won = _run.Phase=="won";
            // ShowNextUnlock has already narrowed this list to the pages for this run.
            int opened=_unlockRun==_run && _unlockSettled ? _unlockIds.Count : 0;
            bool awards=opened>0;
            var defeat=won ? null : _run.LastBattle;
            int height=(awards ? 824 : 782)+(defeat!=null ? 50 : 0);
            var p=Pic(_modal,"Panel",800,450,1420,height);
            p.name="ResultHonors";
            Dialog(p,.99f);
            ArchiveTitle(p,710,66,1130,438);
            Label(p,won ? "최종 보스 처치" : "아군 전멸",710,66,792,90,50,won ? Gold : "#FF98A7",true);
            Label(p,$"라운드  {_run.Wave} / {_data.Layouts.Length}",262,134,394,52,30);
            Label(p,_historyFailed ? "전적 저장 실패" : _unlockedDifficulty ?
                DifficultyName(_run.Difficulty+1)+" 해금" : DifficultyName(_run.Difficulty),710,134,410,52,28,Lilac);
            if (defeat?.FirstDeathKey!=null)
                Label(p,"먼저 쓰러진 아군   "+UnitName(defeat.FirstDeathKey),1158,134,454,52,26,"#FFB5A5");
            else Label(p,$"생존 아군  {_run.Survivors}마리",1158,134,410,52,30);
            var record=!Practice && _history.Records.Count>0 ? _history.Records[0] : null;
            ResultHonors(p,record);
            Pic(p,null,710,568,1324,98,"#150F24");
            ArchiveRule(p,710,518,1324);
            ArchiveRule(p,710,618,1324);
            int count=_run.Relics.Count;
            float pitch=Mathf.Min(93f,1296f/Mathf.Max(1,count));
            float side=Mathf.Min(72f,pitch-6);
            for (int i=0;i<count;i++)
            {
                int id=_run.Relics[i];
                var icon=Pic(p,Icon(id),710+pitch*(i-(count-1)*.5f),568,side,side);
                icon.name="ResultRelic"+id;
                string info=OwnedRelicInfo(id,RelicGrade(id));
                Tip(icon,()=>info);
            }
            if (awards)
            {
                Label(p,$"새 유물 {opened}종 해금",710,651,1300,48,28,Gold).name="UnlockedTotal";
            }
            if (defeat!=null)
            {
                Label(p,DefeatSummary(defeat),710,awards ? 697 : 650,1294,46,26,"#FFDAA3").name="DefeatAdvice";
            }
            int y=height-85;
            ButtonAt(p,"다시 도전",_desktop ? 258 : 384,y,338,100,OpenDifficulty);
            ButtonAt(p,"타이틀",_desktop ? 610 : 754,y,310,100,ReturnToTitle,true,White,28);
            if (_desktop) ButtonAt(p,"게임 종료",932,y,276,100,QuitGame,true,White,28);
            if (record!=null) ResultShare(p,record,_desktop ? 1228 : 1092,y);
        }
    }
}
