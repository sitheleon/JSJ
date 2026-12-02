# RESERVOIR — STEP 07 완료 보고

검증 환경: Unity 6000.6.2f1 / Windows x86_64 / URP / Input System. 작성일: 2026-11-09 KST.

메인 메뉴에서 새 게임을 시작해 밸브 A/B, 펌프 정지, 탈출 엔딩까지 연결했습니다. 별도 Windows Development 실행 파일을 두 번 실행해 저장·프로세스 종료·재실행·이어하기와 엔딩을 검증했습니다. 배포용 Release 실행 파일은 별도로 빌드하고 실제 메인 메뉴 부팅까지 확인했습니다. 모든 항목을 수동 플레이로 검증했다는 의미는 아닙니다.

## 1. 프로젝트 조사와 Scene 보존

- 기존 Prototype_FPS, Level_Reservoir_Blockout, Level_Reservoir_ArtPass 및 이동·총기·EnemyAI/Health/Hitbox·물·회복·미션·밸브·펌프·탈출 시스템의 실제 존재를 확인했습니다.
- 실제 컨트롤러 이름은 ReservoirFirstPersonController, 펌프 클래스는 MainPumpController입니다. 기존 구현을 재사용했습니다.
- ArtPass를 Editor AssetDatabase로 복제한 `Assets/_Game/Scenes/Level_Reservoir_Final.unity`를 만들었습니다.
- `Assets/_Game/Scenes/MainMenu.unity`를 만들었습니다. 고정 카메라, 시설 복도·배관·조명·수면 배경과 메뉴를 배치했습니다.
- 원본 3개 Scene은 덮어쓰지 않았습니다. 아래 SHA256이 작업 전 기록과 일치합니다.

| 원본 Scene | SHA256 |
| --- | --- |
| Prototype_FPS | E58E81A3E12F748BB481BD86C3186BADF72A28543D6592ED72EA8766AA40FB49 |
| Level_Reservoir_Blockout | 85A9735C2380CCBA097B580698425E7C3A0489519B06A86798FEA0A147DBFF4A |
| Level_Reservoir_ArtPass | 1287651273EDD21307AC66AFE8C8320ED7F59AEFA13607DF01C9B6BD5F503BF0 |

Final은 기존 `Assets/_Game/Navigation/ReservoirNavMesh.asset`를 유지합니다. Final의 플레이어 루트만 Ignore Raycast 레이어로 조정해 자신의 CharacterController가 하향 상호작용 레이를 막던 문제를 해결했습니다. 환경 충돌은 유지되며 실제 이동·회복 아이템·밸브 조작을 검증했습니다. 기본 Player Prefab과 원본 Scene은 변경하지 않았습니다. 새 적이나 새 미션, 스토리 순서 변경은 없습니다.

## 2. 생성한 Script와 기존 Script 확장

런타임 신규 경로: `Assets/Reservoir/Runtime/Frontend/`

| Script | 역할 |
| --- | --- |
| GameStateManager.cs | MainMenu / Playing / Paused / GameOver / Ending, 입력·시간·커서·HUD·적 제어, Scene 이동 |
| SessionUI.cs | 메뉴 버튼, 설정, 덮어쓰기 확인, 안내, unscaled 페이드 |
| SaveManager.cs | 버전 JSON, 검증·예외 처리, 임시 파일 후 교체 |
| StableSaveId.cs | Scene에 직렬화된 고유 ID |
| FinalSession.cs | 저장 대상 연결, 복원 순서, 체크포인트 검사와 자동/수동 저장 |
| FinalCheckpoint.cs | 안전 체크포인트 진입 센서 |
| GameSettings.cs | PlayerPrefs 설정, 음량·감도·화면·그래픽 적용 |
| FinalHudBars.cs | 기존 실제 체력/탄약 이벤트에 연결한 HUD 표시 |
| RuntimeVerification.cs | Debug.isDebugBuild 및 명시적 명령 인수가 있을 때만 실행되는 자동 검증 |

