# Unity Util Scripts (`com.sjh.unityutilscripts`)

유니티 프로젝트(캐주얼·키우기·아케이드·UI/3D) 개발을 위한 유틸리티 스크립트, 트윈·쉐이더 연출, 확장 메서드, 에디터 도구 모음 패키지입니다.  
Unity 2021.3 ~ Unity 6 호환.

> 📖 **전체 기능 설명 및 코드 예제 문서**: [**docs/FEATURES.md**](docs/FEATURES.md)  
> 🎮 **WebGL 라이브 데모 (GitHub Pages)**: [**데모 바로 실행하기**](https://sjhdeux0114.github.io/UnityUtilScripts/docs/demo/)

---

## 🎮 인터랙티브 데모 씬 & WebGL 빌드 방법

패키지의 핵심 기능(BlackHole Swap, Tornado 3D 공전, ZoomOn `EaseOutElasticHold`, `HitFlash` + `CameraShake` + `HitStop`, `FlyToTargetUI` + `NumberRoller` + `BigInt64`, `TypewriterText`, `ToastMessage`, `JsonSaveSystem`, `SceneFader`, `CooldownTimer`, 스프라이트 시트 애니메이션)을 한 화면에서 눌러볼 수 있는 데모 씬이 포함되어 있습니다.

- **Unity 에디터에서 바로 실행**: `Assets/Demo/UtilDemoScene.unity` 열기 → Play
- **WebGL 1클릭 빌드 (`docs/demo` 출력)**:
  1. Unity Hub에서 **WebGL Build Support** 모듈이 설치되어 있는지 확인
  2. Unity 상단 메뉴 **`Tools` → `Util` → `Build WebGL Demo (docs/demo)`** 클릭 (`Decompression Fallback` 자동 활성화)
  3. 생성된 `docs/demo` 폴더를 GitHub에 푸시
  4. GitHub 저장소 **`Settings` → `Pages` → Source: `Deploy from a branch` → Branch: `main` / `/docs`** 저장 후 위 라이브 데모 링크에서 바로 실행

---

## 📦 설치 방법 (Installation)

Unity Package Manager (UPM)에서 Git URL로 추가할 수 있습니다.

1. Unity Editor 메뉴: **`Window` → `Package Manager`**
2. 좌측 상단 **`+`** → **`Add package from git URL...`**
3. 아래 URL 입력:

```text
https://github.com/sjhdeux0114/UnityUtilScripts.git?path=/Assets/Util
```

---

## ⚠️ 필수 프로젝트 설정 (Required Project Settings)

> [!IMPORTANT]
> **API Compatibility Level 설정**  
> 유니티 기본 설정인 `.NET Standard 2.1` 환경에서는 일부 플러그인 호환성 오류가 발생할 수 있습니다.  
> **`Edit` → `Project Settings...` → `Player` → `Other Settings` → `Api Compatibility Level`**을 **`.NET Framework`**로 설정해 주세요.

---

## ✨ 주요 기능 요약 (v1.4.0)

상세한 API 설명과 사용 예제는 [**상세 기능 가이드 (docs/FEATURES.md)**](docs/FEATURES.md)에서 확인할 수 있습니다.

### 1. 🧩 Extensions & Core System
- **UnityExtensions / PrimitiveExtensions / ListExtensions**: `Transform`/`RectTransform`/`Vector`/`Color`/`Graphic` 단축 확장, `GetOrAddComponent`, `SetLayerRecursively`, `ToCommaString`, `ToShortUnit`, `PickWeighted`
- **JsonSaveSystem**: 임시 파일 교체 + 백업 복구 + 난독화 지원 로컬 JSON 세이브/로드
- **CooldownTimer / WaitCache / EventBus**: Zero-GC 쿨타임 `struct`, 코루틴 대기 캐시, 타입 안전 전역 이벤트 버스
- **HitStop / SceneFader**: 한 줄 타격 정지 및 페이드 비동기 씬 전환

### 2. 🔢 Idle / Big Numbers (`Math`)
- **BigInt64 / BigFloat64**: 키우기 게임용 `10000 = 1A`, `10000A = 1B` ... `AA, AB` 무한 알파벳 단위 초대형 숫자 구조체

### 3. 🎬 Motion, Game Feel & Capture Shader Effects
- **ZoomOn**: `ZoomEaseType` 이징 프리셋(`EaseOutElasticHold`, `Shrink*` 등), `PlayAndBackward` 자동 왕복, Edit 모드 미리보기
- **CameraShake / HitFlash**: Perlin Noise 2D/3D 카메라 쉐이크, 피격 반짝임(`MaterialPropertyBlock` 지원)
- **ObjectCaptureEffect** (`ObjectCaptureRig`, `ObjectBlackHoleEffect`, `ObjectTornadoEffect`): 3D 오브젝트 및 UI Canvas(`Overlay`/`Camera`/`WorldSpace`) 단독 캡처 기반 블랙홀·토네이도 쉐이더 연출
- **SimpleSpriteAnimator / SpriteGroupAnimator / MovePathPos / MoveTween / ScaleTween**

### 4. 🖼️ UI Utilities
- **TypewriterText & TypewriterSettingsSO**: `Text` / `TMP_Text` / `TextMesh` 공용 한 글자씩 타이핑 + 통합 사운드/속도 설정
- **NumberRoller**: 점수/재화 카운트업 롤링 (`TMP_Text`, `Text`, `ImageNumber` 공용)
- **FloatingTextSpawner / FlyToTargetUI**: 데미지·획득 플로팅 텍스트 및 보상 아이콘 HUD 비행 연출
- **ButtonFeedback / ToastMessage / SafeAreaFitter**: 버튼 눌림 피드백, 전역 토스트, 모바일 노치 자동 대응

### 5. 🎞️ GIF, EventSystem, CustomInspector & SpritePacker
- **GIF (`GifDecoder` / `GifLoader` / `GifPlayerUI`)**: 애니메이션 GIF 디코딩·비동기 로드 및 UI 재생
- **EventSystem (`BaseStepEvent` / `StepData`)**: 스텝·가중치 기반 이벤트 추첨 및 에디터 시뮬레이터
- **CustomInspector (`InspectorBase` / `InspectorAttributes`)**: `[TabGroup]`, `[BoxGroup]`, `[ShowIf]`, `[ReadOnly]`, `[InspectorButton]`, `[ProgressBar]`, `[SceneName]` 등 30여 종 어트리뷰트
  - **확장 카드형 어트리뷰트 (별도 Editor 파일 불필요, `MonoBehaviour` & `ScriptableObject` 공용)**:
    - `[FoldoutGroup]`: 접기/펼치기 카드 + 색상 액센트 바 + 설명 + `SessionState` 상태 유지 (`모두 펼치기/접기` 툴바 자동 표시)
    - `[StateHeader]`: 인스펙터 상단 현재 상태(`enum`) 강조 카드 & 배지
    - `[Label("표시명", "툴팁")]`: 변수명 대신 한글 라벨/툴팁 표시
    - `[Percent]`: `float` 슬라이더 옆 백분율(`%`) 배지 표시
    - `[RateSum("그룹키")]`: 동일 키가 붙은 `float` 필드들의 누적 확률 막대 그래프 (100% 초과/미만 안내)
    - `[JsonPreset("파일명")]`: 클래스 상단 선언으로 하단 `Save Default` / `Load Default` JSON 프리셋 패널 자동 표시
  - **전용 에디터 베이스 & 생성기**: `CardInspectorEditor` 상속 베이스 클래스 및 `CardInspectorGeneratorWindow` (`Tools/Card Inspector Generator`, `Assets/Create/Card Inspector Editor`)
- **SpritePacker (`CustomSpritePackerWindow`)**: 커스텀 스프라이트 아틀라스 패커

### 6. 🔊 Audio & 🛠️ Editor Tools
- **SoundManager / SoundEventBus / PlaySound**: 사운드 효과 및 BGM 채널 관리
- **MissingScriptCleanerWindow / AssetCleaner / FindReferencesInScene / DefineManagerWindow / EnumManagerWindow / AnimationEventCopier / TextureDropTool / ZoomOnEditor**

---

## 📝 라이선스 (License)

MIT License
