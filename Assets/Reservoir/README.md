# 저수조 — FPS 프로토타입

열기: `Assets/Scenes/Prototype_FPS.unity` → Play → Game 뷰 클릭.

- WASD: 이동 4 m/s (대각선 정규화)
- 좌/우 Shift: 달리기 7 m/s
- 마우스: 수평 회전 / 수직 시점 ±85°
- Space: 지면에서 점프 (목표 높이 1.2 m, 중력 -24 m/s²)
- Esc: 커서 해제 및 이동 입력 중지. 클릭하면 다시 조작.
- F: 손전등 켜기/끄기 (최종 레벨)
- Tab / I: 아이템창 열기·닫기 (최종 레벨). 8칸, 같은 아이템 5개까지 겹침.
  마우스 클릭 / Enter / E: 사용, 1–8·방향키: 선택, Esc: 닫기. 소지품은 세이브에 포함된다.

메뉴 `Reservoir > STEP 08 > Expand Final Level`은 Level_Reservoir_Final에만 적용된다:
제어실 좌우에 05 여과실 / 06 침수 배관실(22 × 13 m)을 추가하고 밸브 A·B를 각 끝으로 옮기며,
적 14기를 추가해 무리(EnemyPack: 한 마리가 발견하면 무리 전체가 추격)로 묶는다.
수분 소모 0.8/s(물 속 1.6/s), 예비 탄약 64, 물병 등 보급 4개 추가. NavMesh는 별도 에셋으로 다시 굽는다.
한 번만 실행된다(이미 확장된 씬이면 중단).

메뉴 `Reservoir > STEP 09 > Apply Realistic CC0 Assets` (STEP 08 이후 실행):
`Assets/_Game/Realistic`의 Poly Haven CC0 텍스처·모델(목록은 CREDITS.md)로 아트패스 재질을 PBR로 교체하고,
늘어난 큐브/실린더 UV를 월드 크기(2.5 m 반복)로 다시 만들며, 최종 레벨에 실제 권총 모델·형광등·상자·드럼통 등 소품을 배치한다.
MainMenu와 Final 씬에 적용된다.

메뉴 `Reservoir > STEP 10 > Apply Mixamo Enemies`: `Assets/_Game/Characters/Mixamo`의 Mixamo FBX
(캐릭터 With Skin + walk/attack 필수, idle/run/death/hit 선택, 역할은 파일 이름으로 판별)로
Final 씬의 모든 적 외형을 교체한다. Animator(Speed/Attack/Hit/Dead)와 EnemyAnimatorDriver가 AI와 연동하고,
피격 판정(머리/몸통)은 애니메이션 뼈대를 따라간다. 사망 시 6초간 시체가 남는다. 다시 실행해도 된다.

메뉴 `Reservoir > STEP 11 > Rebalance Enemies`: 초반 적을 줄이고 미션 단계별 웨이브(EnemyWave)를 추가한다.
웨이브 A(밸브 2개 차단 → 4기), 웨이브 B(펌프 정지 → 9기, 즉시 추격). 이미 죽인 웨이브 적은 세이브 후에도 다시 나오지 않는다.
- 카메라: 플레이어 발 기준 1.65 m, FOV 75°
- CharacterController: 높이 1.8 m, 반지름 0.32 m, 계단 높이 0.3 m

24 × 32 m 테스트 공간: 중앙 이동 구간과 충돌 벽, 왼쪽 0.25 m 계단과 낮은 천장,
오른쪽 0.55 / 0.95 m 점프 블록. 조명과 재질은 URP 기준.

재사용 플레이어: `Assets/Reservoir/Prefabs/FirstPersonPlayer.prefab`.
값은 Reservoir First Person Controller Inspector에서 조정한다.
Input System의 Keyboard/Mouse를 사용하며 기존 Input Actions 에셋은 변경하지 않는다.

메뉴 `Reservoir > Open or Create FPS Prototype`는 씬이 있으면 열고 없으면 생성한다.
기존 Prototype_FPS를 덮어쓰지 않으며 저장되지 않은 씬이 있으면 생성을 중단한다.