Editor 제작 도구: `Assets/Reservoir/Editor/FrontendBuilder.cs`.
Play Mode 테스트: `Assets/Reservoir/Tests/PlayMode/FrontendSystemTests.cs`.

PlayerHealth, WeaponAmmo, ValveController, MainPumpController, MissionManager, StorySubtitles에 저장 상태 복원용 진입점을 추가했습니다. RecoveryPickup에는 성공적으로 획득했을 때의 이벤트를 추가했습니다. HorrorEventTrigger/PumpPresentation은 로드 시 이벤트와 펌프 연출을 조용히 복원합니다. 기존 공격·이동·물 계산과 미션 순서는 유지했습니다.

ReservoirFirstPersonController의 ESC 처리는 Final에서만 상태 관리자에 위임합니다. EnemyAI는 일시정지 후 재활성화할 때 사망 이벤트 구독을 복원하도록 수정했습니다. 기존 Editor 빌더의 폐기 예정 검색 API도 동일 동작의 새 오버로드로 바꿨습니다.

## 3. UI 및 Prefab 구조

- `Assets/_Game/Frontend/Prefabs/PF_MainMenuUI.prefab`
- `Assets/_Game/Frontend/Prefabs/PF_GameplayOverlay.prefab`
- uGUI + TextMeshPro, Canvas Scaler 1920×1080 / Scale With Screen Size.
- 기존 한국어 Font Asset `Assets/Reservoir/Fonts/SurvivalKoreanSDF.asset`와 해당 소스 폰트를 재사용했습니다. 실제 렌더링한 한국어 메뉴·설정·엔딩을 확인했습니다.
- 어두운 회색/청록색 패널, 밝은 본문, 경고 색상과 버튼 Normal/Hover/Pressed/Disabled 상태를 적용했습니다.
- MainMenuUI: 제목, 네 개 메뉴, 설정, 덮어쓰기 확인, 안내, 로딩 패널.
- GameplayOverlay: Pause, 동일한 설정, GameOver, Ending, 안내, 로딩 패널.
- FinalHUDPresentation 아래에 기존 CombatHUD Canvas 하나를 유지했습니다. 목표 좌상단, HP/수분 좌하단, 중앙 크로스헤어, 탄약 우하단, 자막 하단, 상호작용 안내 중앙 하단으로 정리했습니다.
- HUD는 실제 PlayerHealth / PlayerHydration / WeaponAmmo / MissionManager / PlayerInteractor / StorySubtitles를 표시합니다. 메뉴·사망·엔딩에서는 CanvasGroup으로 숨깁니다.
- Scene마다 GameStateManager와 EventSystem이 각각 1개이며 InputSystemUIInputModule의 Point/Click/Move/Submit/Cancel 참조가 연결되어 있습니다. Scene 전환 때 UI를 영속화하지 않습니다.

## 4. SaveManager 데이터와 복원 방식

파일: `Application.persistentDataPath/reservoir-progress.json`.
Windows 기본 경로: `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Reservoir\reservoir-progress.json`.
설정은 `Reservoir.Settings.*` PlayerPrefs로 분리합니다.

JSON version 1에는 다음 데이터가 들어갑니다.

- game 식별자, version, scene, savedUtc
- checkpointId, 안전 체크포인트 position/yaw
- health, hydration, magazine, reserve
- mission 단계, valve ID/closed 배열, pumpRunning
- collected 아이템 ID, deadEnemies ID
- 이미 출력한 spoken 대사 및 실행한 horror 이벤트 ID

Final에는 고유 ID 23개가 있으며 비어 있거나 중복된 ID는 없습니다. ID는 Editor에서 한 번 부여되어 Scene에 저장되므로 실행할 때 바뀌지 않습니다.

