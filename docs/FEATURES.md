# Unity Util Scripts — 전체 기능 가이드 (`v1.4.0`)

`com.sjh.unityutilscripts` 패키지에 포함된 **모든 모듈(140+ 스크립트)**의 구조, 역할, 메뉴 경로, 사용 예제를 카테고리별로 정리한 전체 레퍼런스입니다.

## 목차
1. [확장 메서드 (Extensions)](#1-확장-메서드-extensions)
2. [시스템 & 코어 유틸 (System)](#2-시스템--코어-유틸-system)
3. [수학 & 확률 & 초대형 숫자 (Math)](#3-수학--확률--초대형-숫자-math)
4. [이동 · 회전 · 트윈 · 카메라 (Movement)](#4-이동--회전--트윈--카메라-movement)
5. [범용 캡처 쉐이더 이펙트 (CaptureEffect)](#5-범용-캡처-쉐이더-이펙트-captureeffect)
6. [애니메이션 & 스프라이트 & 머티리얼 (Animation)](#6-애니메이션--스프라이트--머티리얼-animation)
7. [사운드 관리 (Audio)](#7-사운드-관리-audio)
8. [UI 컴포넌트 & UITween (UI / UITween)](#8-ui-컴포넌트--uitween-ui--uitween)
9. [GIF 디코더 & 플레이어 (GIF)](#9-gif-디코더--플레이어-gif)
10. [스텝 기반 이벤트 시스템 (EventSystem)](#10-스텝-기반-이벤트-시스템-eventsystem)
11. [커스텀 인스펙터 어트리뷰트 (CustomInspector)](#11-커스텀-인스펙터-어트리뷰트-custominspector)
12. [커스텀 스프라이트 패커 (SpritePacker)](#12-커스텀-스프라이트-패커-spritepacker)
13. [에디터 도구 & 윈도우 (Editor)](#13-에디터-도구--윈도우-editor)

---

## 1. 확장 메서드 (Extensions)

### `UnityExtensions` (`unityExtension/UnityExtensions.cs`)
| 구분 | 메서드 | 설명 |
|---|---|---|
| Null 안전 | `IsValid()`, `GetSafe()`, `SetActiveSafe(bool)`, `SetEnabledSafe(bool)` | Unity 가짜 Null 방어 및 중복 `SetActive` 방지 |
| 컴포넌트/레이어 | `GetOrAddComponent<T>()`, `SetLayerRecursively(int)`, `SetRenderersEnabled(bool)`, `DestroyAllChildren()` | 컴포넌트 자동 추가, 자식 포함 레이어/렌더러 일괄 제어 |
| Transform | `SetPositionX/Y/Z()`, `SetLocalPositionX/Y/Z()`, `SetLocalScaleX/Y/Z()`, `ResetLocal()` | 단일 축 좌표/스케일 수정 및 로컬 초기화 |
| Vector | `WithX/Y/Z()`, `FlatY()`, `WithX/Y()` | 불변 벡터 단일 축 교체 및 Y=0 평면 벡터 |
| RectTransform | `SetAnchoredPosX/Y()`, `SetStretchFull()`, `WorldToCanvasPos(cam, worldPos)` | UI 앵커/스트레치 단축 및 3D→UI 좌표 변환 |
| UI / Color | `SetTextSafe()`, `SetSpriteSafe()`, `SetColorSafe()`, `SetMaterialSafe()`, `WithAlpha()`, `ToHex()`, `SetAlpha()`, `SetFadeSafe()`, `SetVisible()` | RGB 유지 알파 제어, HEX 변환, CanvasGroup 일괄 제어 |
| Audio | `PlaySafe(clip)` | 재생 중이 아닐 때만 중복 없이 오디오 재생 |

### `PrimitiveExtensions` (`unityExtension/PrimitiveExtensions.cs`)
| 메서드 | 예시 / 설명 |
|---|---|
| `PercentChance()` | `35f.PercentChance()` → 35% 확률로 `true` |
| `ToTimeFormat()` | `125f.ToTimeFormat()` → `"02:05"` |
| `ToCommaString()` | `1250000.ToCommaString()` → `"1,250,000"` |
| `ToShortUnit(koreanUnit)` | `1250000.ToShortUnit()` → `"1.25M"` / `(true)` → `"125만"` |
| `Clamp()`, `IsBetween()`, `LerpTo()`, `Roll()`, `IsEven()`, `IsOdd()` | 수치 범위 제한, 보간, 랜덤 주사위 |
| `IsNullOrEmpty()`, `IsPresent()`, `ToInt()`, `ToFloat()`, `ToEnum<T>()`, `ToColor()` | 문자열 안전 파싱 및 `#RRGGBB` → `Color` |
| `ContainsLayer(int)` / `Toggle()` / `GetRandom()` / `DistanceTo()` / `ToVector2D()` | LayerMask 체크, bool 토글, 리스트 랜덤, 거리 계산 |

### `ListExtensions` (`System/ListExtension.cs`) & `DOTweenExtensions` (`System/DOTweenExtensions.cs`)
- **`ListExtensions`**: `Shuffle()` (Fisher-Yates), `IsNullOrEmpty()`, `GetSafe(index, defaultVal)`, `TryGetRandom(out T)`, `PickWeighted(weightSelector)` (가중치 기반 랜덤 뽑기), `ForEachSafe(action)`
- **`DOTweenExtensions`**: `CurveX`, `CurveY`, `CurveScale` 기반의 커브 오프셋 이동 DOTween 확장

---

## 2. 시스템 & 코어 유틸 (System)

### 데이터 저장 · 타이머 · 이벤트 · 코루틴
| 스크립트 | 설명 |
|---|---|
| **JsonSaveSystem** | `Application.persistentDataPath` 기반 로컬 JSON 세이브/로드. 임시 파일(`.tmp`) 원자 교체 + `.bak` 자동 복구 + XOR/Base64 난독화 지원 |
| **CooldownTimer** | Zero-GC `struct` 쿨타임·주기 타이머 (`Tick`, `TickAndAutoReset`, `Progress`, `RemainingRatio`, `IsReady`) |
| **WaitCache** | 코루틴 `WaitForSeconds` / `WaitForSecondsRealtime` / `EndOfFrame` / `FixedUpdate` 캐시 (GC 절감) |
| **EventBus** | 타입 안전 전역 이벤트 버스 (`Subscribe<T>`, `Unsubscribe<T>`, `Publish<T>`) |
| **CoroutineUtil** (`CoroutineUtils.cs`) | 전역/MonoBehaviour 코루틴 헬퍼 (`Delay`, `NextFrame`, `EndOfFrame`, `WaitUntil`, `Repeat`, `WithTimeout`) |
| **CoroutineList** | 여러 이벤트 그룹(`CoEventGroup`)을 순차 코루틴으로 실행하는 리스트 컨트롤러 |
| **HitStop** | 타격/당첨 순간 `Time.timeScale`을 짧게 낮췄다 자동 복구 (`HitStop.Trigger(0.06f, 0.02f)`) |
| **SceneFader** | 한 줄 페이드 인/아웃 및 비동기 씬 전환 (`SceneFader.LoadScene("Stage2", 0.35f)`, `FadeTransition`) |

### 아키텍처 · 오브젝트 수명 · 유틸리티
| 스크립트 | 설명 |
|---|---|
| **Singleton** | 제네릭 MonoBehaviour 싱글톤 베이스 클래스 |
| **StateMachine** | `BaseState`, `CharacterStateType` 기반 범용 유한 상태 머신(FSM) |
| **PoolingObject** | 오브젝트 풀링 관리 컴포넌트 |
| **AutoHide / DelayActive / DestroyObj** | 시간 경과 후 자동 숨김(페이드/비활성), 지연 활성화, 자동 파괴 |
| **SendMsg / OnPressEvent / OnTiming** | 대상 메시지 전달, 버튼/오브젝트 누름 이벤트, 타이밍 트리거 |
| **LoadLevel / SetResolution / fps** | 씬 로드, 화면 해상도 강제 설정, FPS 카운터 표시 |
| **Logger / SaveScreenShot / InternetTime** | 로그 유틸, 스크린샷 저장, 인터넷 GMT→KST 서버 시간 조회 |
| **RegistryManager / DriveCheck / KeyControl** | Windows 레지스트리 관리, 드라이브 용량/존재 확인, 키 입력 제어 |
| **DefineData / FND_Data / FND_Image / FND_ImageData / FND_SpriteInfo** | 공용 포인트/복사 구조체(`I_POINT`, `F_POINT`, `ObjectCopy`) 및 7-세그먼트(FND) 숫자 디스플레이 데이터/이미지 |

```csharp
// JsonSaveSystem + CooldownTimer + EventBus 사용 예
JsonSaveSystem.Save("slot1", mySaveData, obfuscate: true);
var data = JsonSaveSystem.Load<MySave>("slot1", obfuscate: true);

private CooldownTimer cd = new CooldownTimer(2.0f, startReady: true);
if (cd.Tick(Time.deltaTime)) { Fire(); cd.Reset(); }

EventBus.Publish(new ScoreChangedEvent { Score = 500 });
SceneFader.LoadScene("Lobby", 0.35f);
```

---

## 3. 수학 & 확률 & 초대형 숫자 (Math)

| 스크립트 | 설명 |
|---|---|
| **BigInt64 / BigFloat64 / BigNumberUnit** | 키우기·방치형 게임용 초대형 숫자 구조체 (`10000 = 1A`, `10000A = 1B`, ..., `Z → AA → AB` 무한 단위). Zero-GC `struct`, Inspector 직렬화, 사칙연산, `Parse("1.5A")`, `ToDisplayString()` 지원 |
| **PRandom / WRandom** (`PRandom.cs`) | 워크래프트3·도타2 방식의 **PRD(의사 무작위 분포)** 확률 계산기(연속 실패 시 확률 누적 보정) 및 가중치 랜덤 |
| **MathUtil / RandomUtil / RandomPure** (`MathUtil.cs`) | Enum 가중치 랜덤 뽑기, 범위 랜덤 카운트(`_RND_COUNT`, `_RND_COUNT_F`, `_RND_TIME`), 수학 유틸리티 |

```csharp
BigInt64 gold = BigInt64.Parse("9500");
gold += 500;                        // "1A"
gold *= 10000;                      // "1B"
Debug.Log(gold.ToDisplayString(2)); // "1B"
```

---

## 4. 이동 · 회전 · 트윈 · 카메라 (Movement)

### 핵심 트윈 & 모션
| 스크립트 | 설명 |
|---|---|
| **ZoomOn / zoomOnPlay** | 커브/이징 프리셋(`ZoomEaseType`: `EaseOutBack`, `EaseOutElasticHold`, `Shrink*`, `ConstantOne/Zero` 등) 기반 Scale/Alpha/Move/Rotate 연출. `EnsureInit()`, `RecaptureOrigin()`, `useUnscaledTime`, `PlayAndBackward()`(자동 왕복 + `bBackward` 자동 초기화), Edit 모드 버튼 미리보기 지원 |
| **MoveTween / ScaleTween** | 웨이포인트(`Waypoint`) 기반 이동 트윈 및 스케일 트윈 |
| **MovePathPos / MoveTarget / OpenMove / OpenMoveScritable** | 경로 이동, 타겟 이벤트 연동 이동, 방향·속도 기반 개별 오픈 이동 |
| **Ani_Move_Control** | Animator와 이동 경로를 연동하는 이동 제어기 |
| **CameraShake / ShakeObject / ShakeCurve** | Perlin Noise 2D/3D 범용 카메라 쉐이크(`CameraShake.ShakeMain(0.5f, 0.25f)`), 오브젝트 커브/랜덤 흔들림 |

### 추적 · 회전 · 단순 이동 · 환경
| 스크립트 | 설명 |
|---|---|
| **SimpleFollow / SmoothFollow2 / MainCamFollow / FollowObject / FollowPosition / FollowPostionStep / FollowTarget / WantPointFollow** | 타겟 위치·회전 부드러운 추적, 단계별 추적, 카메라 추적 |
| **MoveFoward / MoveLerp / MoveLooping / MoveObject / MoveUpdown / RandomXYMove / RandomPosition** | 전진, 선형 보간, 왕복 루프, 상하 부유, 랜덤 이동/배치 |
| **CenterRotateRound / RotationAround / RotationObject / RotationObjectSimple / RotateActiveObject / LookAtTaeget** | 공전 회전, 자전, 타겟 바라보기(LookAt) |
| **TrailEffectPooled / FillCameraPlane** | 풀링 기반 트레일 이펙트, 카메라 평면에 맞춰 오브젝트 크기 자동 맞춤 |
| **SkyBoxChange / SkyExposeData / skyRotate** | 스카이박스 교체, 노출값 제어, 스카이박스 회전 |
| **ActiveAction / RandomActiveObj / RandomActiveObject** | 활성화 시 액션 트리거 및 랜덤 자식 오브젝트 활성화 |

---

## 5. 범용 캡처 쉐이더 이펙트 (CaptureEffect)

3D 오브젝트는 물론 **`WorldSpace`, `ScreenSpace-Camera`, `ScreenSpace-Overlay` UI(`Canvas → Image`)**까지 대상 1개씩 투명 배경 `RenderTexture`로 단독 캡처해 쉐이더 연출을 적용합니다.

| 파일 | 설명 |
|---|---|
| **ObjectCaptureRig** | 공유 리소스 허브 (`Targets[]`, `SourceCamera`, `RenderTexture[]`, `RawImage[]`, 카드/오브젝트 숨김·복구, `Complete_Bomb` 도착 쿵 박힘/떨림 임팩트) |
| **ObjectShaderEffectBase** | 공통 추상 베이스 (`Play`, `PlayReturn`, `PlaySwap`, 개별 `TargetTiming`, 1프레임 대기 텍스처 갱신 대응) |
| **ObjectBlackHoleEffect** (`Util/ObjectBlackHoleSwirl`) | 지정 블랙홀 지점으로 소용돌이치며 늘어나 빨려 들어가고(`Play`) 바뀐 모습으로 반대로 튀어나옴(`PlayEject` / `PlaySwap`). 들어감/나옴 모든 파라미터 독립 설정 |
| **ObjectTornadoEffect** (`Util/ObjectTornadoSweep`) | 원래 형태를 유지한 채 중앙 토네이도 축을 쳐다보며 3D 나선 공전으로 화면 상단까지 상승하며 축소 소멸 |

---

## 6. 애니메이션 & 스프라이트 & 머티리얼 (Animation)

| 스크립트 | 설명 |
|---|---|
| **SimpleSpriteAnimator / SimpleSpriteInfo** | 가벼운 스프라이트 시퀀스 애니메이터 (단일/루프/이벤트 지원) |
| **SpriteGroupAnimator / ImageAnimationInfo** | 상태(`SpriteGroupState`) 기반 멀티 스프라이트 그룹 애니메이터 + 프레임 이벤트 |
| **ImageAnimation / ImageAnimationCustom** | uGUI `Image` 프레임 시퀀스 재생 및 커스텀 연계 애니메이션 |
| **MaterialAnimation / MaterialChange / MaterialChangeAni / MaterialChangeGroup** | 머티리얼·텍스처 시퀀스 교체 및 그룹 애니메이션 |
| **UvAnimation / UVTextureAnimator / SpiralSprite** | 머티리얼 UV 스크롤/시트 애니메이션, 나선 스프라이트 연출 |
| **HitFlash** | 피격/강조 시 `SpriteRenderer` / `UI Graphic` / 3D `MeshRenderer`(`MaterialPropertyBlock`) 짧은 반짝임 |
| **aniMationSpeed / randomAniTrigger** | Animator 재생 배속 조절 및 랜덤 트리거 발동 |

---

## 7. 사운드 관리 (Audio)

| 스크립트 | 설명 |
|---|---|
| **SoundManager** | `SndClass`(클립·볼륨·타입), `AudioGroup`, `SOUND_TYPE` 기반 전역 BGM / SFX 채널 관리 |
| **SoundEventBus** | 정적 이벤트 버스로 전역 어디서든 BGM/SFX/볼륨 제어 명령 발행 |
| **PlaySound / OnSound / PlayOnWakeBGM / SoundVol / AudioPreviewer** | 컴포넌트 부착형 효과음·BGM 자동 재생, 볼륨 연동, 인스펙터 오디오 미리듣기 |

---

## 8. UI 컴포넌트 & UITween (UI / UITween)

| 스크립트 | 설명 |
|---|---|
| **TypewriterText / TypewriterSettingsSO** | `Text` / `TMP_Text` / 3D `TextMesh` 공용 한 글자씩 타이핑. 통합 설정 에셋(`Create → Util → Typewriter Settings`)으로 전역 타이핑 속도·글자 사운드·구두점 멈춤 관리, RichText 태그 보존, `Skip()` 지원 |
| **NumberRoller** | `TMP_Text` / `Text` / `ImageNumber` 공용 숫자 카운트업/다운 롤링 (`ZoomEaseType` 이징 + 콤마 + 틱 사운드) |
| **FloatingTextSpawner** | 데미지·획득 문구(`"-1.5A"`, `"CRITICAL!"`) 풀링 플로팅 텍스트 스포너 |
| **FlyToTargetUI** | 보상 아이콘 다수가 확산 후 베지어 곡선으로 목표 HUD(`RectTransform`)에 날아가 꽂히는 연출 |
| **ButtonFeedback** | 버튼 눌림 탄성 스케일 + `SndClass` 클릭 사운드 자동 피드백 |
| **ToastMessage** | 전역 알림 토스트 (`ToastMessage.Show("저장되었습니다", 1.8f)`) |
| **SafeAreaFitter** | 모바일 노치/펀치홀 `Screen.safeArea` 자동 대응 |
| **SmoothGridLayout** | `GridLayoutGroup` 상속 + 자식 재배치 시 부드러운 슬라이드 보간 이동 |
| **ImageNumber / ImageNumber_Time / DigitFontAsset / DigitFontText** | 스프라이트 기반 이미지 숫자, 타이머 숫자, 커스텀 디짓 폰트 텍스트 |
| **ToggleImage / ToggleImageSystem / OnOffAni / ImageTrail / UIFlip / UIRainbowMeshEffect** | 토글 이미지 전환, On/Off 연출, UI 잔상 트레일, 좌우/상하 반전, 무지개 버텍스 컬러 효과 |
| **UITween / EasyTween / ClickedWaveAnimation** | UI Position/Scale/Rotation/Fade 트윈 시스템 및 클릭 파동 이펙트 |

---

## 9. GIF 디코더 & 플레이어 (GIF)

| 스크립트 | 설명 |
|---|---|
| **GifDecoder** | 순수 C# 애니메이션 GIF 바이너리 디코더 (`GifFrames` 프레임/지연시간 추출) |
| **GifLoader** | 로컬 경로·StreamingAssets·URL에서 `UnityWebRequest`로 GIF 비동기 로드 |
| **GifPlayerUI** | uGUI `RawImage`에 디코딩된 GIF를 루프 재생·일시정지·재개하는 컴포넌트 |

---

## 10. 스텝 기반 이벤트 시스템 (EventSystem)

| 스크립트 | 설명 |
|---|---|
| **BaseStepEvent / StepData / CharacterDefinition / StepCharacterWeight** | 스테이지·스텝별 가중치와 조건 규칙에 따라 캐릭터/이벤트 결과를 추첨·실행하는 데이터 주도형 이벤트 시스템 (`Window/Event System Simulator`로 에디터 시뮬레이션 지원) |

---

## 11. 커스텀 인스펙터 어트리뷰트 (CustomInspector)

`[ExtendedInspector]` 또는 `InspectorBase`와 함께 사용하는 Odin 스타일 경량 인스펙터 어트리뷰트 모음입니다.

- **레이아웃**: `[TabGroup]`, `[BoxGroup]`, `[HorizontalGroup]`, `[Title]`, `[Inline]`, `[NoView]`, `[Viewer]`
- **조건/검증**: `[ShowIf]`, `[ReadOnly]`, `[Required]`, `[Optional]`, `[AssetsOnly]`, `[SceneObjectsOnly]`
- **입력 위젯**: `[InspectorButton]`, `[MinMaxSlider]`, `[ProgressBar]`, `[ValueDropdown]`, `[ColorPreset]`, `[Suffix]`, `[EnumLabel]`, `[ExtendedTooltip]`
- **유니티 선택기**: `[SceneName]`, `[Tag]`, `[Layer]`, `[SortingLayer]`, `[AnimatorParam]`, `[InputAxis]`, `[FolderPath]`, `[AssetList]`, `[FindChild]`, `[OnValueChanged]`

---

## 12. 커스텀 스프라이트 패커 (SpritePacker)

| 파일 / 메뉴 | 설명 |
|---|---|
| **CustomSpritePackerWindow** (`Tools/Custom Sprite Packer`) | 선택한 스프라이트들을 커스텀 아틀라스 텍스처로 패킹하고 `CustomSpriteAtlasData` 메타 에셋 생성 |

---

## 13. 에디터 도구 & 윈도우 (Editor)

### 독립 에디터 윈도우 & 메뉴 도구
| 메뉴 경로 | 스크립트 | 설명 |
|---|---|---|
| `Tools/Util/Missing Script Cleaner` | `MissingScriptCleanerWindow` | 씬 또는 프로젝트 전체 프리팹의 깨진(Missing) 스크립트 검색 및 일괄 제거 |
| `Tools/Find Unused Assets` | `AssetCleaner` | 프로젝트 내 미사용 에셋 검색 및 정리 |
| `Tools/Define Manager` | `DefineManagerWindow` | `#define` 전처리기 심볼 관리 창 |
| `Tools/Texture Batch Dropper (텍스처 일괄 드롭)` | `TextureDropTool` | 텍스처 다중 드래그&드롭 일괄 처리 도구 |
| `Tools/Custom Sprite Packer` | `CustomSpritePackerWindow` | 커스텀 스프라이트 아틀라스 패커 |
| `Tools/PlayerPref삭제` 외 3종 | `SjhUtilEditor` | PlayerPrefs 초기화, 컴포넌트 일괄 삭제, 잘못된 컴포넌트 검색 |
| `Window/Animation Event Copier` | `AnimationEventCopier` | AnimationClip 간 이벤트 일괄 복사 |
| `Window/Animation Enum Manager` | `EnumManagerWindow` | 글로벌 Enum 생성 및 관리 |
| `Window/Event System Simulator` | `BaseEventSimulatorWindow` | 스텝 이벤트 확률·결과 시뮬레이터 |
| `Window/Create Obj` | `CreateObject` | 오브젝트 빠른 생성 도구 |
| `Stage Event/Create New Event` | `CreateEventWizard` | 새 스테이지 이벤트 에셋 생성 마법사 |
| `GameObject/Find References In Scene` | `FindReferencesInScene` | 현재 씬에서 특정 오브젝트를 참조하는 모든 컴포넌트 검색 |
| `Assets/Create/Create SpriteGroup from Selection` | `SpriteGroupEditor` | 선택한 스프라이트들을 자연 정렬(Natural Sort)해 `SpriteGroup` 에셋 자동 생성 |

### 커스텀 인스펙터 & 프로퍼티 드로어
- **컴포넌트 인스펙터**: `ZoomOnEditor`, `MoveTweenEditor`, `ScaleTweenEditor`, `MovePathPosEditor`, `MoveTargetEditor`, `OpenMoveEditor`, `Ani_Move_Editor`, `SimpleFollowEditor`, `ImageAnimationEditor`, `ImageNumberEditor`, `SimpleSpriteAnimatorEditor`, `SimpleSpriteInfoEditor`, `SpriteGroupAnimatorEditor`, `SmoothGridLayoutEditor`, `CoroutineListEditor`, `BaseStepEventEditor`, `InspectorEditors`
- **프로퍼티 드로어**: `SndClassDrawer`, `AudioClipDrawer`, `EnumLabelDrawer`, `ExtendedTooltipDrawer`, `GlobalEnumDrawer`, `RndCountDrawer`, `ScriptableObjectInlineDrawer`, `SpriteGroupHierarchyDragHandler`
