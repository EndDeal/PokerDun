namespace PokerDungeon.Presentation.Siege
{
    internal static class SiegeLabels
    {
        internal const string Suits = "hcds";
        internal const string Symbols = "♥♣♦♠";
        internal static readonly string[] Tribes = { "야수", "언데드", "골렘", "악마" };
        internal static readonly string[] Tints = { "#FF8D98", "#8BF2BC", "#FFD17A", "#CCACFF" };
        internal static readonly string[] Grades = { "커먼", "언커먼", "레어", "에픽", "유니크", "레전더리", "신화" };
        internal static readonly string[] GradeColors = { "#E2DEDC", "#84EDAB", "#79CDFF", "#D8A0FF", "#FF9C58", "#FFE075", "#FF7795" };
        internal static int UnitGrade(string key) => Domain.Siege.SiegeHand.Grade(key[1] - '0');

        internal static int RelicGrade(int id) => Domain.Siege.SiegeBalance.RelicGrade(id);

        internal static readonly string[] Hands = { "가장 높은 카드", "같은 숫자 2장", "같은 숫자 두 쌍", "같은 숫자 3장", "숫자가 이어지는 5장", "같은 문양 5장", "같은 숫자 3장과 한 쌍", "같은 숫자 4장", "같은 문양에 숫자도 연속", "같은 문양의 10 J Q K A" };
        internal static readonly string[] Ranks = {
            "하이카드",
            "원페어",
            "투페어",
            "트리플",
            "스트레이트",
            "플러시",
            "풀하우스",
            "포카드",
            "스트레이트 플러시",
            "로열 플러시"
        };
        internal static readonly string[] Waves = {
            "왕국 정찰대",
            "장궁 부대",
            "청동 방패단",
            "달빛 마법단",
            "왕실 돌격대",
            "성벽 파괴대",
            "황혼의 사수",
            "흑철 기사단",
            "왕실 근위대",
            "성왕 아르덴",
            "은빛 선봉대",
            "성벽 추격대",
            "성문 수비대",
            "서리 마법단",
            "새벽의 전위대",
            "백은 기사단",
            "달빛 파수대",
            "은방패 부대",
            "성왕의 호위대",
            "성왕 아르덴",
            "왕실 결사대",
            "붉은 깃발단",
            "황금 방패단",
            "유성 마법단",
            "백야의 기사단",
            "태양의 선봉대",
            "심판의 마법단",
            "왕궁 수호대",
            "최후의 근위대",
            "빛의 집행자",
            "왕실 추격대", "동문 수비대", "왕국 돌격대", "은빛 마법단", "사자의 깃발",
            "북문 근위대", "백야의 사수", "강철 방진", "성왕의 선봉대", "성왕 아르덴",
            "새벽의 마법단", "왕실 철갑대", "궁정 돌격대", "성문 결사대", "태양의 기사단",
            "천상의 방패", "왕좌 수비대", "백금 근위대", "최후의 기사단", "태양 황제"
        };

        internal static string BossRole(int wave) => wave switch
        {
            30 => "중간 보스", 50 => "최종 보스", _ => "엘리트"
        };

        internal static string EnemyEntry(string key, int wave) => key != "king" ? key : wave switch
        {
            30 => "midboss", 50 => "finalboss", _ => key
        };

        internal static string Special(string key) => key switch
        {
            "king" => "왕의 일격", "midboss" => "심판의 창", "finalboss" => "태양 삼연참",
            "raider" => "고속 돌격", "bastion" => "중장 방패", "bomber" => "광역 폭발",
            "mage" => "마법탄",
            "h7" => "지옥 송곳니", "h8" => "연쇄 번개", "h9" => "태고의 포효",
            "c7" => "서리 숨결", "c8" => "피의 수확", "c9" => "영혼 봉합",
            "d7" => "지각 강타", "d8" => "용암 파편", "d9" => "대지의 축복",
            "s7" => "불지옥", "s8" => "심연 일섬", "s9" => "종말의 낙인",
            _ when key.Length==2 && "36".Contains(key[1]) => "광역 공격",
            _ when key[0]=='h' => "연타", _ when key[0]=='s' => "치명타", _ => "단일 공격"
        };
        internal static string TacticName(string key) => key == "d7" ? "바위 방패" : Special(key);

        internal static string TacticDetail(Domain.Siege.SiegeStats unit, int share)
        {
            int hit=unit.FirstHitPercent, heal=unit.FirstHealPercent;
            string delay=$"{unit.FirstDelayMs/1000.0:0.##}초";
            return unit.Key switch
            {
                "h7" => $"같은 줄 후열의 적 뒤로 도약\n공격력의 {hit}% 추가 피해",
                "h8" => $"가까운 적까지 최대 둘에게 번개\n각각 공격력의 {hit}% 추가 피해",
                "h9" => $"전방 최대 셋에게 공격력의 {hit}% 추가 피해\n다음 공격을 {delay} 늦춤",
                "c7" => $"일직선으로 최대 넷에게 서리 발사\n다음 공격을 {delay} 늦춤",
                "c8" => $"맨 앞의 적에게 돌진해 준 피해만큼 회복\n최대 체력의 {heal}%까지",
                "c9" => $"남은 체력 비율이 가장 낮은 아군 한 명\n최대 체력의 {heal}% 회복",
                "d7" => $"주변 아군이 처음 맞을 때\n피해의 {share}%를 대신 받음",
                "d8" => $"용암이 터져 주변 적 최대 둘에게\n공격력의 {hit}% 추가 피해",
                "d9" => $"아군 모두 최대 체력의 {heal}% 회복",
                "s7" => $"부채꼴로 최대 넷에게 불길 발사\n각각 공격력의 {hit}% 추가 피해",
                "s8" => $"같은 줄에서 남은 체력 비율이 가장 높은 적\n공격력의 {hit}% 추가 피해",
                "s9" => $"같은 줄에서 남은 체력 비율이 가장 낮은 적\n공격력의 {hit}% 추가 피해",
                _ => ""
            };
        }

        internal static string SkillDetail(Domain.Siege.SiegeStats unit)
        {
            int hit=unit.FirstHitPercent, heal=unit.FirstHealPercent;
            string delay=$"{unit.FirstDelayMs/1000.0:0.##}초";
            return unit.Key switch
            {
                "h7" => $"주 대상에게 공격력의 {hit}% 추가 피해",
                "h8" => $"최대 2명에게 공격력의 {hit}% 추가 피해",
                "h9" => $"공격력의 {hit}% 추가 피해, 적 공격 {delay} 지연",
                "c7" => $"맞은 적의 다음 공격 {delay} 지연",
                "c8" => $"주 대상에게 준 피해만큼 회복\n최대 체력의 {heal}%까지",
                "c9" => $"체력 비율이 가장 낮은 아군\n최대 체력의 {heal}% 회복",
                "d7" => $"주 대상의 다음 공격 {delay} 지연",
                "d8" => $"주변 적에게 공격력의 {hit}% 추가 피해",
                "d9" => $"아군 모두 최대 체력의 {heal}% 회복",
                "s7" => $"맞은 적마다 공격력의 {hit}% 추가 피해",
                "s8" => $"맞은 적 중 체력 비율이 가장 높은 적에게\n공격력의 {hit}% 추가 피해",
                "s9" => $"맞은 적 중 체력 비율이 가장 낮은 적에게\n공격력의 {hit}% 추가 피해",
                _ => ""
            };
        }

        internal static readonly string[] Monsters = {
            "들개",
            "붉은 늑대",
            "그림자 늑대",
            "늑대 대장",
            "돌격 늑대",
            "붉은 송곳니",
            "무리의 왕",
            "지옥 사냥개",
            "폭풍 늑대",
            "태고의 야수",
            "해골",
            "해골 전사",
            "해골 창병",
            "해골 기사",
            "해골 기병",
            "망령 집행자",
            "리치",
            "언데드 드래곤",
            "죽음의 기사",
            "불사의 군주",
            "흙 골렘",
            "돌 골렘",
            "방패 골렘",
            "강철 골렘",
            "수정 골렘",
            "흑요석 골렘",
            "수호자",
            "산맥 거인",
            "용암 거인",
            "대지의 화신",
            "임프",
            "불꽃 임프",
            "흡혈박쥐",
            "상급 악마",
            "지옥 마귀",
            "불꽃 박쥐",
            "마장군",
            "화염룡",
            "심연의 기사",
            "심연의 군주"
        };
        internal static readonly string[] Names = {
            "꼴찌의 종",
            "도플갱어의 거울",
            "회귀의 모래시계",
            "장례사의 저금통",
            "한밤의 우산",
            "굶주린 송곳니",
            "네 문장의 깃발",
            "피의 성배",
            "망자의 통행증",
            "성왕의 왕관",
            "홍월의 발자국",
            "무덤의 열쇠",
            "바위 심장",
            "심연의 뿔",
            "장미의 이슬",
            "밤의 날개",
            "왕실의 인장",
            "에이스의 검",
            "운명의 주사위",
            "고독한 가면",
            "흡혈귀의 반지",
            "불멸의 훈장",
            "새벽의 북",
            "영혼의 촛불",
            "붉은 광기",
            "별의 금고",
            "샘물병",
            "견습 대장장이",
            "탐욕의 보석",
            "구원의 나팔",
            "무지개 렌즈",
            "달빛 연고",
            "흑철 닻",
            "광풍 발톱",
            "망자의 바늘",
            "지옥불 눈동자",
            "수정 갑옷",
            "쌍날 도끼",
            "거인 사냥창",
            "불사조 깃털",
            "야수의 심장",
            "망자의 부름",
            "대지의 핵",
            "악마의 계약",
            "무리의 맹세", "망자의 서약", "대지의 각인", "심연의 낙인",
            "황금 계단", "왕실 초대장", "가면의 가위", "납빛 추",
            "쌍둥이 등불", "메아리 조개", "최후의 횃불", "빈 병의 요정",
            "뒤집힌 동전", "결투의 장갑", "약초 주머니", "검흔 방패"
        };
        internal static readonly string[] SynergyNames = { "야수", "언데드", "골렘", "악마", "적월", "흑월", "시간", "탐욕" };
        internal static readonly string[] SynergyColors = {
            Tints[0], Tints[1], Tints[2], Tints[3], "#FFAA9C", "#A4C2FF", "#8EE9ED", "#FFDE85"
        };

        internal static int Percent(double value) => (int)System.Math.Round(value * 100);

        internal static string SynergyEffect(int tag, int tier, Domain.Siege.SiegeBalance b)
        {
            int i = Domain.Siege.SiegeHand.SynergyIndex(tier);
            return tag switch
            {
                >= 0 and < 4 => $"{Symbols[tag]} 가중치 {b.ClanWeight[i]:0.##}배",
                4 => $"♥♦ 가중치 {b.ColorWeight[i]:0.##}배  야수 공격력 +{b.RedMoonAttackPercent[i]}%",
                5 => $"♣♠ 가중치 {b.ColorWeight[i]:0.##}배",
                6 => $"첫 사망 시 체력 {Percent(b.TimeHeal[i])}%로 부활",
                7 => $"마력 이자 {b.InterestPercent}% (최대 {b.InterestCap[i]})",
                _ => throw new System.ArgumentOutOfRangeException(nameof(tag))
            };
        }

        internal static string Effect(int id, Domain.Siege.SiegeBalance b, int percent) => id switch
        {
            0 => $"하이카드나 원페어면\n같은 종족 레어 1마리 추가\n기본 체력과 공격력의 {percent}%",
            1 => $"족보로 소환한 첫 아군 복제\n기본 체력과 공격력의 {percent}%",
            2 => $"전투 중 {b.RewindInterval}초마다 최대 {b.RewindCount}회\n가장 많이 다친 아군 {b.RewindTargets}마리\n최대 체력의 {Percent(b.RewindHeal)}% 회복",
            3 => $"아군이 쓰러질 때마다\n마력 +{b.LossMana}\n전투당 최대 {b.LossMana * b.LossManaLimit}",
            4 => $"전투마다 첫 치명상 방어\n해당 아군 {b.ShieldSeconds:0.#}초 무적",
            5 => $"공격 후 남은 체력이\n{Percent(b.ExecuteHp)}% 이하인 적 즉시 처치\n엘리트와 보스 제외",
            6 => $"네 종족이 모두 있으면\n아군 공격 속도 +{Percent(b.BannerSpeed-1)}%",
            7 => $"종족 강화 시 해당 종족 모두\n최대 체력의 {Percent(b.UpgradeHeal)}% 회복",
            8 => $"아군이 쓰러지면\n해골 전사 1마리 (최대 {b.BoneLimit}회)\n기본 체력과 공격력의 {percent}%",
            9 => $"엘리트나 보스 처치 시\n이번 전투 아군 공격력 {b.CrownAttack}배",
            >= 10 and <= 13 => $"{Symbols[id-10]} {SuitNames[id-10]} 2장 이상이면\n{Monsters[(id-10)*10+3]} 1마리 추가\n기본 체력과 공격력의 {percent}%",
            14 => $"♥와 ♦가 총 3장 이상이면\n아군 전체 체력 {Percent(b.DewHeal)}% 회복",
            15 => $"♣와 ♠가 총 3장 이상이면\n흡혈박쥐 1마리 소환\n기본 체력과 공격력의 {percent}%",
            16 => $"J, Q, K 한 장당\n마력 {b.FaceMana} 획득",
            17 => $"A나 2 중 맨 왼쪽 카드와\n같은 문양 레어 1마리 추가\n기본 체력과 공격력의 {percent}%",
            18 => $"{b.DiceInterval}라운드마다\n스트레이트 이상 확정",
            19 => $"패에 없는 문양 하나당\n아군 공격력 +{Percent(b.MaskAttack)}%",
            20 => $"적을 처치한 아군은\n최대 체력의 {Percent(b.RingHeal)}% 회복",
            21 => $"지난 전투에서 살아남은\n아군 공격력 +{Percent(b.VeteranAttack-1)}%",
            22 => $"전투 시작 후 {b.DrumSeconds}초간\n아군 공격 속도 +{Percent(b.DrumSpeed-1)}%",
            23 => $"전투 중 아군이 {b.CandleLosses}마리\n쓰러질 때마다\n아군 전체 체력 {Percent(b.CandleHeal)}% 회복",
            24 => $"체력이 절반 이하인 아군은\n공격 피해 +{Percent(b.FrenzyAttack-1)}%",
            25 => $"트리플 이상이면 마력 +{b.TripleMana}",
            26 => $"매 라운드 첫 전체 회복\n마력 {b.HealCost} → {b.DiscountHeal}",
            27 => $"종족별 {b.DiscountUpgradeLevels}단계까지\n강화 시 마력 {b.UpgradeCost - b.DiscountUpgrade} 할인",
            28 => $"전투 시작 시 마력 {b.GreedMana} 이상\n아군 공격력 +{Percent(b.GreedAttack-1)}%",
            29 => $"생존자가 {b.HornThreshold}마리 이하면\n강철 골렘 1마리 소환\n기본 체력과 공격력의 {percent}%",
            30 => $"네 문양이면 첫 소환 승급\n승급 후 체력과 공격력\n{percent}% 적용 (포카드는 {b.LensLegendPercent}%)",
            31 => $"전체 회복량 증가\n최대 체력의 {Percent(b.Heal)}% → {Percent(b.SalveHeal)}%",
            32 => "전투마다 첫 치명상을 입은\n아군 1마리가 체력 1로 생존",
            33 => $"야수가 연타할 때마다\n공격 속도 +{Percent(b.ClawSpeed)}%\n최대 +{Percent(b.ClawSpeed*b.StreakLimit)}%",
            34 => $"언데드 부활 확률\n{Percent(b.ReviveChance)}% → {Percent(b.NeedleChance)}%",
            35 => $"악마의 치명타 피해\n기본 공격의 {b.EyeDamage}배",
            36 => $"골렘의 피해 감소율\n{Percent(1-b.GolemDamage)}% → {Percent(1-b.ArmorDamage)}%",
            37 => $"아군의 첫 공격 피해 {b.AxeAttack:0.#}배\n매 전투 각자 한 번씩",
            38 => $"근위 기사, 엘리트, 보스\n상대로 피해 +{Percent(b.SpearAttack-1)}%",
            39 => "아군이 전멸하면\n이번 라운드 정비로 복귀\n한 판에 한 번",
            48 => $"8, 9, 10 등장 확률 증가\n총 2장 이상이면 마력 +{b.CharmMana}",
            49 => $"J, Q, K 등장 확률 증가\n합쳐서 2장 이상이면\n아군 전체 체력 {Percent(b.CharmHeal)}% 회복",
            50 => $"J, Q, K 등장 확률 감소\n한 장도 없으면 마력 +{b.CharmMana}",
            51 => $"8, 9, 10 등장 확률 감소\n한 장도 없으면\n아군 전체 체력 {Percent(b.CharmHeal)}% 회복",
            52 => $"양쪽 끝의 문양이 같으면\n아군 전체 체력 {Percent(b.CharmHeal*2)}% 회복",
            53 => $"직전 패의 첫 카드와\n같은 숫자가 나오면\n마력 +{b.EchoMana}",
            54 => $"아군이 한 마리만 남으면\n최대 체력의 {Percent(b.LastHeal)}% 회복\n전투당 한 번",
            55 => $"마지막 물약을 쓰면\n마력 {b.BottleMana} 획득",
            56 => $"투페어 이하가 2번 연속이면\n마력 +{b.ColdStreakMana}",
            57 => $"적이 하나만 남으면\n아군 공격력 +{Percent(b.DuelBonus)}%",
            58 => $"전투마다 첫 물약 사용 시\n아군 최대 체력의 {Percent(b.FirstPotionHeal)}% 회복",
            59 => $"10, 20, 40라운드\n성왕의 선제 공격\n피해 {Percent(b.EliteStrikeReduction)}% 감소",
            >= 44 and <= 47 => $"첫 소환이 {Symbols[id-44]} {Tribes[id-44]}일 확률\n기본 {b.GrowthFavoriteBase}% (최대 {b.GrowthFavoriteLimit}%)\n{Tribes[id-44]} 강화마다 +{b.GrowthFavoriteStep}%p",
            >= 40 and <= 43 => $"매 라운드 첫 소환 시\n{Symbols[id-40]} {Tribes[id-40]} 확률 약 {b.SuitFavoritePercent[id-40]}%",
            _ => throw new System.ArgumentOutOfRangeException(nameof(id))
        };

        private static readonly string[] SuitNames = { "하트", "클로버", "다이아", "스페이드" };

        internal static string UnitName(string key) => key switch
        {
            "midboss" => "빛의 집행자", "finalboss" => "태양 황제",
            "king" => "성왕 아르덴",
            "knight" => "왕국 검사",
            "guard" => "근위 기사",
            "mage" => "왕실 마법사",
            "raider" => "붉은 돌격병", "bastion" => "청동 방패병", "bomber" => "왕실 폭탄병",
            _ => Monsters[10 * Suits.IndexOf(key[0]) + key[1] - '0']
        };
    }
}
