# Unity Util Scripts — 상세 기능 가이드 (`v1.4.0`)

이 문서는 `com.sjh.unityutilscripts` 패키지에 포함된 핵심 유틸리티, 확장 메서드, 연출 컴포넌트, 에디터 도구의 사용법과 코드 예제를 정리한 가이드입니다.

## 목차
1. [확장 메서드 (Extensions)](#1-확장-메서드-extensions)
2. [시스템 & 데이터 유틸 (System)](#2-시스템--데이터-유틸-system)
3. [초대형 숫자 — 키우기/방치형 (Math)](#3-초대형-숫자--키우기방치형-math)
4. [모션 & 게임 손맛 연출 (Movement / Animation)](#4-모션--게임-손맛-연출-movement--animation)
5. [UI 유틸리티 (UI)](#5-ui-유틸리티-ui)
6. [범용 캡처 쉐이더 이펙트 (CaptureEffect)](#6-범용-캡처-쉐이더-이펙트-captureeffect)
7. [에디터 도구 (Editor)](#7-에디터-도구-editor)

---

## 1. 확장 메서드 (Extensions)

### `UnityExtensions` (`unityExtension/UnityExtensions.cs`)
| 메서드 | 설명 |
|---|---|
| `obj.IsValid()`, `comp.GetSafe()` | Unity 가짜 Null 안전 검증 |
| `go.SetActiveSafe(bool)` | 상태가 다를 때만 `SetActive` 호출 |
| `go.GetOrAddComponent<T>()` | 컴포넌트가 없으면 추가, 있으면 기존 반환 |
| `go.SetLayerRecursively(int layer)` | 자식 오브젝트까지 레이어 일괄 변경 |
| `go.SetRenderersEnabled(bool)` | `SetActive(false)` 없이 `Renderer`/`Graphic`만 끄고 켜기 |
| `t.SetPositionX/Y/Z()`, `SetLocalPositionX/Y/Z()`, `SetLocalScaleX/Y/Z()`, `ResetLocal()` | 단일 축 좌표/스케일 수정 및 로컬 초기화 |
| `v.WithX/Y/Z()`, `v.FlatY()` | `Vector3` 단일 축 교체 및 Y=0 평면 벡터 |
| `rt.SetAnchoredPosX/Y()`, `SetStretchFull()`, `WorldToCanvasPos(cam, worldPos)` | `RectTransform` 단축 제어 및 3D→UI 좌표 변환 |
| `color.WithAlpha(a)`, `color.ToHex()`, `graphic.SetAlpha(a)`, `sr.SetAlpha(a)` | RGB 유지하며 알파/HEX 변환 |
| `cg.SetVisible(bool)`, `cg.SetFadeSafe(alpha, interactable)` | `CanvasGroup` 일괄 제어 |

### `PrimitiveExtensions` (`unityExtension/PrimitiveExtensions.cs`)
```csharp
// 확률 & 범위
if (35f.PercentChance()) { /* 35% 확률 */ }
float clamped = hp.Clamp(0f, 100f);

// 시간 & 숫자 포맷
string time = 125f.ToTimeFormat();              // "02:05"
string comma = 1250000.ToCommaString();         // "1,250,000"
string shortEn = 1250000.ToShortUnit();         // "1.25M"
string shortKr = 1250000.ToShortUnit(true);     // "125만"

// 문자열 파싱
Color c = "#FF5500".ToColor();
int n = "42".ToInt();
```

### `ListExtensions` (`System/ListExtension.cs`)
```csharp
if (!items.IsNullOrEmpty())
{
    items.Shuffle();                                       // Fisher-Yates 셔플
    var safeItem = items.GetSafe(10, defaultItem);         // 인덱스 초과 방어
    var picked = items.PickWeighted(item => item.Weight);  // 가중치 기반 랜덤 뽑기
}
```

---

## 2. 시스템 & 데이터 유틸 (System)

### `JsonSaveSystem` (`System/JsonSaveSystem.cs`)
임시 파일(`.tmp`) 기록 후 원본 교체 + 백업(`.bak`) 복구 기능을 갖춘 로컬 JSON 세이브 시스템입니다.
```csharp
[System.Serializable]
public class PlayerSave { public int level; public BigInt64 gold; }

// 저장 (obfuscate: true 로 설정하면 XOR + Base64 간단 난독화)
JsonSaveSystem.Save("slot1", mySave, obfuscate: true);

// 불러오기 (손상 시 .bak 백업에서 자동 복구)
PlayerSave loaded = JsonSaveSystem.Load("slot1", obfuscate: true, defaultValue: new PlayerSave());
```

### `CooldownTimer` (`System/CooldownTimer.cs`)
Zero-GC `struct` 쿨타임·주기 타이머입니다.
```csharp
private CooldownTimer skillCd = new CooldownTimer(3.0f, startReady: true);

void Update()
{
    skillCd.Tick(Time.deltaTime);
    cooldownFillImage.fillAmount = skillCd.RemainingRatio; // 1 -> 0

    if (skillCd.IsReady && Input.GetKeyDown(KeyCode.Space))
    {
        CastSkill();
        skillCd.Reset();
    }
}
```

### `WaitCache` (`System/WaitCache.cs`)
코루틴에서 `new WaitForSeconds()` 반복 생성으로 인한 GC 할당을 줄입니다.
```csharp
yield return WaitCache.Seconds(0.1f);
yield return WaitCache.SecondsRealtime(0.5f);
yield return WaitCache.EndOfFrame;
```

### `EventBus` (`System/EventBus.cs`)
문자열 대신 구조체 타입으로 안전하게 통신하는 전역 이벤트 버스입니다.
```csharp
public struct GoldChangedEvent { public BigInt64 TotalGold; }

void OnEnable()  => EventBus.Subscribe<GoldChangedEvent>(OnGoldChanged);
void OnDisable() => EventBus.Unsubscribe<GoldChangedEvent>(OnGoldChanged);

// 발행
EventBus.Publish(new GoldChangedEvent { TotalGold = currentGold });
```

### `HitStop` & `SceneFader` (`System/HitStop.cs`, `System/SceneFader.cs`)
씬에 미리 배치하지 않아도 호출 시 자동 생성됩니다.
```csharp
// 타격 정지 (실시간 0.06초 동안 배속 0.02로 감속 후 자동 복구)
HitStop.Trigger(0.06f, 0.02f);

// 화면 페이드 아웃 -> 비동기 씬 로드 -> 페이드 인
SceneFader.LoadScene("Stage2", fadeDuration: 0.35f);

// 씬 전환 없이 페이드 중간에 액션 실행
SceneFader.FadeTransition(() => ResetStage(), fadeDuration: 0.3f);
```

---

## 3. 초대형 숫자 — 키우기/방치형 (Math)

### `BigInt64` & `BigFloat64` (`Math/BigInt64.cs`, `Math/BigFloat64.cs`, `Math/BigNumberUnit.cs`)
- **단위 규칙**: `10,000 = 1A`, `10,000A = 1B`, `10,000B = 1C`, ..., `Z → AA → AB → ...` (무한 알파벳 단위)
- 순수 `struct` (Zero-GC) + Unity Inspector 직렬화 + 사칙연산(`+`, `-`, `*`, `/`)·비교·문자열 파싱 지원

```csharp
BigInt64 gold = BigInt64.Parse("9500");
gold += 500;                          // 10000 -> "1A"
gold *= 10000;                        // "1B"
Debug.Log(gold.ToDisplayString(2));   // "1B"

BigFloat64 dps = new BigFloat64(1.25, 3); // "1.25C"
dps = BigFloat64.Pow(dps, 1.5);
```

---

## 4. 모션 & 게임 손맛 연출 (Movement / Animation)

### `ZoomOn` (`Movement/ZoomOn.cs`, `Editor/ZoomOnEditor.cs`)
- **이징 프리셋 (`ZoomEaseType`)**: `Custom`, `Linear`, `EaseIn/Out/InOutQuad`, `Cubic`, `EaseOutBack`, `EaseOutElastic`, `EaseOutElasticHold`(크게 유지 후 다중 바운스), `EaseOutBounce`, `Punch`, `ConstantOne/Zero`, `Shrink*` (`1 → 0` 감소 계열)
- **안전 초기화 & 편의 기능**: `EnsureInit()`, `RecaptureOrigin()`, `useUnscaledTime`, `PlayForward()`, `PlayBackward()`, `PlayAndBackward(holdSeconds)` (완료 후 `bBackward = false` 자동 복구)
- **에디터 프리뷰**: Inspector 하단 버튼(`PLAY`, `PLAY-Back`, `PLAY & Back`, `STOP`, `RESET`, `Init / 원점 재캡처`)으로 Edit/Play 모드 즉시 미리보기

```csharp
zoomOn.SetScaleEase(ZoomEaseType.EaseOutElasticHold);
zoomOn.PlayAndBackward(holdSeconds: 0.6f, onComplete: () => Debug.Log("왕복 완료"));
```

### `CameraShake` (`Movement/CameraShake.cs`)
```csharp
// Camera.main에 자동 부착 후 쉐이크 실행
CameraShake.ShakeMain(intensity: 0.5f, duration: 0.25f);
```

### `HitFlash` (`Animation/HitFlash.cs`)
`SpriteRenderer`, `UI Graphic`, 3D `MeshRenderer`(`MaterialPropertyBlock` 사용) 모두 지원합니다.
```csharp
hitFlash.Flash(Color.white, duration: 0.08f, count: 2);
```

---

## 5. UI 유틸리티 (UI)

### `TypewriterText` & `TypewriterSettingsSO` (`UI/TypewriterText.cs`, `UI/TypewriterSettingsSO.cs`)
- `uGUI Text`, `TextMeshPro (TMP_Text)`, 3D `TextMesh` 모두 지원
- **통합 설정**: `Create → Util → Typewriter Settings`로 에셋 생성 후 `Resources/TypewriterSettings.asset`에 두거나 `Shared Settings` 슬롯에 연결하면 타이핑 속도·글자 사운드(`SndClass`)·구두점 멈춤을 전역으로 통일 가능
```csharp
typewriter.Play("안녕하세요! <color=#FFD700>환영합니다.</color>", () => Debug.Log("출력 완료"));
// 대화창 클릭 시 즉시 전체 출력
if (typewriter.IsTyping) typewriter.Skip();
```

### `NumberRoller` (`UI/NumberRoller.cs`)
`TMP_Text`, `uGUI Text`, `ImageNumber` 공용 숫자 카운트업 연출
```csharp
numberRoller.RollTo(50000, duration: 0.8f, onComplete: () => Debug.Log("집계 완료"));
```

### `FloatingTextSpawner` (`UI/FloatingTextSpawner.cs`)
```csharp
FloatingTextSpawner.Spawn(enemy.transform.position, "-1.5A", Color.yellow, scale: 1.2f);
```

### `FlyToTargetUI` (`UI/FlyToTargetUI.cs`)
```csharp
flyToTargetUI.PlayFromWorld(rewardWorldPos, goldHudRect, count: 10, onAllComplete: () => UpdateGoldUI());
```

### `ButtonFeedback` / `ToastMessage` / `SafeAreaFitter`
- **`ButtonFeedback`**: 버튼 오브젝트에 부착만 하면 눌림 스케일 탄성 + 클릭 사운드 자동 적용
- **`ToastMessage`**: `ToastMessage.Show("골드가 부족합니다", 1.8f);`
- **`SafeAreaFitter`**: 모바일 루트 패널에 부착하면 노치/펀치홀 영역 자동 보정

---

## 6. 범용 캡처 쉐이더 이펙트 (CaptureEffect)

- **`ObjectCaptureRig`**: 3D 오브젝트뿐만 아니라 `WorldSpace`, `ScreenSpace-Camera`, `ScreenSpace-Overlay` UI `Canvas → Image`까지 대상 1개씩 투명 배경으로 단독 캡처
- **`ObjectBlackHoleEffect`** (`Util/ObjectBlackHoleSwirl`): 지정 지점으로 소용돌이치며 늘어나 빨려 들어가고(`Play`) 바뀐 모습으로 반대로 튀어나옴(`PlayEject` / `PlaySwap`)
- **`ObjectTornadoEffect`** (`Util/ObjectTornadoSweep`): 중앙 축을 쳐다보며 3D 나선 공전으로 화면 상단까지 상승하며 축소 소멸
- 각 대상별 개별 딜레이/지속시간 + 도착 시 쿵 박힘/떨림(`Complete_Bomb` & `sndBomb`) 지원

```csharp
blackHoleEffect.PlaySwap(
    onSwapTargets: () => { /* 오브젝트/카드 모양 교체 */ },
    onComplete: () => Debug.Log("교체 연출 완료")
);
```

---

## 7. 에디터 도구 (Editor)

| 메뉴 / 도구 | 설명 |
|---|---|
| `Tools/Util/Missing Script Cleaner` | 현재 씬 또는 프로젝트 전체 프리팹에서 깨진(Missing) 스크립트 검색 및 일괄 제거 |
| `DefineManagerWindow` | `#define` 전처리기 심볼 관리 |
| `EnumManagerWindow` | 글로벌 Enum 생성 및 관리 |
| `AssetCleaner` / `FindReferencesInScene` | 미사용 에셋 정리 및 씬 내 참조 검색 |
| `ZoomOnEditor` | Edit/Play 모드 즉시 미리보기 컨트롤 |
