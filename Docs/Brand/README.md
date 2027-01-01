# PokerDun · 찢어진 카드

## v25 배치와 소환

[불꽃 임프를 옮기는 순간](Imp45.png)과 [로열 플러시가 완성된 순간](RoyalArrival.png)은 Unity 터치 모의 화면입니다. 45라운드에서 잡은 아군의 발밑과 놓을 곳의 안내를 확인할 수 있습니다. [후열 사격을 피한 순간](Volley45Dodge.png)은 같은 45라운드 저장을 Android 17 가상 기기에서 v25로 이어서 플레이한 화면입니다. 로열 플러시 장면은 별도의 판입니다.

## v24 후열 사격

[배치 전](Volley45.png)과 [배치 후](Volley45Clear.png)는 같은 45라운드의 Android 시험판 화면입니다. 아군 96마리와 마력 19는 유지한 채 후열 사격 위험을 19마리에서 0마리로 줄였습니다.

## v23 게임 소개

[후열 사격](FirstShot.png), [마지막 전투](LastBattle.png), [업적 보상](AchievementWardrobe.png)은 마왕성 디펜스의 PC 플레이 화면입니다. 전투 시작 전의 예고와 다른 판의 전적은 서로 다른 장면입니다.

## v21 게임 소개

[밤의 성벽](Siege.svg)은 아래의 32×32 카드 도안을 중심에 두고 성벽과 로고를 도트로 그린 머리그림입니다. [풀하우스](FullHouse.svg)는 [두 번째 라운드](LastCard.png)에서 마지막에 나온 ♥ K를 펼친 모습입니다. 게임에서 직접 가져온 [40라운드](Cross.png), [상점](Market.png), [전투](Battle.png), [이어하기](Continue.png) 화면과 함께 사용합니다.

아이보리 카드가 찢어진 틈에서 보라색 눈이 들여다보이는 7색 픽셀 아이콘입니다. 원화는 32×32이며, 16×16에는 별도의 소형 도안을 사용합니다.

## 파일

[Unity 아이콘 폴더](../../Assets/_Game/Brand)에 투명 PNG 세 개가 있습니다. ICO와 모바일 파일은 이 문서와 같은 폴더에 있습니다.

| 파일 | 용도 |
|---|---|
| `PokerDun.png` | 투명 배경 512×512. 32px 원화의 16배 확대본 |
| `PokerDun-32.png` | 투명 배경 32×32 원화 |
| `PokerDun-16.png` | 투명 배경 16×16 소형 도안 |
| `PokerDun.ico` | Windows용 16·32·48·64·128·256px. 16~128은 32비트 DIB와 AND 마스크, 256은 PNG |
| `PokerDun-Mobile.png` | 1024×1024 RGB. 불투명 단색 배경에 원화를 28배로 배치 |
| `PokerDun-Mobile-512.png` | 512×512 RGB. 같은 배치의 14배 확대본 |
| `PokerDun-Android-Background.png` | 432×432 RGB. 단색 배경 `#261432` |
| `PokerDun-Android-Foreground.png` | 432×432 RGBA. 원화를 7배로 확대하고 중앙에 배치 |

Android는 두 레이어를 같은 크기로 겹쳐 사용합니다. 전경의 투명 여백은 마스크를 위한 공간이므로 자르지 않습니다. 모바일 원본에는 모서리 모양을 미리 적용하지 않았습니다.

## 재현

Node.js에서 다음 명령을 실행하면 `output` 폴더에 이미지 8개를 생성합니다.

```sh
node Render.cjs output
```

`Render.cjs`에 직접 설계한 두 해상도의 픽셀 격자와 색상표, PNG 및 ICO 생성기가 들어 있습니다. Node.js 내장 모듈만 사용하며 같은 이름의 파일은 덮어쓰지 않습니다. 정수 배율로 그릴 수 없는 48px에는 최근접 표본을 사용합니다.