Unity Test Runner의 PlayMode에서 `Reservoir.PlayModeTests`를 실행하면 가상 키보드/마우스
입력으로 속도, 대각선, 점프, 벽, 계단, 천장, 마우스 회전 및 커서 해제를 검증한다.
총기 및 적 AI는 아직 구현하지 않았다.

메뉴 `Reservoir > STEP 12 > Dress + Relight Final Level`: 방별 PBR 표면, CC0 소품 약 40개 배치(충돌·NavMesh 회피 포함),
조명 재구성(그림자 있는 하향 스폿 + 반사광, 실제 벽등·투광등, 깜빡이는 형광등, 반사 프로브, 손전등),
후처리(ACES·블룸·그레인·화이트밸런스·SSAO 강화)를 적용하고 `Screenshots/Review`에 검수용 스크린샷 10장을 저장한다.
`STEP 12 > Capture Review Shots`로 스크린샷만 다시 찍을 수 있다. 다시 실행하면 소품·프로브는 새로 배치된다.

메뉴 `Reservoir > STEP 13 > Apply Sewer Environment`: `Assets/_Game/Sewer/Corridor1~3`의 Sketchfab 하수도 모델(CC-BY, 출처는 Sewer/CREDITS.md)로
Final 씬의 시작 공간(01 지하실)을 뺀 모든 공간 외형을 교체한다: 02 저류실(The Sewer 원형 챔버), 03 제어실(키트 십자 교차로),
04 통로(MODULO_sewer_01), 05·06(키트 직선 구간). 모델 안쪽을 레이캐스트로 재서 방 충돌벽에 맞추고 길이 방향으로 이어 붙이며,
기존 바닥·천장·옆벽은 렌더러만 꺼서 충돌과 NavMesh는 그대로 둔다. 통로별 조정(방향·크기·오프셋·사용할 조각)은
`STEP 13 > Select Settings`에서 하고 다시 실행한다. `Remove Sewer Environment`로 되돌린다.
틈은 모델 위 검은 덮개(VoidCap)와 방 끝의 4×3 m 문이 뚫린 격벽(Bulkhead)으로 막고, 05·06·03 배수로에는 탁한 물을 깐다.
The Sewer는 맵 전체가 재질별로 합쳐진 메시라 방 범위 안의 삼각형만 잘라 `Assets/_Game/Sewer/Cropped`에 저장한다.
검수: `Unity -batchmode -projectPath . -executeMethod Reservoir.Editor.ClaudeEditorBridge.Batch -claudeCmd apply13,dump,shots -quit`
→ 결과 `Logs/ClaudeBridge/out.txt`, 스크린샷 `Screenshots/Sewer` (s00은 2.6 m 높이 평면 단면).

메뉴 `Reservoir > STEP 16 > Apply Bodycam Presentation`: 최종 레벨을 바디캠 시점으로 바꾼다. 다시 실행해도 된다.
- 카메라(`BodycamCamera`): 눈보다 0.16 m 아래·0.1 m 앞(가슴 장착), FOV 88°. 걸음마다 흔들림·기울기, 회전 시 반대로 기울기,
  착지·사격·피격 시 충격, 정지 중 미세한 손떨림. 조준점은 화면 중앙 그대로(좌우 지연 `turnLag`는 기본 0).
- 후처리(`Assets/_Game/Bodycam/BodycamVolume.asset`, 우선순위 20): 어안 렌즈 왜곡, 색수차, 강한 그레인, 비네트,
  채도 낮고 대비 높은 색, 번지는 하이라이트, 카메라 모션 블러.
- 화면 오버레이(`BodycamOverlay`): 깜빡이는 REC, 진행되는 타임스탬프, 기기 번호, 배터리, 모서리 프레임, 피격 시 신호 끊김. 조준점은 숨긴다.
`STEP 16 > Capture Bodycam Shots`는 에디터 렌더라 후처리가 빠진다. 후처리까지 보려면 브리지 명령 `playshots`(Play 모드에서 촬영)를 쓴다 → `Screenshots/Bodycam/play_*`.
- HUD(`BodycamHud`): 상자형 패널 대신 녹화 화면에 찍힌 문자처럼 표시한다. 왼쪽 위 REC 아래에 DISPATCH 목표(바뀌면 NEW DIRECTIVE와 함께 타이핑),
  밸브 진행 ■□, 왼쪽 아래에 착용자 생체 정보(VITALS·H2O 10칸 막대와 수치, 체력·갈증·달리기에 따라 오르는 심박 HR), 오른쪽 아래에 탄창/예비탄과 탄 표시.
  체력 30% 이하·수분 20% 이하면 막대가 빨갛게 깜빡이고 CRITICAL/DEHYDRATED가 붙으며, `BodycamStress.asset` 볼륨이 심박에 맞춰 화면을 일그러뜨린다.
  기존 CombatHUD·MissionHUD는 그대로 동작하고 패널만 숨긴다(테스트·세이브용 라벨 유지). 브리지 `playshotslow`로 위험 상태 화면을 찍는다.

