# AGENTS.md - Steamless-hwa

## 1. 프로젝트 개요
- **원본 프로젝트**: atom0s의 Steamless (v3.1.0.5 기반)
- **유지보수 포크**: `Steamless-hwa` (`https://github.com/magjangin/Steamless-hwa.git`, `main` 브랜치, 현재 버전 `v3.1.1.0`)
- **목적**: PE32/PE64 실행 파일에서 SteamStub DRM(1.x, 2.x, 3.x / x86·x64)을 정적 언팩하여 역공학 및 오프라인 게임 보존/모딩을 지원.

## 2. 기술 스택 및 빌드 환경
- **언어/프레임워크**: C# / .NET Framework 4.8 (`TargetFrameworkVersion=v4.8`, 전 프로젝트 통일)
- **UI**: WPF (`Steamless`, MVVM Light 내장 `Embedded/GalaSoft.MvvmLight*.dll`)
- **역어셈블러**: SharpDisasm (`Steamless.Unpacker.Variant20.x86`, `Variant21.x86` 내장)
- **빌드 플랫폼**: `x86` 호스트 (`Steamless`, `Steamless.API`, `Steamless.CLI`, 모든 언패커 플러그인; `Steamless.Unpacker.Variant*.x64`는 64비트 PE 파일을 정적 파싱하므로 x86 호스트에서 정상 로드됨)
- **빠른 빌드 & 테스트 & 배포 번들 생성**:
  ```powershell
  .\build.ps1 -Configuration Release -Test                 # 증분 빌드 + build\Release\ 스테이징 + 테스트 (17개)
  .\build.ps1 -Configuration Release -Clean -Test          # 전체 bin/obj 청소 후 클린 빌드 + 테스트
  .\build.ps1 -Configuration Release -Clean -Test -Package # 클린 빌드 + 테스트 + build\Steamless-hwa-v<ver>.zip 생성
  ```
- **MSBuild 직접 빌드**:
  ```powershell
  & "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" Steamless.sln /p:Configuration=Release /t:Rebuild /m /v:minimal /nr:true
  ```
