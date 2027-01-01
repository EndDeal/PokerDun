using System;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        public int BottleCount
        {
            get
            {
                int count = 0;
                foreach (var p in _potions) if (p != SiegePotion.None && !IsSpecial(p)) count++;
                return count;
            }
        }

        private static string ClanLabel(int clan) => clan switch
        {
            0 => "야수", 1 => "언데드", 2 => "골렘", _ => "악마"
        };

        private static readonly string[] EncounterTitles =
        {
            "마왕군의 연회",
            "숨겨진 보물창고",
            "떠돌이 마술사",
            "잊힌 묘지",
            "보부상의 보답",
            "마력의 샘",
            "버려진 용의 알",
            "도적의 습격",
            "역병의 확산",
            "마왕성의 화재",
            "성왕의 저주",
            "보급로 차단",
            "봉인된 마도서",
            "도박사 고블린",
            "수상한 보물상자",
            "운명의 룰렛",
            "악마의 계약",
            "마녀의 가마솥",
            "운명의 동전",
            "정체불명의 알",
            "고블린의 야바위",
            "저주받은 카드",
        };

        public string EventTitle => HasPendingEvent ? EncounterTitles[PendingEvent] : "";
        public string EventPrompt => !IsPractice && PendingEvent is >= 0 and < 7 ?
            EncounterInvitation + "\n성공 확률 50%  ·  실패하면 보상 없이 지나가요." : EncounterInvitation;

        private string EncounterInvitation => PendingEvent switch
        {
            0 => "연회에 빈자리가 하나 있군요. 원하는 걸 주문해 보세요.",
            1 => "진짜 보물은 봉인 너머에 있어. 하나만 골라 봐!",
            2 => IsPractice ? "가끔 이런 이벤트가 찾아와.\n‘숫돌 받기’를 눌러 봐!" :
                BagFull ? "가방이 가득 찼군. 대신 마력을 걸고 해 볼까?" : "내 마술이 성공하면 고른 카드를 줄게.",
            3 => FallenAlly == null ? "빈 무덤에 마력이 남았는지 살펴볼까요?" : "마지막으로 쓰러진 동료를 불러 볼까요?",
            4 => "주머니에서 금빛 쿠폰을 뽑으면 다음엔 깎아 줄게!",
            5 => "샘이 반짝이네요. 한 종족을 강하게 해 줄지도 몰라요.",
            6 => "아직 온기가 남아 있어. 이 알을 품어 볼래?",
            7 => "내 주머니를 걸지. 이기면 마력은 네 거야!\n지면 내 부하를 한 명 더 상대해.",
            8 => "역병이 도는 마을에 마력이 남아 있대.\n아군이 병에 걸릴 수도 있는데, 가 볼래?",
            9 => "창고에 불이 났습니다!\n불길이 번지기 전에 마력을 꺼내 볼까요?",
            10 => "저주받은 마력이다. 가져가려면\n검과 샘 중 하나를 걸어야 해.",
            11 => "지름길로 가면 마력을 주울 수도 있어.\n길을 잘못 들면 다음 물건값이 올라가고!",
            12 => "마도서에 마력이 갇혀 있어.\n잘못 열면 특수 카드가 봉인돼.",
            13 => "앞면이 나오면 내 주머니까지 털어 줄게!\n뒷면이면 네가 건 마력은 내 거야.",
            14 => "잠깐, 방금 상자가 움직였지?\n유물이 들었을까? 적이 숨어 있을지도 몰라.",
            15 => "돌려 봐! 마력이 쏟아질 수도 있고\n꽝이나 저주가 걸릴 수도 있어.",
            16 => "계약서에 서명해. 운이 좋으면 귀한 유물이 네 거야.\n수수료는 돌려주지 않아.",
            17 => PotionToBrew < 0 ? "바꿀 물약이 없구나. 다음에 다시 와." :
                "가방 맨 앞의 물약을 넣어 봐.\n다른 물약 한 병으로 바꿔 줄게.",
            18 => "동전 하나에 이번 전투를 걸어 볼래?",
            19 => "안에서 뭔가 발로 차고 있네!\n누구든 깨어나면 네 편이 될 거야.",
            20 => "어느 잔 밑에 마력이 숨었게?\n하나만 골라 봐!",
            21 => "한 장 뒤집어 볼래? 마력을 얻을 수도,\n한동안 공격력이 떨어질 수도 있어.",
            _ => ""
        };

        public string EventChoiceTitle(int choice)
        {
            if ((uint)choice >= EventChoices) return "";
            if (!IsPractice && choice == EventChoices - 1) return "지나가기";
            bool a = choice == 0;
            return PendingEvent switch
            {
                0 => a ? "연회 즐기기" : "마력 받기",
                1 => "봉인 풀기", 2 => IsPractice ? "숫돌 받기" : BagFull ? "도전하기" : "카드 뽑기",
                3 => FallenAlly == null ? "무덤 살펴보기" : "동료 부르기",
                4 => "쿠폰 뽑기", 5 => "샘에 손 담그기", 6 => "알 품기",
                7 => "내기하기", 8 => "마을 수색", 9 => "창고에 들어가기",
                10 => a ? "검 걸기" : "샘 걸기", 11 => "지름길로 가기",
                12 => "마도서 펼치기", 13 => "판돈 걸기",
                14 => "상자 열기", 15 => "룰렛 돌리기", 16 => "서명하기",
                17 => "물약 바꾸기", 18 => "동전 던지기", 19 => "알 깨기",
                20 => a ? "왼쪽 잔" : choice == 1 ? "가운데 잔" : "오른쪽 잔",
                21 => "카드 뒤집기", _ => ""
            };
        }

        public string EventChoiceDetail(int choice)
        {
            if ((uint)choice >= EventChoices) return "";
            int id = PendingEvent;
            if (!IsPractice && choice == EventChoices - 1) return "아무 변화 없이\n계속 진행";
            bool a = choice == 0;
            string duration = $"{_balance.EventDuration}라운드 동안";
            string mana = $"마력 +{_balance.FeastMana}";
            string stake = $"마력 {_balance.GambleCost} 사용";
            string risk = $"50%  마력 +{(id == 8 ? _balance.PlagueToll : _balance.EventToll)}\n50%  ";
            return id switch
            {
                0 => !a ? mana : CanResolveEvent(choice) ? $"아군 전체\n최대 체력의 {_balance.FeastHealPercent}% 회복" : "아군 체력이 가득 참",
                1 => "", 2 => BagFull ? mana : "",
                3 => FallenAlly == null ? mana : "마지막에 쓰러진 아군\n최대 체력으로 부활",
                4 => $"다음 보부상\n전 상품 {_balance.EventShopPercent}% 할인",
                5 => "무작위 종족 하나\n강화 단계 +1",
                6 => $"{Wave + _balance.HatchDelay}라운드에\n용 한 마리 합류",
                7 => risk + "이번 전투에 적 검사 1명 추가",
                8 => risk + $"기존 아군 체력 −{_balance.PlaguePercent}%\n최소 1은 남음",
                9 => risk + $"전체 회복 비용 +{_balance.EventHealTax}\n({duration})",
                10 => risk + (a ? $"아군 공격력 −{_balance.EventCursePercent}%" : "정비 중 전체 회복 봉인") + $"\n({duration})",
                11 => risk + $"다음 보부상 가격 +{_balance.EventShopPercent}%",
                12 => risk + $"특수 카드 봉인\n({duration})",
                13 => $"{stake}\n50% 확률로 마력 {_balance.GambleWin} 획득",
                14 => "절반은 유물 한 개\n절반은 적 검사 한 명",
                15 => $"같은 확률로 마력 {_balance.GambleWin} 또는 {_balance.FeastMana}\n꽝 또는 {duration} 공격력 −{_balance.EventCursePercent}%",
                16 => $"{stake}\n50% 확률로 에픽 이상 유물",
                17 => PotionToBrew < 0 ? "가방에 물약이 없음" :
                    $"가방 {PotionToBrew + 1}번 칸의 물약을\n다른 물약으로 교환",
                18 => $"이번 전투 아군 공격력\n반반 확률로 {_balance.CoinBoost}% 또는 {_balance.CoinPenalty}%",
                19 => "무작위 종족과 등급의\n아군 한 마리 합류",
                20 => $"맞히면 마력 +{_balance.GambleWin}",
                21 => $"절반은 {mana}\n절반은 {duration} 공격력 −{_balance.EventCursePercent}%",
                _ => ""
            };
        }

        private void TryFortune(int id, int choice, SiegeRandom r)
        {
            bool lucky = r.Pick(2) == 0;
            EventPositive = lucky;
            switch (id)
            {
                case 13:
                    Mana -= _balance.GambleCost;
                    if (lucky)
                    {
                        Mana += _balance.GambleWin;
                        EventResult = $"앞면! 판돈을 빼고 마력 {_balance.GambleWin - _balance.GambleCost}을 벌었어요.";
                    }
                    else EventResult = $"뒷면이네요. 마력 {_balance.GambleCost}을 잃었어요.";
                    break;
                case 14:
                    if (lucky) EventRelicReward(id);
                    else ExtraEnemy();
                    break;
                case 15:
                    int segment = r.Pick(4);
                    EventPositive = segment < 2;
                    if (segment < 2) EventMana(segment == 0 ? _balance.GambleWin : _balance.FeastMana);
                    else if (segment == 2) EventResult = "아슬아슬하게 꽝을 뽑았어요.";
                    else CurseAttack();
                    break;
                case 16:
                    Mana -= _balance.GambleCost;
                    if (lucky) EventRelicReward(id);
                    else EventResult = $"빈 계약서였어요. 수수료로 마력 {_balance.GambleCost}을 냈어요.";
                    break;
                case 17:
                    int slot = PotionToBrew;
                    int kind = 1 + r.Pick(7);
                    if (kind >= (int)_potions[slot]) kind++;
                    _potions[slot] = (SiegePotion)kind;
                    EventPositive = true;
                    EventResult = $"가방 {slot + 1}번 칸에 새 물약을 넣었어요.";
                    break;
                case 18:
                    _coinWave = Wave;
                    _coinPercent = lucky ? _balance.CoinBoost : _balance.CoinPenalty;
                    EventResult = $"이번 전투에서 아군 공격력이 평소의 {_coinPercent}%가 돼요.";
                    break;
                case 19:
                    EventAlly(SiegeHand.Clans[r.Pick(4)].ToString() + r.Pick(10));
                    EventPositive = true;
                    EventResult = "알에서 새 동료가 깨어났어요!";
                    break;
                case 20:
                    int cup = r.Pick(3);
                    EventPositive = choice == cup;
                    if (EventPositive) EventMana(_balance.GambleWin);
                    else EventResult = $"마력은 {EventChoiceTitle(cup)} 밑에 있었어요.";
                    break;
                case 21:
                    if (lucky) EventMana(_balance.FeastMana);
                    else CurseAttack();
                    break;
            }
        }

        private void CurseAttack()
        {
            _curseUntil = Wave + _balance.EventDuration - 1;
            EventResult = $"{_curseUntil}라운드까지 아군 공격력 −{_balance.EventCursePercent}%";
        }
    }
}