### STEP 16b — Bodycam main menu
`Reservoir > STEP 16 > Apply Bodycam Main Menu` (`BodycamMenuPass`) restyles `MainMenu.unity` as recovered body camera footage being played back:
- Menu camera: bodycam volume, chest torch (spot), `BodycamIdleCamera` (breathing, hand-held drift, weight shifts), FOV 84.
- Playback OSD (`BodycamOverlay` with playback fields): `▶ PLAYBACK`, unit, evidence id, timestamp, battery, timeline + timecode, corner brackets, random tape glitches.
- Menu / settings / new-game confirm: boxes removed, OSD text; `OsdButton` gives each entry a caret and faint highlight on focus (mouse hover selects).
- The `PF_MainMenuUI` instance in the scene is unpacked; the prefab asset is no longer used by the menu.

### STEP 17 — Water bottle model
`Reservoir > STEP 17 > Apply Water Bottle Model` (`WaterBottlePass`) replaces the primitive parts of `PF_WaterBottle` with `Assets/_Game/Assets/Water.gltf`: the 93 model meshes are merged into one 0.5 m mesh (clear plastic + blue cap submeshes) plus an inner water fill, saved under `Assets/_Game/Assets/WaterBottle/`. Pickup logic, glow and save IDs are unchanged; every placed bottle uses the prefab.
`Reservoir > STEP 17 > Apply Bacchus Model` (`BacchusPass`) does the same for `PF_Bacchus` with `BKS.gltf` (0.3 m): dark amber glass, gold metallic cap, and a generated yellow label sleeve on the straight part of the body. Output in `Assets/_Game/Assets/Bacchus/`.
Water bottle visibility: water fill is a closed cylinder with blue emission (GI flag RealtimeEmissive so URP keeps `_EMISSION`), blue emissive label, pickup glow 2.6 / 3.6 m; the pass also reverts the STEP 15 light-dimming overrides on water bottle glows (and STEP 15 now skips pickup lights).
Vita500 removed from the final level (`RemoveVita500Pass`, 3 pickups; `FinalLevelExpansion` no longer places it). The item type stays in code for old saves; prototype scenes and their tests keep it.
The three former Vita500 spots now hold Bacchus (`RemoveVita500Pass.PlaceBacchus`, new save IDs).

### STEP 18 — Animated pistol
`Reservoir > STEP 18 > Apply Animated Pistol` (`PistolViewModelPass`) puts `Assets/_Game/Assets/Gun/animated_pistol.glb` (Beretta + arms, one 8.8 s clip) under the player's view model in the final level, hides the older pistol meshes, moves the muzzle flash to the muzzle and the casing ejector to the ejection port. `PistolViewModel` plays clip sections through a manual PlayableGraph: fire 0–0.45 s (×1.7), last shot 2.75–3.1 s (slide stays locked), reload 0.5–2.75 s / empty reload 3.1–5.8 s (scaled to `WeaponAmmo.ReloadDuration`), rack 5.8–7.8 s at level start, idle 7.8–8.8 s loop. Placement: `PistolViewModelPass.GripTarget` (camera space).