안전 체크포인트 3개를 배치했습니다. 저장할 때 허용된 미션 단계, Capsule 공간, NavMesh 위치, 생존 적과의 거리를 확인합니다. 수동 저장도 현재 전투 위치 대신 안전한 체크포인트를 저장합니다. 살아 있는 적의 순간 이동·공격 상태는 저장하지 않으며 로드하면 원래 배치에서 시작합니다. 처치한 적과 획득한 아이템은 복원 시 비활성화합니다.

씬 로딩 및 기존 Start 초기화 이후 밸브·펌프·대사·공포 이벤트·미션·플레이어 상태를 적용하고 입력을 엽니다. 밸브 Closed/펌프 Stopped 이벤트를 재발행하지 않아 로드로 인한 중복 연출을 피합니다.

새 게임 초기 체크포인트, 유효 체크포인트 도달, 펌프 정지에 자동 저장하며 Pause에서 수동 저장할 수 있습니다. .tmp에 쓰고 Flush 후 기존 슬롯을 File.Replace(.bak 생성)하거나 첫 파일을 이동합니다. 손상 JSON, 다른 버전, 잘못된 수치·밸브/미션 조합, 경로/쓰기 오류를 처리하고 안내합니다. 레벨과 맞지 않거나 안전하지 않은 체크포인트는 적용하지 않고 초기 상태로 시작합니다.

## 5. 게임 상태 전환

| 상태 | 시간/입력/UI |
| --- | --- |
| MainMenu | timeScale 1, 커서 표시, 메뉴 입력 |
| Playing | timeScale 1, 커서 잠금, FPS/총기/상호작용/적/HUD 활성 |
| Paused | timeScale 0, FPS/총기/상호작용/적 비활성, 커서 및 Pause UI 활성 |
| GameOver | 사망 이벤트로 한 번 전환, 입력·적 정지, HUD 숨김, 페이드/Retry |
| Ending | 기존 미션 Complete로 전환, 입력·적 정지, HUD 숨김, 엔딩 페이드 |

ESC는 단일 상태 관리자에서 눌림 경계를 처리합니다. 설정이 열렸으면 먼저 닫습니다. 페이드와 안내 시간은 unscaled 시간을 사용합니다. Retry/Scene 전환/메인 메뉴 복귀 시 timeScale을 1로 복구합니다.

## 6. 구현된 메뉴 기능

- NEW GAME: 초기 상태로 Final 로드. 기존 파일이 있으면 덮어쓰기 확인/취소.
- CONTINUE: 유효 슬롯을 읽어 Final 로딩 후 복원. 슬롯이 없거나 손상되면 비활성 및 안내.
- SETTINGS: Master/SFX/감도 Slider, Fullscreen Window/Windowed 전환, 지원 해상도 순환, 그래픽 품질 순환. 메인/Pause에서 동일 데이터 사용, 즉시 적용 및 PlayerPrefs 보존.
- QUIT: Player는 Application.Quit. Editor에서는 안내만 표시하며 Play Mode를 중지하지 않음.
- PAUSE: Resume / Save / Settings / Main Menu.
- GAME OVER: 기존 PlayerHealth.Died 연결, 유효 저장으로 Retry, 없으면 새 시작.
- ENDING: 기존 EscapeTrigger와 MissionManager를 유지해 펌프 정지 및 탈출 조건 충족 시만 실행. 요청한 한국어 문구, Main Menu / Quit Game 제공.

## 7. 실제 검증 결과

### Unity Editor

최종 Play Mode 테스트 3/3 통과, 실패 0: 손상·버전·없는 저장 처리, 메뉴/덮어쓰기/Scene 격리, 설정 즉시 적용 및 Scene 간 유지. 결과: [Step07_EditorTests.json](Step07_EditorTests.json).

Editor가 포커스를 잃은 환경에서 프레임 및 unscaled 시간 진행이 멈추는 제약이 있었습니다. 전체 7개 테스트의 최종 일괄 통과 결과는 확보하지 못했습니다. 이를 통과했다고 보고하지 않습니다. 실제 게임 흐름은 아래 별도 Windows Player 실행으로 확인했습니다.

