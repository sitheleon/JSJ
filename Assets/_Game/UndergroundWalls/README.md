# Underground Walls - modular basement kit

18 original modular prefabs authored for this project's damp industrial basement. Unity 6000.6, URP/Lit.

## Placement

Meters; wall height 3 m and thickness 0.30 m. Straight wall pivots are bottom-center on the FRONT surface (local Z=0); thickness extends toward +Z. Visible room-facing side is -Z. Root scale 1. Snap position to 0.5 m (0.1 m for caps), rotate in 90-degree steps. Center-to-center spacing equals half the sum of adjoining widths. A 4 m + 2 m pair uses 3 m spacing. Corner pivots are at the plan intersection; see the module table. Pillar pivot is bottom-center.

Every structural piece has a BoxCollider. Door and arch openings stay clear. Grilles intentionally block passage. UV0 uses approximately 1 texture repeat per 2 m, so wall lengths keep the same texel density. UV2 is generated for lightmaps. Meshes are combined by material; modules need no scripts or runtime mesh generation.

| Prefab | Dimensions / contents |
|---|---|
| UW_01_Concrete_1m | 1 x 3 x 0.3 m; Concrete; bottom-center pivot |
| UW_02_Concrete_2m | 2 x 3 x 0.3 m; Concrete; bottom-center pivot |
| UW_03_Concrete_4m | 4 x 3 x 0.3 m; Concrete; bottom-center pivot |
| UW_04_DampRunoff_2m | 2 x 3 x 0.3 m; Damp; bottom-center pivot |
| UW_05_PaintedGreen_2m | 2 x 3 x 0.3 m; Paint; bottom-center pivot |
| UW_06_PaintedGreen_4m | 4 x 3 x 0.3 m; Paint; bottom-center pivot |
| UW_07_FormworkJoints_4m | 4 m; four concrete pours, recessed formwork joints and tie holes |
| UW_08_RepairedCracks_2m | 2 m; raised mortar patch, branched hairline crack and moisture streaks |
| UW_09_ServicePipes_4m | 4 m; twin risers, collars, flanges, bolts and ochre valve wheel |
| UW_10_CableTray_4m | 4 m; green wainscot, metal cable tray, five cables and brackets |
| UW_11_VentGrille_2m | 2 m; recessed 1 x 0.6 m vent with eight louvres and solid grille collider |
| UW_12_Doorway_2m | 2 m wall; CLEAR opening 1.2 x 2.2 m; no threshold collider |
| UW_13_DoubleDoorway_4m | 4 m wall; CLEAR opening 2.4 x 2.4 m; no threshold collider |
| UW_14_Archway_4m | 4 m wall; 2.4 m arch, spring 1.35 m, crown 2.55 m; segmented box collision |
| UW_15_CornerInner_2m | Inside L: intersection pivot; X 0..2 m, Z 0..2 m; 90-degree rotation |
| UW_16_CornerOuter_1m | Outside L: exterior intersection pivot; X -1..0 m, Z 0..1 m |
| UW_17_Pillar_045m | 0.45 x 3 x 0.45 m column; bottom-center pivot, chamfered capitals |
| UW_18_EndCap_030m | 0.3 x 3 x 0.3 m pier / wall termination |

## Files

- Prefabs/: drag these assets into a level.
- Materials/: separate URP materials; original materials are untouched.
- Meshes/: saved meshes with normals, tangents, UV0 and UV2.
- Scenes/UndergroundWalls_Showcase.unity: lit gallery of all modules; current level and build settings are unchanged.
- SourceRestorePoint.txt: SHA256 of all original game scenes and source materials before authoring.
- Validation.txt: geometric and asset checks.
- Screenshots/UndergroundWalls/ (project root): overview and service wall close-up.

## Art sources and recovery

Geometry is newly authored. PBR texture files are reused from Assets/_Game/Realistic/Textures; they remain dependencies at their original paths. Their existing provenance record is Assets/_Game/Realistic/CREDITS.md (Poly Haven, CC0). No texture download or generative service was used. The kit is additive; to remove it, remove only Assets/_Game/UndergroundWalls and its .meta after deleting any instances you place. Authoring source is AgentScripts/UndergroundWallKit.cs outside Assets; it creates no runtime assembly.