### STEP 18b — Weapon feel + FX
`Reservoir > STEP 18 > Apply Weapon Feel + FX` (`WeaponFxPass`) generates everything under `Assets/_Game/WeaponFX` (the project had no weapon audio): 3 shot variants with concrete-room echo, casing, dry fire, mag out/in, slide pull/release (WAV synthesized in the pass); flash star / soft / smoke / bullet-hole textures; particle materials.
- `WeaponFeel` (player): random shot variant + pitch, spring recoil on `AnimatedPistol` (kick back, muzzle rise, twist), bodycam jolt, 70 ms muzzle light, muzzle flash core / petals / sparks / smoke + lingering barrel wisp, delayed casing sound, dry-fire click (`PlayerWeapon.DryFired`).
- `ImpactEffects` (`WeaponImpactFX`): sparks, dust, debris, 48 pooled bullet holes; blood mist + droplets on enemies (`PlayerWeapon.LastHitNormal`).
- Brass casings bounce off the world; foley is keyed to clip times in `PistolViewModel` (`eventTimes` / `eventClips`).

### STEP 19 — Sound pass
`Reservoir > STEP 19 > Apply Sound Pass` (`SoundPass`, DSP in `SoundSynth`) synthesizes 58 clips into `Assets/_Game/Audio` and wires them:
- Reload foley rebuilt with modal (damped-partial) metal / polymer impacts and short room reverb: slide lock, mag release, mag drop (empty reload), mag seat, slide slam — keyed to clip times in `PistolViewModel`.
- All 63 previously empty `ArtAudioCue`s (ventilation, electrical hum, water drops, pipe flow, pump hum, pump switch / stop, valve turn, pipe impact, enemy attack / hit); horror events without sound get a flicker buzz / discovery stinger / pipe groan / lights zap.
- `PlayerFoley`: footsteps by surface (concrete / metal / water), landing, hurt, sprint / injury breathing, heartbeat following the HUD heart rate, pickup / drink sounds (`PlayerInventory.ItemAdded/ItemUsed`), bodycam REC beep; room tone; flashlight click.
- `EnemyVoice` on every resident: idle growls, alert snarl, wet footsteps, death groan.
- `LevelReverb` (StoneCorridor reverb zone over the level); main menu drone + `UiSounds` (OSD focus tick / confirm).
Water footsteps rebuilt (6 variants): leg push-through swell (moving resonance), bright surface break, droplet patter, low slosh — no tonal bubbles. `PlayerFoley.wadeLoop` adds a churning-water bed that follows speed while in water; water stride 0.9 m.

### STEP 20 — Ragdoll deaths
`Reservoir > STEP 20 > Apply Ragdoll Deaths` (`EnemyDeathPass`) adds `EnemyRagdoll` to every final-level resident and turns off the old procedural topple. On death the animator stops and 11 bones (pelvis, chest, head, upper arms, forearms, thighs, shins) get capsules, rigidbodies and character joints built from the current pose; the killing shot pushes the struck part along the line of fire (head shots harder); the body collapses against the level, never pushes the player, plays a body-fall thud on ground impact, then freezes and stays (`EnemyAI.deathCleanupDelay` 0 = keep corpse). Shots still push a body that is falling.

### STEP 21 — 지하 1~3층 배치 (스케치 기준)
`Reservoir > STEP 21 > Apply Floor Layout (B1-B3)` (`FloorLayoutPass`): 최종 레벨을 기획 스케치(지하1층/2층/3층.png) 그대로 세 층으로 다시 배치한다.
스케치 1px = 0.04 m, 방은 스케치 픽셀 사각형 목록(`B1Rects`/`B2Rects`/`B3Rects`)이고 0.5 m 격자로 바닥·천장·벽을 생성한다(`Assets/_Game/FloorLayout/Meshes`).
- B1 (y 0, 천장 3.4 m): 시작(아파트 지하) → 골목 → 기둥방(천장 물소리) → 사건 1(물, 목마름 안내) → 천장 쿵 소리(Horror_A) → 사건 2(손전등 획득) → 괴물 2마리 대기 → 사건 3(박카스 안내, 미션 Investigate) → 긴 통로 → 계단 / 임시 저류실(사건 4, 물을 흘리는 시체).
- B2 (y −6, 3.6 m): 계단 아래 시작(괴물 배치, 미션 CrossReservoir) → 급수 제어실(펌프, FindControlRoom) → 왼쪽 미로 밸브 1 / 오른쪽 아치 루프 밸브 2, 오른쪽 아래 물바닥 기둥방.
- B3 (y −13.6, 6 m): 기둥 10개 큰 통로, 양옆 물 고인 벽감, 기둥 뒤에서 앞으로 갈수록 괴물이 나오는 `ZoneEnemyWave` 4개, 둥근 끝에 비밀번호 입력기 + 비상 출입구(EscapeDoor).
- 새 런타임: `StoryZone`(사건 자막·힌트), `ZoneEnemyWave`, `FlashlightPickup`(최종 레벨은 손전등을 주워야 [F] 사용, 세이브에 포함), `CorpsePose`.
- 기존 방·드레싱(하수도 모델, 소품, 표지판 등)은 지우지 않고 비활성화. 적·아이템·밸브·펌프·체크포인트·공포 이벤트는 같은 세이브 ID로 옮김. NavMesh 재생성.
- 적용 전 씬과 NavMesh를 `Backups/FloorLayout/<시각>`에 복사. 브리지 `revert21`로 되돌리고 `apply21`로 다시 적용, `shots21`(평면도·방별 스크린샷), `play21`(Play 모드 촬영 + 적 NavMesh 점검) → `Screenshots/FloorLayout`.

