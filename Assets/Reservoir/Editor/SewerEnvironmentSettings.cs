#if UNITY_EDITOR
using System;
using UnityEngine;

namespace Reservoir.Editor
{
    public enum SewerFitMode
    {
        /// <summary>Scale width and height independently so the model's inner surfaces line up with the room's collision walls.</summary>
        StretchToRoom,
        /// <summary>Keep proportions; fit inner width to the room.</summary>
        Uniform,
        /// <summary>Stretch the model's whole footprint to the room (x, z from bounds; height from the inner ceiling). For junction pieces.</summary>
        StretchAll,
    }

    public enum SewerPlacement
    {
        /// <summary>Repeat the model pieces along the room's long axis.</summary>
        Tile,
        /// <summary>One instance of the first model, centred in the room.</summary>
        Single,
    }

    [Serializable]
    public sealed class SewerSlot
    {
        public string label = "통로";
        public bool enabled = true;
        [Tooltip("Folder with the downloaded .glb / .gltf / .fbx. Searched recursively.")]
        public string folder = "Assets/_Game/Sewer/Corridor1";
        [Tooltip("Only use model files with these names (no extension). Empty = all, in name order.")]
        public string[] modelFilter = new string[0];
        [Tooltip("Only keep these node names inside each model (exact match), e.g. one piece out of a modular kit. Empty = whole model.")]
        public string[] nodeFilter = new string[0];
        [Tooltip("Room root under LevelGeometry that this model replaces visually.")]
        public string room = "04_PipeCorridor";
        public SewerPlacement placement = SewerPlacement.Tile;
        public SewerFitMode fit = SewerFitMode.StretchToRoom;
        [Tooltip("> 0: use this fixed uniform scale instead of fitting (1 = model's native metres).")]
        public float fixedScale = 0f;
        [Tooltip("-1 = auto (longest horizontal side runs along the room). Otherwise yaw in degrees applied to the model before fitting.")]
        public float yawOverride = -1f;
        [Tooltip("Slides the model (metres, room space: x = lateral, y = up, z = along the run) after fitting.")]
        public Vector3 offset = Vector3.zero;
        [Tooltip("> 0: fixed vertical scale (keeps vault heights equal between connected rooms).")]
        public float heightScale = 0f;
        [Tooltip("Multiplies the computed scale (all axes).")]
        public float scaleMultiplier = 1f;
        [Tooltip("Single placement only: place a chosen spot of a big model at the room centre instead of measuring the whole model.")]
        public bool useRegion = false;
        [Tooltip("Model-space point (native units, Unity axes) put at the room centre: x, walkway height y, z.")]
        public Vector3 regionCenter = Vector3.zero;
        [Tooltip("Delete model parts that lie entirely outside the room (useful for big level-sized models).")]
        public bool cropToRoom = false;
        [Tooltip("Crop box height above the floor (metres).")]
        public float cropHeight = 12f;
        [Tooltip("Extra crop margin beyond the room footprint (metres): x = lateral, y = along the run.")]
        public Vector2 cropMargin = new Vector2(.5f, 0f);
        [Tooltip("Black curtain above the doorway at the start / end of the run (hides gaps to a lower or higher neighbour).")]
        public bool curtainStart = true;
        public bool curtainEnd = true;
        [Tooltip("Visual floor slab just under the walkway (for cropped level models with holes in the floor).")]
        public bool fillFloor = false;
        [Tooltip("Solid walls just outside the crop box along both long sides (for cropped level models).")]
        public bool sideWalls = false;
        [Tooltip("> 0: murky water sheet this far below the walkway (fills open channels).")]
        public float channelWaterDepth = 0f;
        [Tooltip("Hide the blockout floor / ceiling / side wall renderers (colliders stay).")]
        public bool hideShell = true;
        [Tooltip("Add static MeshColliders to the model. Off by default: the blockout colliders stay authoritative (movement, interaction rays, NavMesh unchanged).")]
        public bool addMeshColliders = false;
        [Tooltip("Also hide the room's old dressing (pipes, fixtures, ArtPass trims, CC0 props) and switch off those props' solid colliders. " +
                 "Pickups, signs, portals, triggers and STEP 15 baffles stay.")]
        public bool hideDressing = false;
    }

