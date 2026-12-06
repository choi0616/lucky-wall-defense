# 운빨거상전 (가제)

모바일 랜덤 소환·합성·조합 타워 디펜스 프로토타입. Unity 6 (6000.0.62f1), 세로 화면.
씬 없이 `Assets/Scripts/Core/Bootstrap.cs`가 실행 중에 판과 UI를 만든다. 그림은 모두 코드로 그린다(`IconFactory.cs`).

## 폴더
- `Assets/Resources/Data/*.json` — 모든 수치 (유닛 28종, 조합 레시피 8종, 몬스터 1~10등급 CC 규칙, 50웨이브, 난이도 5단계, 특산물, 상단 업그레이드, 경제)
  - `waves.json`은 `python3 Tools/gen_waves.py`로 다시 만들 수 있다.
- `Assets/Scripts/Data` — 데이터 모델(`DataModels.cs`)과 로더(`GameDB.cs`)
- `Assets/Scripts/Grid` — 격자·웨이포인트(`BoardLayout`), 칸 관리(`GridManager`), 판 그림(`BoardView`)
- `Assets/Scripts/Units` — 유닛 전투(`Unit`), 소환·합성·조합(`UnitManager`)
- `Assets/Scripts/Combat` — 몬스터(`Monster`), 피해·CC 판정(`CombatSystem`)
- `Assets/Scripts/Game` — 판 흐름(`GameManager`), 웨이브(`WaveManager`), 보부상(`TradeManager`), 상단(`GuildManager`)
- `Assets/Scripts/UI/Hud.cs` — 화면 UI (IMGUI)

## 빌드
`main`에 올리거나 Actions에서 직접 실행하면 GitHub Actions가 WebGL로 빌드해 `webgl-build` 브랜치에 올린다.
테스트 링크: https://choi0616.github.io/lucky-wall-defense/

폰트: Noto Sans KR 일부(SIL OFL 1.1, `Licenses/`).