Editor의 실제 Preview Scene 점검: 두 Scene 모두 Missing Script 0, 관리자/이벤트 시스템 각 1, UI 입력 참조 연결 정상, Final CombatHUD 1, 적 4, 체크포인트 3, 고유 ID 중복 0, NavMesh 참조 유지. 두 Scene 저장 완료, MainMenu 활성, dirty=false. [Step07_EditorAudit.json](Step07_EditorAudit.json).

### 실제 Windows Development Player, 두 프로세스

Direct3D11로 프레임 진행을 확인한 실행 파일에서 총 45개 검증 항목을 통과했습니다. 입력은 별도의 Input System 가상 장치로 주입했고, 메뉴는 EventSystem UI Raycast와 PointerClick을 통해 실행했습니다. 일부 전투 자동화는 기존 PlayerWeapon.TryFire를 호출합니다. OS 마우스로 수동 전체 플레이한 결과는 아닙니다. 사용자 저장과 분리한 `Builds/VerificationSave/` 슬롯을 사용했습니다.

| 실행 | 결과 | 검증 |
| --- | --- | --- |
| create | 28항목 통과, 1719프레임, 종료 코드 0 | New Game, 스폰, 시점, 실제 좌클릭 발사/R 재장전, 적 추적·실제 공격/피해, ESC 일시정지 중 피해 정지, Resume, 사망/페이드/Retry, E 회복 아이템, 침수 이동속도, 수분 소모, 적 피격/사망, Valve A, 수동 저장, 메뉴 복귀 |
| restore | 17항목 통과, 903프레임, 종료 코드 0 | 이전 프로세스 슬롯 읽기, Continue, 미션/Valve A/HP/탄약 복원, 획득 아이템·사망 적 재생성 방지, Valve B, 펌프 정지/회전 중지/자동 저장, 실제 이동으로 EscapeTrigger 진입, 엔딩/입력 잠금/HUD 숨김, 메뉴 복귀/timeScale 복구 |

체력·수분 최대값 제한도 검증했습니다. 일반 이동 경로에서 환경 Collider와 NavMesh가 미션 진행을 막지 않았습니다. 테스트 결과에 포함되지 않은 개별 장식물 전체 충돌 검사는 수행하지 않았습니다.

원본 결과: [create-results.json](../Screenshots/Step07_Windows/create-results.json), [restore-results.json](../Screenshots/Step07_Windows/restore-results.json), [saved-snapshot.json](../Screenshots/Step07_Windows/saved-snapshot.json).
로그: [Create](Step07_Windows_Create.log), [Restore](Step07_Windows_Restore.log).

실제 카메라/UI 렌더 캡처를 확인했습니다. 1280×720의 메뉴·HUD·Pause·GameOver·Ending과 Editor 1920×1080 메뉴·설정을 점검했으며 한국어가 표시됩니다. 배치 실행 캡처는 RenderTexture에 실제 Camera와 Canvas를 렌더링했습니다.

- [메인 메뉴](../Screenshots/Step07_Windows/create-MainMenu.png)
- [HUD](../Screenshots/Step07_Windows/create-HUD.png)
- [일시정지](../Screenshots/Step07_Windows/create-Pause.png)
- [게임 오버](../Screenshots/Step07_Windows/create-GameOver.png)
- [엔딩](../Screenshots/Step07_Windows/restore-Ending.png)
- [1920×1080 설정](../Screenshots/Step07_Settings_1920.png)

## 8. Windows 빌드

