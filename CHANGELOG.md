# Changelog

`Steamless-hwa`의 주요 변경 이력을 기록합니다. (기반: atom0s/Steamless v3.1.0.5)

## [3.1.1.0] - 2026-12-09

### 버그 수정 (Fixes)
- **PE32/PE64 오버레이 계산 버그 수정** (`Pe32File`, `Pe64File`): 마지막 섹션이 BSS(`SizeOfRawData == 0`)이거나 물리 오프셋이 비정렬된 PE 파일에서 파일 앞부분부터 오버레이로 오인 복사하던 문제를 모든 섹션의 최대 물리 끝 오프셋(`max(PointerToRawData + SizeOfRawData)`) 계산으로 해결.
- **PE 인스턴스 재사용 시 잔여 상태 초기화** (`Pe32File`, `Pe64File`): `Parse()` 시작 시 `OverlayData = null` 초기화 추가.
- **GUI 자동 선택 플러그인 조기 중단 버그 수정** (`AutomaticPlugin`): `FirstOrDefault()`로 인해 첫 번째 `CanProcessFile == true` 플러그인이 실패 시 후속 호환 플러그인을 시도하지 않던 문제를 CLI와 동일하게 순차 폴백 + 개별 예외 격리로 수정.
- **비관리 암호화 리소스 누수 수정** (`Variant30.x86`, `Variant30.x64`, `Variant31.x86`, `Variant31.x64`): `Step5()`의 `AesHelper`에 `using` 블록 적용.
- **구조체 직렬화 안전성 수정** (`PeCommon.GetStructureBytes`): 방금 할당한 비초기화 메모리에 `fDeleteOld: true`를 넘기던 잠재적 힙 손상 위험을 `false`로 수정.
- **Variant 3.0 x64 상태 초기화 누락 수정**: `ProcessFile()` 시작 시 `TlsOepOverride = 0` 초기화 추가.
- **GUI 입력 예외 방어** (`MainWindowViewModel`): 우클릭 `DragMove()` 예외 방지(`MouseButton.Left` 확인) 및 하이퍼링크 `UseShellExecute = true` 안전 실행.

### 성능 병목 개선 (Performance)
- **패턴 스캐너 가속** (`PeCommon.FindPattern`): `Array.IndexOf` 기반 스캔 + 2-anchor(첫/마지막 고정 바이트) 사전 비교로 대용량 PE 패턴 스캔 가속.
- **언패커 섹션 기록 루프 최적화** (Variant 2.0/2.1/3.0/3.1 6종): 루프 내 O(N) `Sections.IndexOf(section)` 호출 제거.
- **AutomaticPlugin DLR 오버헤드 제거**: `dynamic` 제거 후 정적 `Pe32File`/`Pe64File` 분기 사용.
- **어셈블리 리졸버 캐시 개선** (`PluginLoader`, `App`, `Steamless.CLI`): 미발견 어셈블리의 `null` 영구 캐싱 방지 및 `PluginLoader` 내 캐시 공유·`ReflectionTypeLoadException` 부분 복구 지원.

### 업데이트 내성 및 방어 강화 (Hardening)
- **손상 PE 방어** (`Pe32File`, `Pe64File`, `Pe32Helpers`, `Pe64Helpers`): 섹션 헤더 테이블 경계 검증, `File.ReadAllBytes` 예외 방어, TLS 콜백 `AddressOfCallBacks < ImageBase` 언더플로우 방어, `GetAlignment` 32비트 오버플로우 방어, 체크섬 오프셋 파일 길이 검증 추가.
- **언패커 7종 전수 경계 검증**: 헤더·페이로드·SteamDRMP 복사 및 `BitConverter` 오프셋 경계 검증, `Variant21.x86`의 `aes.Decrypt == null` 체크 추가.
- **암호화/스트림 유틸 방어** (`SteamStubCrypto`, `AesHelper`, `FileStreamExtensions`): `SteamDrmpDecryptPass2` null/키 길이 검증, `RebuildIv` IV 길이 검증, `WriteBytes` null/빈 버퍼 방어.
- **CLI 개선** (`Steamless.CLI`): `-v` / `--version` 옵션 추가, 배너 버전 표시, 개별 플러그인 예외 격리.

### 빌드·테스트·배포 (Build & Release)
- 버전 업: `Steamless` `3.1.1.0`, `Steamless.CLI` `3.1.1.0`, `Steamless.API` `1.0.0.9`.
- `build.ps1 -Package` 스위치 추가: `build\Steamless-hwa-v<version>.zip` 배포 아카이브 자동 생성 및 SHA-256 해시 출력.
- `Steamless.Tests` 단위 테스트 10개 → 14개 확장(오버레이/BSS, 손상 섹션 테이블, 2-anchor 대용량 패턴 스캔, 암호화/정렬 방어 테스트 추가).

## [3.1.0.5-hwa] - 2026-04

- 전 프로젝트 `.NET Framework 4.8` 통일 및 `Directory.Build.props` 병렬/증분 빌드 최적화.
- `build.ps1` 자동화 스크립트 및 `Steamless.Tests` 단위 테스트 프로젝트 도입.
- `PeCommon`, `SteamStubCrypto`, `PluginLoader` 공용 계층 추출 및 `AssemblyResolve` 부트스트랩 재귀 수정.
- `Variant21.x86`, `Variant30.x86`, `Variant31.x64` 핵심 버그 수정 및 UI 로그 뷰/시작 파이프라인 성능 개선.
