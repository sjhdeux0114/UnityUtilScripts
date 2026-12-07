# Unity Util Scripts (`com.sjh.unityutilscripts`)

유니티 프로젝트 개발을 위한 유틸리티 스크립트, 트윈·쉐이더 연출, 확장 메서드, 에디터 도구 모음 패키지입니다.

- GitHub 저장소 및 전체 기능 문서: https://github.com/sjhdeux0114/UnityUtilScripts/blob/main/docs/FEATURES.md

## 설치 URL (UPM)

```text
https://github.com/sjhdeux0114/UnityUtilScripts.git?path=/Assets/Util
```

## 주요 모듈 (v1.4.0)
- **Extensions**: `UnityExtensions`, `PrimitiveExtensions`, `ListExtensions`
- **System**: `JsonSaveSystem`, `CooldownTimer`, `WaitCache`, `EventBus`, `HitStop`, `SceneFader`, `CoroutineUtil`
- **Math**: `BigInt64`, `BigFloat64`, `BigNumberUnit` (`10000 = 1A, 10000A = 1B ...`)
- **Motion & Feel**: `ZoomOn` (`ZoomEaseType` + `PlayAndBackward`), `CameraShake`, `HitFlash`
- **CaptureEffect**: `ObjectCaptureRig`, `ObjectBlackHoleEffect`, `ObjectTornadoEffect` (3D & UI Canvas 공용)
- **UI**: `TypewriterText` (`TypewriterSettingsSO`), `NumberRoller`, `FloatingTextSpawner`, `FlyToTargetUI`, `ButtonFeedback`, `ToastMessage`, `SafeAreaFitter`
- **Editor**: `MissingScriptCleanerWindow`, `ZoomOnEditor`, `DefineManagerWindow`, `EnumManagerWindow`, `AssetCleaner`
