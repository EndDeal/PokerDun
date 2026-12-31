using System;
using System.Linq;
using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private void Title()
        {
            Pic(_modal,"Title",800,450,1600,900);
            if (_codexOpen) { CodexPage(); return; }
            if (_settings) { Settings(); return; }
            var title=Node(_modal,"TitleMenu",800,450,1600,900);
            Dialog(title,1);
            var logo=Label(title,"POKER DUNGEON",800,_desktop ? 300 : 336,790,150,_desktop ? 80 : 74,Gold,true);
            logo.outlineColor=Ink("#27122B");
            logo.outlineWidth=.22f;
            ButtonAt(title,"게임 시작",800,_desktop ? 459 : 504,288,_desktop ? 98 : 106,StartRun,true,Gold,28);
            var book=ButtonAt(title,"도감",800,_desktop ? 562 : 619,288,_desktop ? 82 : 98,OpenCodex,true,Gold,27);
            Pic(book,"CodexBook",84,_desktop ? 41 : 49,39,39);
            ButtonAt(title,"설정",800,_desktop ? 656 : 730,288,_desktop ? 82 : 98,OpenSettings,true,White,26);
            if (_desktop) ButtonAt(title,"게임 종료",800,750,288,82,QuitGame,true,"#E5D6EF",25);
        }

        private void StartRun()
        {
            _coach=!_learned;
            FlushProfile();
            _run = SiegeRun.CreateForProfile(Environment.TickCount,_json,_run?.Opening,_codex);
            _speed=1;
            _newUnlocks=0;
            _practiced=false;
            _settings = _guide = _paused = false;
            _clock = 0;
            _nextLabel=0; _nextCue.Clear();
            _lastSpend=-1;
            _battleStart=0;
            ClearEffects();
            Redraw();
        }

        private void Redraw()
        {
            CloseFormation();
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

        private void DrawScreen()
        {
            HideTip();
            _offerArt=null;
            _offerIntro=_offerIdle=null;
            _coachLine=null;
            _holdFocus=false;
            Clear(_controls);
            Clear(_modal);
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
                _wired.RelicTriggered+=QueueRelic;
                ResetEffects();
            }
            UpdateCastle();
            EndSummon();
            _relicIcons.Clear();
            SyncUnits();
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
                    if (_desktop) Gear(_modal,1535,56);
                }
                return;
            }
            Hud();
            switch (_run.Phase)
            {
                case "draw": case "prepare": Hand(); break;
                case "battle": Battle(); break;
                default: Result(); break;
            }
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
            Pic(_modal,null,800,450,1600,900,"#080611DC").GetComponent<Image>().raycastTarget = true;
        }

        private string RelicCopy(int id) => Effect(id, _data, _data.SummonStatPercent(id));

        private Image _offerArt;
        private Sprite[] _offerIntro, _offerIdle;
        private float _offerSince;
        // Tiny Tileset timings. The first motion plays once, then the original four-frame idle loops.
        private static readonly int[] MerchantEnds={90,190,300,410,520,640};
        private static readonly int[] ChestEnds={80,170,250,350,460,600};

        private void OfferArt(RectTransform display,bool reward)
        {
            _offerIntro=Strip(reward ? "RewardChest" : "MerchantWave");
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
            _offerArt=Pic(display,null,reward ? 651 : 208,reward ? 55 : 302,reward ? 112 : 262,reward ? 112 : 262).GetComponent<Image>();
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
            if (!_offerArt) return;
            bool reward=_run.EliteReward;
            int elapsed=Mathf.Max(0,(int)((_fxTime-_offerSince)*1000));
            var ends=reward ? ChestEnds : MerchantEnds;
            int i=0;
            while(i<ends.Length && elapsed>=ends[i]) i++;
            var pose=i<ends.Length ? _offerIntro[i] :
                _offerIdle[((elapsed-ends[ends.Length-1])/(reward ? 130 : 180))%_offerIdle.Length];
            if (_offerArt.sprite!=pose) _offerArt.sprite=pose;
        }

        private void Offers()
        {
            Shade();
            var display=Node(_modal,"Offer",800,450,1600,900);
            bool free=!_run.IsMarket;
            Dialog(display,free ? .90f : .95f);
            string title=_run.EliteReward ? BossRole(_run.Wave)+" 보상" : free ? "시작 유물 선택" : "보부상의 유물";
            if (_run.EliteReward || !free) OfferArt(display,_run.EliteReward);
            Label(display,title,!free ? 984 : _run.EliteReward ? 838 : 800,73,866,67,39,Gold,true);
            if (!free)
            {
                _mana=ManaLabel(display,984,139,_run.Mana);
                ShopPotion(display);
            }
            else if (_run.EliteReward) Label(display,_run.Wave==_data.Layouts.Length ?
                "이번 판 결과에 추가" : "무료 선택",800,139,360,48,25,"#9DF0CC");
            else if (_coach)
                LessonStep(display,1,"이번 판에 쓸 유물 한 개 선택",823);
            for (int i=0; i<3; i++)
            {
                int id=_run.Offer[i], cost=_run.RelicPrice(id);
                var card=Pic(display,"RelicFrame",free ? 355+i*445 : 582+i*400,433,406,502);
                if (!free) card.localScale=Vector3.one*.935f;
                Click(card,"Relic"+i,() => {
                    if (free) _run.Choose(id);
                    else if (!_run.BuyRelic(id)) return;
                    RecordDiscoveries();
                    Redraw();
                },free || (!_run.BoughtRelic && _run.Mana>=cost));
                int grade=RelicGrade(id);
                string color=GradeColors[grade];
                Halo(card,203,83,218,147,color+"66");
                Pic(card,Icon(id),203,82,93,93);
                Label(card,Grades[grade],203,147,172,34,21,color).name="RelicGrade";
                Label(card,Names[id],203,188,346,55,31,color,true);
                Pic(card,null,203,222,260,2,color+"66");
                var body=Label(card,RelicCopy(id),203,302,352,149,26);
                body.lineSpacing=24;
                Pic(card,null,203,419,286,64,"#171126");
                if (free) Label(card,"선택",203,419,255,52,27,color);
                else if (_run.BoughtRelic) Label(card,_run.Relics.Contains(id) ? "구매 완료" : "판매 종료",203,419,266,53,26,_run.Relics.Contains(id) ? Gold : Lilac);
                else
                {
                    bool sale=cost<_data.Prices[id];
                    if (sale) SaleTag(card,154,418,_data.Prices[id]);
                    ManaLabel(card,sale ? 283 : 209,419,cost,true,cost<=_run.Mana);
                }
                OfferSynergies(card,id);
            }
            if (!free)
            {
                ButtonAt(display,_run.BoughtRelic || _run.BoughtPotion ? "계속" : "지나가기",985,816,290,94,
                    ()=>{ _run.Choose(-1); if (_coach && _run.Wave>=5) { _coach=false; RememberLesson(true); } Redraw(); });
                if (_coach && _run.Wave==5) Label(display,"7 / 7   유물과 물약 하나씩 구매 가능",591,817,489,46,22,Gold).name="MarketHint";
            }
        }

        private void SaleTag(RectTransform panel,float x,float y,int amount)
        {
            Label(panel,$"-{_data.SalePercent}%",x-37,y,87,45,24,"#FF9D88",true);
            Label(panel,amount.ToString(),x+42,y,54,44,23,"#CDBBD6");
            Pic(panel,null,x+42,y,44,3,"#FF796F").localRotation=Quaternion.Euler(0,0,12);
        }

        private void ShopPotion(RectTransform display)
        {
            bool bought=_run.BoughtPotion, full=_run.Potions>=_data.PotionCapacity;
            string line=_run.BoughtRelic ? "좋은 물건을 골랐군!" : _run.BoughtPotion ? "한 병이면 든든하지." :
                _run.SaleSlot>=0 ? "오늘은 하나만 특가야!" : "쓸 만한 게 좀 있지.";
            var speech=Pic(display,"Panel",208,81,357,104);
            Label(speech,line,178,52,322,56,23,Gold);
            var bottle=Pic(display,"Button",208,658,344,212);
            Click(bottle,"물약 구매",()=>{ if (_run.BuyPotion()) Redraw(); },_run.CanBuyPotion);
            var kind=_run.ShopPotion;
            Bottle(bottle,kind,62,56,57);
            Label(bottle,PotionName(kind),203,52,218,52,29,PotionTint(kind),true);
            Label(bottle,PotionSummary(kind),172,107,324,58,26);
            Tip(bottle,()=>PotionHint(kind),kind:TipKind.MarketPotion);
            bottle.GetComponent<SiegeButton>().InspectOnHold=true;
            if (bought || full) Label(bottle,bought ? "구매 완료" : "보유 한도",172,161,300,47,25,Lilac);
            else
            {
                bool sale=_run.CurrentPotionPrice<_data.PotionPrice;
                if (sale) SaleTag(bottle,120,162,_data.PotionPrice);
                ManaLabel(bottle,sale ? 256 : 179,162,_run.CurrentPotionPrice,true,_run.CanBuyPotion);
            }
            PotionInventory(display,166,813,72);
            Label(display,$"{_run.Potions}/{_data.PotionCapacity}",322,813,80,49,26,Lilac);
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
            if (source)
            {
                Pic(parent,null,x,y,w+(big ? 12 : 8),h+(big ? 12 : 8),"#FFA833");
                Pic(parent,null,x,y,w+(big ? 7 : 4),h+(big ? 7 : 4),"#FFE277");
            }
            var face=Pic(parent,"Face",x,y,w,h,used ? "#FFFFFF" : "#93899E");
            face.name=big ? "ResultCard" : "Example";
            Label(face,card[0]=='T' ? "10" : card[0].ToString(),w*.5f,h*.28f,w-3,h*.47f,big ? 36 : 23,ink);
            Label(face,Symbols[c].ToString(),w*.5f,h*.69f,w-3,h*.5f,big ? 41 : 26,ink);
            if (source)
            {
                int side=big ? 14 : 10;
                var mark=Pic(face,null,w*.5f,h+4,side,side,"#FFB638");
                mark.name="SummoningSuit";
                mark.localRotation=Quaternion.Euler(0,0,45);
            }
            return face;
        }

        private void Guide()
        {
            Shade();
            var page=Pic(_modal,"Panel",800,450,1544,848);
            Dialog(page,.92f);
            Label(page,"포커 족보",166,61,257,68,36,Gold,true);
            Label(page,"금색 카드의 문양으로 소환 종족 결정",735,62,868,49,25,Lilac);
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
            int pauseRow=_run==null ? 0 : 107;
            var box=Pic(_modal,"Panel",800,450,590,497+pauseRow);
            box.localScale=Vector3.one*.89f;
            Label(box,"설정",295,74,470,60,36,Gold,true);
            ButtonAt(box,_sound ? "효과음 켬" : "효과음 끔",295,170,426,94,ToggleSound,true,White,28);
            if (_run!=null)
                ButtonAt(box,_paused ? "계속" : "정지",295,277,426,94,TogglePause,_run.Phase=="battle",Gold,28);
            ButtonAt(box,_coach ? "첫 안내 켬" : "첫 안내 끔",295,277+pauseRow,426,94,ToggleCoach,true,White,28);
            ButtonAt(box,"닫기",295,394+pauseRow,239,90,CloseSettings,true,White,26);
        }

        private void Battle()
        {
            _actions=Node(_controls,"BattleActions",800,450,1600,900);
            BuildBossSign();
            ButtonAt(_actions,_speed+"배속",1366,846,132,_desktop ? 76 : 88,()=>{_speed=3-_speed;Redraw();},true,White,23);
            ButtonAt(_actions,"족보",1511,846,132,_desktop ? 76 : 88,()=>{_guide=true;Redraw();},true,Gold,23);
        }

        private void Result()
        {
            Shade();
            bool won = _run.Phase=="won";
            var p = Pic(_modal,"Panel",800,450,990,600);
            Dialog(p,.90f);
            Label(p,won ? "최종 보스 처치" : _run.CastleHp>0 ? BossRole(_run.Wave)+" 탈출" : "마왕성 함락",495,91,782,106,55,won ? Gold : "#FF98A7",true);
            Label(p,$"웨이브  {_run.Wave} / {_data.Layouts.Length}",300,175,330,60,30);
            Label(p,$"남은 성 체력  {_run.CastleHp}",690,175,344,60,30);
            int i = 0;
            foreach (int id in _run.Relics)
            {
                int row=i/8, column=i%8, count=Mathf.Min(8,_run.Relics.Count-row*8);
                var icon=Pic(p,Icon(id),495+86*(column-(count-1)*.5f),264+row*72,62,62);
                i++;
                icon.name="ResultRelic"+id;
                string info=OwnedRelicInfo(id,RelicGrade(id));
                Tip(icon,()=>info);
            }
            if (_newUnlocks!=0)
            {
                var clans=Enumerable.Range(0,4).Where(c=>(_newUnlocks & (1<<c))!=0).Select(c=>Tribes[c]);
                Label(p,string.Join("  ",clans)+"   강화 유물 해금",495,409,876,50,25,Gold);
            }
            ButtonAt(p,"다시 도전",_desktop ? 206 : 334,504,270,100,StartRun);
            ButtonAt(p,"타이틀",_desktop ? 495 : 656,504,270,100,ReturnToTitle,true,White,26);
            if (_desktop) ButtonAt(p,"게임 종료",784,504,270,100,QuitGame,true,White,26);
        }
    }
}
