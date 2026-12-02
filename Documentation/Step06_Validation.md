# STEP 06 최종 검증 보고
## 1. Scene
생성/저장: Assets/_Game/Scenes/Level_Reservoir_ArtPass.unity.
Blockout을 Unity AssetDatabase.CopyAsset으로 복제하여 작업.
Prototype_FPS 및 Blockout 씬의 SHA256이 작업 전후 동일함.
- Prototype_FPS: E58E81A3E12F748BB481BD86C3186BADF72A28543D6592ED72EA8766AA40FB49
- Blockout: 85A9735C2380CCBA097B580698425E7C3A0489519B06A86798FEA0A147DBFF4A

## 2. Prefab / Material
Assets/_Game/ArtPass/Prefabs 에 9개:
PF_ElectricalCabinet, PF_ServiceShelf, PF_PipeFlange, PF_LeakStain, PF_ResidentVisual, PF_PumpVisual, PF_ImpactParticles, PF_CasingEjector, PF_PressureGauge.
요청한 환경 Material 10종과 주민/탄피/파티클용 5종, 128px 절차적 텍스처 3개를 제작.
URP Lit/Particles Unlit 사용. 새 패키지/외부 자산 다운로드 없음.
시작 안내판은 중앙 표시를 숨기고 벽면 안내로 옮김. 기존 Collider는 유지.

## 3. Enemy
기존 FloodedPursuer Prefab 인스턴스 참조, EnemyAI/EnemyHealth/EnemyHitbox/NavMeshAgent 유지.
Head/Torso/Arms/Legs, 젖은 셔츠/바지/창백한 얼굴을 조합한 Primitive Humanoid 4개.
기존 렌더러만 비활성화. 몸통/머리 Collider의 위치/크기 유지.
Idle sway, 속도 기반 Chase gait, 실제 AttackPerformed 시점의 상체 동작, HitReceived 반응, 사망 시 0.8초 넘어짐.
사망 시 Collider 비활성화, 원래 Agent 정지 및 1초 cleanup 유지.

## 4. Combat VFX
기존 카메라 Raycast 및 반동/발사/재장전 로직 유지.
총구 밝기, 슬라이드 디테일, 별도 재장전 pivot, 탄피 파티클, 몸통/헤드샷 색상 차이의 피격 파티클.
고정 impact pool 6개 (각 최대 32), casing 최대 16.
촬영 시 실제 발사 성공, impact 7개 + casing 1개를 읽어 확인.
과도한 카메라 흔들림 없음.

## 5. Audio
AudioClip 0개. 실제 소리는 적용되지 않았으며 재생된다고 보고하지 않음.
21개 AudioSource/ArtAudioCue 연결 지점. 환경/적/밸브/펌프에 3D 거리 설정, 플레이어 무기는 2D.
누락 파일: 기계 진동, 물방울, 배관 흐름, 전기 잡음, 환풍기, 총성, 재장전, 적 피격/공격, 밸브, 스위치, 펌프 정지, 금속 충격음.
클립은 ArtAudioCue.clip에 지정. 상세 위치와 연결 방법: Step06_ArtPass.md.

## 6. Horror events
HorrorEventTrigger 5개: 지하 형광등, 저류실 금속음 요청, 첫 적 발견 조명 변화, 펌프 정지, 배관 통로 비상등.
Fire 두 번 호출 시에도 FiredCount=1을 테스트.
B의 금속 충격음 및 D의 소리 큐는 파일이 없어 무음. D의 회전 중지/환경 Source 정지와 기존 제어등 변화는 연결됨.
이벤트는 미션 상태나 순서를 변경하지 않음.

## 7. 실제 검증
Play Mode 자동 테스트 5/5 통과 (40.26초), 결과 원본: Step06_PlayModeResults.json.
- 실제 W/E/R 입력과 기존 권총 사격 API를 사용하여 시작 → 저류실 전투 → 밸브 A/B → 펌프 OFF → 배관 통로 전투 → 탈출 UI 완주. 회복 아이템 없이 완주.
- 적 추적/공격, 몸통/머리 피격, 사망, 재장전.
- WaterZone 이동 2.4m/s, 기존 수분 감소율, 물속 적 속도 4m/s, 회복 3종 E키 사용.
- 미션 순서 우회 방지, 중복 밸브 조작 방지, 단일 HUD.
- 절차적 idle/chase/death 변화, 파티클 생성과 고정 시스템 수, 공포 이벤트 중복 방지.
원본 환경 Collider 175개의 타입/위치/스케일/trigger 플래그가 일치함.
NavMesh 데이터 GUID 55a18e3d659270640bcddd2276441440, fileID 23800000이 양 씬에서 동일. 474 vertices, 시작→통로 PathComplete.
기존 Actor Collider와 Trigger는 ArtPass 모델 추가 시 교체하지 않음.
최종 압력계/벽면 안내/물 반사 조정은 Collider 없는 시각 수정이며 화면/저장/Console로 추가 확인.

스크린샷:
- ../Screenshots/Step06_Before.png
- ../Screenshots/Step06_Final_Start.png
- ../Screenshots/Step06_Resident.png
- ../Screenshots/Step06_Combat.png
주민/전투 스크린샷은 시각 검토용 위치와 AI 일시 정지를 사용한 촬영. 게임 기능 성공 판정은 위 통합 테스트에 근거함.

## 8. Console / performance
컴파일 오류 0, 최종 실행 오류 0.
Collider 비교를 위해 두 씬을 함께 열었을 때 공유 NavMesh 데이터를 복제하지 않는다는 경고 1회. 해당 씬은 다시 닫았고, 저장된 원본 GUID는 유지됨.
후처리 프로필 2개 override가 subasset으로 저장되고 카메라 post-processing 켜짐.
실시간 그림자 없음. Volume은 ColorAdjustments/Vignette만 사용.
180-frame Editor 관찰:
| | Blockout | ArtPass 최종 화면 |
|---|---:|---:|
| 평균 프레임 간격 | 5.075ms | 5.542ms |
| Renderer 수 | 242 | 597 |
| Light 수 | 24 | 24 |
Editor 단발 표본이므로 플랫폼 성능 보증이나 엄밀한 benchmark가 아님.

## 9. 임시 자산 / 시각 점검
주민, 시설 소품, 총기는 Primitive 기반. Humanoid rig/외부 Animation Clip 없음.
오디오 Source 구조만 있음. 녹/습기 텍스처는 단순 절차적 noise.
시각 점수 (작업 전 → 최종, 내부 기준):
Palette discipline: 2/5 → 3/5 — 저채도 콘크리트/녹/오염수/표시등 통일.
Style uniformity: 2/5 → 3/5 — 환경/주민/무기를 같은 재질 계열로 정리.
Lighting depth: 2/5 → 3/5 — 구역 색상 분리, 가독성 유지.
Silhouette: 2/5 → 3/5 — 팔/다리/머리와 인간 얼굴 구분.
UI intentionality: 4/5 → 4/5 — 기존 한글 HUD와 목표 유지, 중앙 안내를 벽면으로 이동.
Feedback visibility: 2/5 → 3/5 — 발사/탄피/피격/조명 이벤트 확인.
이 평가는 정식 환경/캐릭터 에셋의 완성도를 의미하지 않음.

## 10. 다음 보완
라이선스가 확인된 실제 오디오 파일 연결 및 음량 검수.
정식 환경/주민/총기 모델과 Humanoid animation 교체.
타깃 하드웨어에서 GPU/CPU/메모리 프로파일링.
정식 모델 도입 시 collider/headshot alignment와 NavMesh 경로를 다시 검증.