    /// <summary>Per-corridor tuning for STEP 13. Edit in the Inspector, then re-run the menu.</summary>
    public sealed class SewerEnvironmentSettings : ScriptableObject
    {
        /// <summary>Bumped when the default slot layout changes; older assets are reset to the new defaults.</summary>
        public const int CurrentVersion = 9;
        [HideInInspector] public int version;

        public SewerSlot[] slots =
        {
            // Start place: "old factory" hall (8.55 m wide, open end at z 7.8, mezzanine + machinery behind z -7.5).
            // ×0.93 → inner walls at ±3.97 (blockout ±3.85). The open end sits at the portal (z 18), so the mezzanine fills the
            // first ~3.7 m behind the player start (StartPlacePass moves the spawn forward). Mesh colliders make the tanks / deck solid.
            new SewerSlot { label = "01 시작 장소 · Old factory", folder = StartPlacePass.Folder, room = StartPlacePass.Room,
                            placement = SewerPlacement.Single, fit = SewerFitMode.Uniform, fixedScale = StartPlacePass.Scale, yawOverride = 0f,
                            useRegion = true, regionCenter = StartPlacePass.RegionCenter, cropToRoom = true, cropHeight = 7f,
                            cropMargin = new Vector2(1f, 0f), curtainStart = false, curtainEnd = false, // rear wall stays; the reservoir's bulkhead covers z 18
                            sideWalls = true, addMeshColliders = true, hideDressing = true },
            // Round chamber of the level-sized model (glTF x -52, z 21 → Unity x 52 since glTFast mirrors X):
            // walkway ring at -0.78, central pit under the water. ×1.85 keeps the ring (r≈12 m) inside the room's run so it
            // does not poke into the basement / control room; the sides spill 3.5 m past the hidden side walls.
            new SewerSlot { label = "02 저류실 · The Sewer (원형 챔버)", folder = "Assets/_Game/Sewer/Corridor3", room = "02_ReservoirRoom",
                            placement = SewerPlacement.Single, fit = SewerFitMode.Uniform, fixedScale = 1.85f, yawOverride = 0f,
                            useRegion = true, regionCenter = new Vector3(53.1f, -.78f, 21f), cropToRoom = true, cropHeight = 12f,
                            cropMargin = new Vector2(3.5f, 0f), fillFloor = true, sideWalls = true },
            // Four-way junction from the kit: openings line up with the portals (N/S) and the wing doorways (E/W).
            new SewerSlot { label = "03 제어실 · Sewer kit (cross)", folder = "Assets/_Game/Sewer/Corridor2", room = "03_PumpControlRoom",
                            nodeFilter = new[] { "sewerCross" }, placement = SewerPlacement.Single, fit = SewerFitMode.StretchAll,
                            yawOverride = 0f, heightScale = 1.058f, channelWaterDepth = .45f,
                            curtainStart = false }, // 02 side: the reservoir's own bulkhead covers it
            // 01 = straight tunnel; 02 = bend, 03 = dead-end junction → not used in a straight corridor.
            new SewerSlot { label = "04 통로 · MODULO_sewer_01", folder = "Assets/_Game/Sewer/Corridor1", room = "04_PipeCorridor",
                            modelFilter = new[] { "modulo_sewer_01" }, fit = SewerFitMode.Uniform, yawOverride = 0f,
                            cropToRoom = true, cropMargin = new Vector2(1f, 0f), // trims a stray cable poking into the control room
                            curtainStart = false }, // the control room's bulkhead covers z = 58
            // Kit straight: 12 wide × 8 long (wider than long → yaw must be fixed at 0). Scale 1.058 → vault equal to the cross.
            new SewerSlot { label = "05 여과실 · Sewer kit (straight)", folder = "Assets/_Game/Sewer/Corridor2", room = "05_FiltrationHall",
                            nodeFilter = new[] { "sewerSraight" }, fit = SewerFitMode.Uniform, yawOverride = 0f, curtainEnd = false, channelWaterDepth = .45f },
            new SewerSlot { label = "06 침수 배관실 · Sewer kit (straight)", folder = "Assets/_Game/Sewer/Corridor2", room = "06_FloodedGallery",
                            nodeFilter = new[] { "sewerSraight" }, fit = SewerFitMode.Uniform, yawOverride = 0f, curtainStart = false, channelWaterDepth = .45f },
        };
    }
}
#endif