- Build Profile: `Assets/Settings/Build Profiles/Reservoir Windows.asset`, 활성 Windows Standalone x86_64.
- Scene override 순서: MainMenu → Level_Reservoir_Final.
- Product Name: Reservoir. 기본 1920×1080 / FullScreenWindow.
- 배포용 Non-Development 빌드: `Builds/Windows/Reservoir/Reservoir.exe`.
- 결과 Succeeded, 오류 0, 경고 511, 18.733초, 보고된 빌드 크기 153,535,533 bytes.
- EXE PE machine 0x8664(AMD64), Reservoir_Data, UnityPlayer.dll, Mono 런타임 등 필수 파일 존재 확인.
- 전체 빌드 보고서: [Step07_WindowsBuild.json](Step07_WindowsBuild.json).
- 검증용 Development 빌드는 `Builds/Windows/Reservoir_Validation/`에 별도로 유지했습니다.

배포 EXE도 별도로 실행하여 MainMenu 초기화, 실제 실행 유지, 런타임 예외 0을 확인한 후 해당 검증 프로세스를 종료했습니다. 테스트 명령 인수를 전달해도 Development 전용 자동화가 실행되지 않음을 확인했습니다. Release EXE 전체 미션 플레이를 별도로 반복하지는 않았습니다. [Release 부팅 결과](Step07_ReleaseBoot.json), [Release 로그](Step07_ReleaseBoot.log).

배포 시 EXE 하나만 복사하지 말고 같은 폴더의 데이터/런타임을 함께 전달해야 합니다. Unity가 생성한 `Reservoir_BackUpThisFolder_ButDontShipItWithYourGame` 폴더는 배포에서 제외할 수 있습니다.

## 9. Console 오류 및 경고

- 최종 Editor: compilationFailed=false, compiling=false, Console errors=0.
- 최종 Editor groundTruth 경고 66개. Pipeline 세션 누적 경고 수와 실제 현재 Console 수는 다릅니다.
- 최종 Release 빌드: errors=0, warnings=511. Unity AI Inference/Sentis 계산 셰이더 경고, TMP debug pragma 및 URP 디버그 셰이더 제외 경고 등이 포함됩니다. 경고 0이라고 보고하지 않습니다. 원문은 빌드 보고서에 보존했습니다.
- 두 최종 Windows 자동 검증 모두 passed/종료 코드 0, Release 부팅 런타임 예외 0.

## 10. 남아 있는 문제 및 다음 보완

1. AudioClip 자산 0개입니다. 환경·전투·인터랙션 AudioSource 구조와 Master/SFX 조절은 있으나 실제 소리는 없습니다. 기계음, 물방울/물 흐름, 전기/환기, 총성/재장전/피격/공격, 밸브/스위치/펌프 정지/금속 충격 음원을 확보·연결하고 청취 검증해야 합니다. 오디오 믹서는 없으므로 AudioListener 및 AudioSource 음량을 제어합니다.
2. STEP06의 Primitive 환경·적·총기와 절차적 애니메이션은 유지한 임시 자산입니다. 고품질 모델/실제 사운드까지 완성된 상용 아트 수준으로 보고하지 않습니다.
3. 모든 지원 해상도와 OS 전체화면/창 모드 전환을 수동 검사하지 않았습니다. 1280×720, 1920×1080 UI와 설정 로직을 확인했습니다. 실제 모니터별 전환과 음향 믹스는 추가 QA가 필요합니다.
4. 최종 Editor 전체 7개 테스트 일괄 완료 및 Release EXE 전체 수동 플레이는 미검증입니다. Editor 3개와 Windows Development 45개, Release 부팅 결과를 구분해 기록했습니다.
5. 기존 패키지 셰이더 경고를 정리하고 사용하지 않는 AI Inference 런타임의 빌드 포함 필요성을 검토하면 용량과 빌드 경고를 줄일 수 있습니다. 이번 단계에서 의존 패키지를 임의로 제거하지 않았습니다.

최종 저장 상태 및 프로젝트 보존 결과는 [Step07_EditorAudit.json](Step07_EditorAudit.json), 검증 요약은 [Step07_VerificationSummary.json](Step07_VerificationSummary.json)에 기록했습니다.