- **빌드 최적화 구성**: [Directory.Build.props](file:///H:/source/repos/Steamless-3.1.0.5/Steamless-3.1.0.5/Directory.Build.props) (`UseSharedCompilation`, `BuildInParallel`, `ProduceReferenceAssembly`, `Deterministic`) 및 `Variant21.x86`의 `SharpDisasm.dll` `<Private>False</Private>` 설정으로 병렬 복사 경합(`MSB3026`) 제거.
- **최종 실행 산출물 경로**: `build\Release\` (`Steamless.exe`, `Steamless.CLI.exe`, `Plugins\*.dll` — `build.ps1` 실행 시 자동 정리·스테이징; 원시 MSBuild 출력은 `Steamless\bin\x86\Release\`)

## 3. 프로젝트 구조 및 역할
- `Steamless.API`: PE32/PE64 파서(`Pe32File`, `Pe64File`), 공용 마샬링/패턴 스캐너(`PeCommon`, `Pe32Helpers`, `Pe64Helpers`), 암호화(`AesHelper`, `SteamStubCrypto`), 공용 플러그인 로더(`PluginLoader`), 플러그인 인터페이스(`SteamlessPlugin`), 로깅 서비스(`LoggingService`).
- `Steamless`: WPF GUI 애플리케이션 (`MainWindowViewModel`, `DataService`, `GridViewColumnWidthFromItemsBehavior`, `AutomaticPlugin`, `Model\Tasks\*`).
- `Steamless.CLI`: 자동화용 명령줄 도구 (`Program.cs`).
- `Steamless.Tests`: 핵심 API 단위 테스트 러너 (`Program.cs`).
- `Steamless.Unpacker.Variant10.x86` ~ `Variant31.x64`: SteamStub 배리언트별 언패커 플러그인 7종.
- `ExamplePlugin`: 커스텀 플러그인 작성 예제.

## 4. 주요 설계 의도 및 수정 이력 (Rationale & Fixes)
- **플러그인 API 격리**: 모든 언패커 `.csproj`의 `Steamless.API` 참조에 `<Private>False</Private>`를 적용하여 `Plugins\` 폴더에 `Steamless.API.dll`이 중복 복사되지 않도록 유지.
- **성능 병목 개선**:
  - `PeCommon.FindPattern` (`Pe32Helpers`/`Pe64Helpers`): `Array.IndexOf` + 2-anchor(첫/마지막 고정 바이트) 기반 스캔으로 대용량 PE 스캔 가속.
  - `SteamStubHelpers.SteamXor` / `SteamDrmpDecryptPass1`: 루프 내 `BitConverter.GetBytes` 및 `new uint[2]` 힙 할당 제거(인플레이스 바이트 기록).
  - `AesHelper.Decrypt`: `bytesRead` 무시 버그 수정 및 `MemoryStream.CopyTo` 기반 단일 복호화로 개선.
  - `GridViewColumnWidthFromItemsBehavior`: `Add` 시 증분 측정($O(1)$), `Typeface` 캐싱, `VisualTreeHelper.GetDpi` 적용, `Unloaded` 핸들러 해제.
  - `MainWindowViewModel` / `Tasks`: `Thread.Sleep(1000)` 및 `200ms` 폴링 스레드 제거, `async/await` 순차 시작 파이프라인 및 `Dispatcher.BeginInvoke` 적용.
  - 언패커 6종 저장 루프 내 `Sections.IndexOf(section)` O(N) 제거 및 `AutomaticPlugin` `dynamic` 제거.
- **언패커·파서 버그 수정 및 내성 강화 (v3.1.1.0)**:
  - `Pe32File` / `Pe64File`: 마지막 섹션이 BSS(`SizeOfRawData == 0`)일 때 오버레이 오인 복사 버그 수정(`max(PointerToRawData + SizeOfRawData)`), `OverlayData = null` 재초기화, 섹션 헤더 테이블 경계 검증, TLS 콜백 언더플로우 방어, `GetAlignment` 오버플로우 방어.
  - `PeCommon.GetStructureBytes`: 비초기화 메모리에 `fDeleteOld: true` 전달하던 위험을 `false`로 수정.
  - `AutomaticPlugin`: `FirstOrDefault()` 조기 중단 버그 수정(실패 시 후속 호환 플러그인 순차 시도 + 예외 격리).
  - `Variant30.x86/x64`, `Variant31.x86/x64`: `Step5` `AesHelper` `using` 적용으로 비관리 리소스 누수 해결, 전 언패커 7종 경계 검증 강화.
  - `PluginLoader` / `App` / `Steamless.CLI`: 미발견 어셈블리 `null` 영구 캐싱 방지, `ReflectionTypeLoadException` 부분 복구, CLI `--version` 옵션 및 플러그인 예외 격리 추가.
  - `Steamless.CLI` 업데이트 내성 및 배치 자동화 강화: `--check`(SteamStub 감지 여부 exit code `0`/`2` 판별), `--inplace`(`.orig` 원본 영구 보존 + 업데이트 재패킹 시 `File.Replace` 기반 원자적 교체·롤백 및 `.prev.bak` 회전, 플러그인 예외 루프와 분리), `--restore`(`.orig` 보존 원자적 복원), 상호 배타적 모드 검증 추가.
  - PE 리빌더 및 SteamStub 3.x 업데이트 내성 강화: `Pe32File`/`Pe64File` `RebuildSections`에서 전 섹션 최대 가상 끝 기반 `SizeOfImage` 계산 및 무효화된 Authenticode `CertificateTable` 정리(게임 오버레이 보존, 깨진 서명 바이트만 트리밍), `Pe64File.GetAlignment` 오버플로우 방어. `Variant30/31 (x86/x64)` 4종에 어셈블리 패턴 변경 대비 XOR 헤더 시그니처(`0xC0DEC0DF`/`0xC0DEC0DE`) 직접 검증 폴백, 다중 TLS 콜백 순회, `Variant30.x64` TLS 복구 RVA/인덱스 버그 수정 및 `Step5` 복사 경계 검증 추가.
  - `Variant30.x86`: TLS 콜백 fallback 후 시그니처 검증 반전(`== 0xC0DEC0DE` -> `!= 0xC0DEC0DE`) 수정.
  - `Variant31.x64`: `CanProcessFile` 오프셋 보정(`offset >= 0`) 및 `Step4` 코드 섹션 유효성 검증 추가.
  - `Variant21.x86`: `NoEncryption` 분기 `encryptedSize` 누락 수정 및 `DisassembleFile` 비관리 메모리 할당 크기(전체 EXE -> 4096B) 축소.

## 5. 주의사항 및 제약 (Dead Ends / Gotchas)
- `dotnet build`는 .NET Framework 4.8 WPF XAML/MSBuild 타겟을 완전히 지원하지 않는 경우가 있으므로 Visual Studio `MSBuild.exe` 사용을 권장.
- `Steamless\Embedded\` 및 `Steamless.Unpacker.Variant20.x86\Embedded\`의 서드파티 DLL은 임베디드 리소스로 포함되므로 삭제하지 말 것.
- 라이선스: 원본 코드 파일 상단의 **CC BY-NC-ND 4.0** 라이선스 헤더를 반드시 보존할 것.
