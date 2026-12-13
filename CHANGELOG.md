# Changelog

`Steamless-hwa`의 주요 변경 이력을 기록합니다. (기반: atom0s/Steamless v3.1.0.5)

## [Unreleased]

### 업데이트 내성 강화 (Update Resilience)
- **SteamStub 3.0/3.1 패턴 독립 헤더 시그니처 폴백** (`Variant31.x64`, `Variant31.x86`, `Variant30.x64`, `Variant30.x86`): 스텁 리컴파일·컴파일러 업데이트로 `.bind` 어셈블리 패턴이 바뀌더라도 EP 및 모든 TLS 콜백 직전의 XOR 헤더 시그니처(`0xC0DEC0DF` / `0xC0DEC0DE`)를 직접 검증해 감지·언팩하도록 폴백 추가 (`Variant31.x64` 스캔 범위 `0x3000` -> `0x10000` 확대).
- **다중 TLS 콜백 순회 및 TLS 복구 버그 수정** (`Variant30/31 x86·x64`): 첫 번째 콜백(`[0]`)만 검사하던 제한을 전수 순회로 개선하고, `Variant30.x64` `RebuildTlsCallbackInformation`의 섹션 조회 RVA/파일 오프셋 혼동 및 콜백 인덱스 오프셋 버그 수정, `Step5` 코드 섹션 복사 경계 검증 추가.
- **PE 리빌드 `SizeOfImage` 및 Authenticode 서명 정리** (`Pe32File`, `Pe64File`): `RebuildSections`에서 `VirtualSize == 0` 또는 비정렬 섹션에 대응하도록 전 섹션 최대 가상 끝(`max(VirtualAddress + max(VirtualSize, SizeOfRawData))`)으로 `SizeOfImage`를 계산하고, 언팩으로 무효화된 `CertificateTable`을 초기화(`StripInvalidCertificateTable`: 게임 오버레이는 보존하고 말미 서명 바이트만 트리밍). `Pe64File.GetAlignment` 64비트 오버플로우 방어 추가.
- **CLI 원자적 교체·롤백 및 `--restore` 추가** (`Steamless.CLI`): `--inplace` 파일 교체를 플러그인 루프 밖으로 분리하고 최초 교체 실패 시 원본 자동 롤백 및 재업데이트 시 `File.Replace` 기반 원자적 교체 적용, `--restore` 옵션 및 상호 배타적 모드 검증 추가.
- **단위 테스트 확장** (`Steamless.Tests`): 14개 → 17개(`SizeOfImage`+Authenticode 정리, SteamStub 3.1 x64 시그니처 폴백 및 다중 TLS 탐지, CLI `--check`/`--restore` 실동작 테스트 추가).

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
