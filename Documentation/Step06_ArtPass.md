# 저수조 STEP 06 ArtPass
## Art direction
오래된 한국 아파트 지하 급수시설. 축축한 콘크리트, 녹슨 배관, 물에 젖은 주민과 낮은 채도의 비상등.
벽 #454A47 / 오염 #363833 / 도장 철판 #33403D / 녹 #47291A / 오염수 #0B2924 / 비상 #731F14 / 표시 #1F6138.
냉백색 형광등, 탁한 청록색 저류실, 제어실의 녹색/적색 표시등, 배관 통로의 드문 작업등. 통로와 상호작용은 읽을 수 있게 유지한다.

## Preserved gameplay
Prototype_FPS and Level_Reservoir_Blockout are preserved. ArtPass duplicates Blockout via AssetDatabase.CopyAsset.
Original CharacterController, raycast shooting/reload, EnemyAI/health/hitboxes, WaterZone, hydration, recovery prefabs, mission/valves/pump/escape/HUD are reused.
Shared combat scripts only add ShotFired, HitReceived, AttackPerformed observation events.
Art scenery has no solid Colliders. Five once-only horror events use existing mission/pump events plus two nonblocking sensors and a 0.2-second sight check.
Original NavMesh asset remains Assets/_Game/Navigation/ReservoirNavMesh.asset (474 vertices).

## Assets
Scene: Assets/_Game/Scenes/Level_Reservoir_ArtPass.unity
Art: Assets/_Game/ArtPass
Materials: M_Concrete_Damp, M_Concrete_Dirty, M_Metal_Rusted, M_Metal_Painted, M_Pipe_Old, M_Water_Dirty, M_Floor_Wet, M_EmergencyRed, M_IndicatorGreen, M_Plastic_Faded.
Additional: resident skin/wet shirt/dark trousers, brass, impact particles.
Prefabs: electrical cabinet, dusty shelf, pipe flange, leak stain, resident visual, pump visual, impact particles, casing ejector.
Post: ArtPassVolume.asset, ColorAdjustments (+0.15 exposure, contrast 8, saturation -12), Vignette 0.16. No bloom/motion blur/chromatic aberration.
Built-in procedural 128px textures: damp/dirty value noise and moving water ripples. No externally downloaded assets.

## Animation / combat
Humanoid visual keeps original body/head hit colliders. Original renderers are disabled in ArtPass instances.
Idle sway/head motion, movement-driven opposite limb gait, attack motion triggered at actual attack damage event, hit flinch, 0.8-second fall before original 1-second cleanup.
Muzzle flash and recoil remain existing PlayerWeapon effects; muzzle light is reused, slide detail and reload pivot added.
Six impact systems form a fixed pool, max 32 particles each. Casing emitter max 16. Camera raycast is unchanged.

## Audio source files required
No AudioClip files exist. No sound playback is claimed.
Assign clips in each ArtAudioCue.clip (and use its configured AudioSource). Ambient loops start only when a clip exists.
Missing categories:
- ElectricalHum, Ventilation
- PipeFlow, WaterDrops, CorridorDrops
- PumpHum, PumpStop, PumpSwitch
- PistolShot, PistolReload
- ResidentHit, ResidentAttack
- ValveTurn
- MetalPipeImpact
21 scene AudioSource connection points exist. Environment/interaction/enemy sources use 3D logarithmic falloff and local min/max distances. Weapon is 2D player audio.
PumpPresentation stops its machine sources and rotor on MainPumpController.Stopped.

## Horror events
A: basement approach, short light flicker.
B: first reservoir mission event, metal-impact audio request (clip missing).
C: first visible living enemy, temporary nearby light pulse.
D: pump stop, rotor/machine-source stop and switch/stop cue requests (clips missing).
E: corridor approach, short emergency-light pulse.
Each HorrorEventTrigger has Fired/FiredCount and cannot fire twice. They never change mission stages.

## Skill references consulted
unity-cli, craft-game-floors (art-direction, scene-lighting, placeholder-assets, character-motion, game-feel, vfx, game-audio, visual-scorecard), urp-postprocessing.
Developer style and explicit no-audio-file workflow take precedence over generic skill defaults.
Unity docs: https://docs.unity.com/en-us/engine/6000.6/manual/post-processing-and-full-screen-effects/urp/volumes-landing-page/volumes
https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/particlesystem/emit
https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/audiosource

## Validation
Results will be recorded in Step06_Validation.md after actual Play Mode checks.
Baseline Editor sample: 180 frames, mean 5.075 ms; 242 renderers, 24 lights. This is an Editor observation, not a target-device benchmark.