### 사건노트 바닥 배치 + 사건일지 도식화 (2026-12-09)
`Reservoir > Feedback > Apply Case Notes (사건노트 수집)` (`CaseNotePass`, 브리지 `casenotes`, 다시 실행해도 같은 자리):
- 사건노트 4장을 벽 대신 각 사건 구역 근처 **마른 바닥**에 위를 보게 눕힌다. 물(Water_* 상자·WaterZone, 탈출 때만 차오르는 B3 FloodZone 제외)·소품 위·다른 아이템 옆·NavMesh 밖은 피한다.
  B3 마지막 노트는 원래 벽 자리 앞 복도 바닥, 벽을 비추던 `B3_NoteLight`는 끈다.
- `CaseNoteBeacon`: 위에서 내려오는 따뜻한 스폿이 천천히 숨 쉬듯 밝아지고, 종이도 같이 은은하게 발광한다. 8 m 안에서 보이면 바디캠 OSD 마커(◇ `사건노트 5m`), 가까이 가면 [E] 프롬프트로 넘어간다.
- 사건일지 [J]: 위쪽 사건 흐름 타임라인(출 → 1 → 2 → 목 → 3 → 4, 미확인은 ?, 새 기록은 NEW), 선택한 기록의 분류·장소 칩 + 핵심 3–4줄 + 단서 박스, 오른쪽 원본 노트 이미지([Space]/클릭 크게 보기), 아래 확보한 단서 모음.
  ←/→·A/D·1–6·클릭으로 선택. 열면 아직 안 본 최신 기록으로 간다.
- 검수: 브리지 `noteplay` → `Logs/ClaudeBridge/play.txt`, `Screenshots/CaseNotesFloor`.

### B3 탈출 난이도 완화 (2026-12-09)
`ExitTuning` (브리지 `exitdump` 현재 값 출력, `exiteasy` 적용 — 다시 실행해도 값이 쌓이지 않음):
- 침수 보너스 제거(속도·피해·공격속도 ×1, 추가 체력 0). 대신 `ExitSequence.floodWaterSpeedCap` 3.6 m/s — 물속 괴물이 물에서 달리는 플레이어(7 × 0.6 = 4.2 m/s)보다 느리다. (이전: 5.2 × 1.15 = 6.0 m/s)
- 물 차오르는 시간 30 → 40 s, 웨이브 간격 3 → 5 s, 앞당김 최대 6 → 3 s, 시야 밖 대기 1.2 → 2 s.
- 웨이브 0(입구 바로 옆 벽감 2기)이 셔터가 열리는 순간 → 6 s 뒤. 입구에서 바로 둘러싸이던 것이 가장 큰 원인이었다.
- 마지막 웨이브(2기)와 예비 4기 중 2기 제거 → 탈출 중 괴물 16 → 12. 제한 시간 60 s는 그대로(노트·안내 문구가 "1분").
- 측정(`AgentScripts/Flood2/runs.sh`, 사격 없이 달리기만): 전 2/3 탈출(남은 체력 30) → 후 5/5 탈출(남은 체력 60).
