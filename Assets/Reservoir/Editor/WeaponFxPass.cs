#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Reservoir.Editor
{
    /// <summary>
    /// STEP 18b: weight and realism for the animated pistol. Generates its own assets (the project had no weapon audio):
    /// textures (flash star, soft glow, smoke, bullet hole), sounds (3 shot variants with concrete-room echo, casing, dry fire,
    /// magazine out / in, slide pull / release), particle systems (muzzle flash core / petals / sparks / smoke / barrel wisp,
    /// brass casings that bounce, impact sparks / dust / debris / blood + bullet holes), and wires WeaponFeel + foley.
    /// </summary>
    public static class WeaponFxPass
    {
        const string Folder = "Assets/_Game/WeaponFX";
        const int SR = 44100;

        [MenuItem("Reservoir/STEP 18/Apply Weapon Feel + FX")]
        static void Menu() => Debug.Log(Apply());

        public static string Apply()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game", "WeaponFX");
            var sb = new StringBuilder();

            // ---------- assets ----------
            var texStar = Tex("fx_flash_star", 256, (x, y) => { float r = R(x, y), a = Mathf.Atan2(y - .5f, x - .5f); float spikes = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 3f + .3f * Mathf.Sin(a * 7f))), 10f); return Mathf.Clamp01(Mathf.Exp(-r * 16f) * 1.2f + Mathf.Exp(-r * 6f) * .55f + spikes * Mathf.Exp(-r * 4.2f) * .8f) * Edge(r); });
            var texSoft = Tex("fx_soft", 128, (x, y) => { float r = R(x, y) * 2f; return Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r); });
            var texSmoke = Tex("fx_smoke", 128, (x, y) => { float r = R(x, y) * 2f; float n = Fbm(x * 4f, y * 4f); return Mathf.Clamp01(Mathf.SmoothStep(1f, .1f, r) * (.45f + .7f * n) - .08f); });
            var texHole = Tex("fx_bullet_hole", 128, (x, y) => { float r = R(x, y) * 2f, a = Mathf.Atan2(y - .5f, x - .5f); float crack = Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 4.5f + 1.7f * Mathf.Sin(a * 3f))), 40f) * Mathf.Clamp01(1f - r / .75f); float soot = Mathf.Clamp01(1f - r) * .45f * (.6f + .4f * Fbm(x * 6f, y * 6f)); return r < .2f ? 1f : r < .34f ? .85f - (r - .2f) * 2.5f : Mathf.Clamp01(Mathf.Max(soot, crack * .8f)); }, dark: true);

            var add = ParticleMat("M_FX_Additive", texSoft, true);
            var addStar = ParticleMat("M_FX_FlashStar", texStar, true);
            var smoke = ParticleMat("M_FX_Smoke", texSmoke, false);
            var soft = ParticleMat("M_FX_SoftAlpha", texSoft, false);
            var brass = LitMat("M_FX_Brass", new Color(.78f, .57f, .24f), .92f, .72f);
            var grit = LitMat("M_FX_Debris", new Color(.15f, .14f, .13f), 0f, .1f);
            var hole = ParticleMat("M_FX_BulletHoleDecal", texHole, false);

            var shots = new[] { Wav("sfx_pistol_shot_a", Shot(11, 1f)), Wav("sfx_pistol_shot_b", Shot(23, .96f)), Wav("sfx_pistol_shot_c", Shot(37, 1.04f)) };
            var casings = new[] { Wav("sfx_casing_a", Casing(5)), Wav("sfx_casing_b", Casing(9)) };
            var dry = Wav("sfx_dry_fire", DryFire());
            var magOut = Wav("sfx_mag_out", MagOut());
            var magIn = Wav("sfx_mag_in", MagIn());
            var slidePull = Wav("sfx_slide_pull", SlidePull());
            var slideRelease = Wav("sfx_slide_release", SlideRelease());
            AssetDatabase.SaveAssets();
            sb.AppendLine("assets: 4 textures, 7 materials, 10 sounds");

            // ---------- scene ----------
            var weapon = Object.FindAnyObjectByType<PlayerWeapon>();
            var so = new SerializedObject(weapon);
            var flash = so.FindProperty("muzzleFlash").objectReferenceValue as GameObject;
            var vm = so.FindProperty("viewModel").objectReferenceValue as Transform;
            var cam = weapon.GetComponentInChildren<Camera>(true);
            var holder = vm.Find("AnimatedPistol");
            var driver = Object.FindAnyObjectByType<PistolViewModel>();
            var pres = Object.FindAnyObjectByType<WeaponPresentation>();
            if (flash == null || holder == null || driver == null) return "run Apply Animated Pistol first";

            // Old flash: keep the GameObject toggling (FlashVisible), drop its sphere mesh and light.
            foreach (var r in flash.GetComponents<Renderer>()) r.enabled = false;
            foreach (var l in flash.GetComponents<Light>()) l.enabled = false;

            var muzzleParent = driver.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "base") ?? flash.transform.parent;
            var staleFx = flash.transform.parent.Find("MuzzleFX"); if (staleFx != null && staleFx.parent != muzzleParent) Object.DestroyImmediate(staleFx.gameObject);
            var oldFx = muzzleParent.Find("MuzzleFX"); if (oldFx != null) Object.DestroyImmediate(oldFx.gameObject);
            var fx = new GameObject("MuzzleFX").transform;
            fx.SetParent(muzzleParent, false);
            fx.position = flash.transform.position; fx.rotation = cam.transform.rotation;
            var ls = muzzleParent.lossyScale; fx.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);

            var core = PS("FlashCore", fx, addStar, true, ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.035f, .05f); m.startSize = new ParticleSystem.MinMaxCurve(.09f, .14f); m.startSpeed = 0;
                m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); m.startColor = new Color(1f, .8f, .5f); m.simulationSpace = ParticleSystemSimulationSpace.Local;
                Burst(ps, 1, 2); var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .8f, 1, 1.4f));
                var sh = ps.shape; sh.enabled = false;
            });
            var petals = PS("FlashPetals", fx, add, true, ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.03f, .045f); m.startSize = new ParticleSystem.MinMaxCurve(.04f, .07f); m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 6f);
                m.startColor = new Color(1f, .62f, .28f); m.simulationSpace = ParticleSystemSimulationSpace.Local;
                Burst(ps, 3, 5); var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 14; sh.radius = .004f;
                var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 2.2f; r.velocityScale = .03f;
            });
            var sparks = PS("Sparks", fx, add, true, ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.06f, .22f); m.startSize = new ParticleSystem.MinMaxCurve(.003f, .007f); m.startSpeed = new ParticleSystem.MinMaxCurve(6f, 16f);
                m.startColor = new Color(1f, .7f, .32f); m.gravityModifier = .6f;
                Burst(ps, 5, 12); var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 16; sh.radius = .004f;
                var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 1f; r.velocityScale = .018f;
            });
            var puff = PS("Smoke", fx, smoke, false, ps =>
            {
                var m = ps.main; m.duration = 2f; m.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2f); m.startSize = new ParticleSystem.MinMaxCurve(.05f, .1f); m.startSpeed = new ParticleSystem.MinMaxCurve(.25f, .9f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); m.startColor = new Color(.6f, .6f, .58f, 1f);
                Burst(ps, 3, 5); var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 22; sh.radius = .006f;
                Grow(ps, 4.5f); Fade(ps, .32f);
                var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0f, 0f); v.y = new ParticleSystem.MinMaxCurve(.1f, .18f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.drag = 2.2f;
                var n = ps.noise; n.enabled = true; n.strength = .12f; n.frequency = .8f;
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-.4f, .4f);
            });
            var wisp = PS("BarrelSmoke", fx, smoke, false, ps =>
            {
                var m = ps.main; m.duration = 1.1f; m.startDelay = .08f; m.startLifetime = new ParticleSystem.MinMaxCurve(.8f, 1.4f); m.startSize = new ParticleSystem.MinMaxCurve(.012f, .025f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(.02f, .08f); m.startColor = new Color(.62f, .62f, .6f, 1f); m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
                var e = ps.emission; e.enabled = true; e.rateOverTime = new ParticleSystem.MinMaxCurve(26f, AnimationCurve.Linear(0, 1, 1, 0));
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = .004f;
                Grow(ps, 3.5f); Fade(ps, .22f);
                var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0f, 0f); v.y = new ParticleSystem.MinMaxCurve(.14f, .24f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                var n = ps.noise; n.enabled = true; n.strength = .08f; n.frequency = 1.4f;
            });
            var lightGo = new GameObject("MuzzleLight"); lightGo.transform.SetParent(fx, false); lightGo.transform.localPosition = new Vector3(0, .02f, .03f);
            var light = lightGo.AddComponent<Light>(); light.type = LightType.Point; light.range = 7f; light.color = new Color(1f, .72f, .42f); light.intensity = 0; light.shadows = LightShadows.None; light.enabled = false;
            sb.AppendLine("muzzle fx under " + muzzleParent.name);

            // Casings: brass cylinders that tumble and bounce off the floor.
            if (pres != null && pres.casingParticles != null)
            {
                var ps = pres.casingParticles; var t = ps.transform;
                t.rotation = Quaternion.LookRotation((cam.transform.right * .85f + cam.transform.up * .65f - cam.transform.forward * .2f).normalized, cam.transform.up);
                var m = ps.main; m.startLifetime = 3.5f; m.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.6f); m.gravityModifier = 1.25f; m.maxParticles = 24;
                m.startSize3D = true; m.startSizeX = .0095f; m.startSizeY = .0105f; m.startSizeZ = .0095f; m.simulationSpace = ParticleSystemSimulationSpace.World; m.scalingMode = ParticleSystemScalingMode.Shape;
                m.startRotation3D = true; m.startRotationX = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); m.startRotationY = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); m.startRotationZ = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
                m.startColor = Color.white;
                var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 16; sh.radius = .002f;
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true; rot.x = new ParticleSystem.MinMaxCurve(-18f, 18f); rot.y = new ParticleSystem.MinMaxCurve(-10f, 10f); rot.z = new ParticleSystem.MinMaxCurve(-22f, 22f);
                var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.mode = ParticleSystemCollisionMode.Collision3D; col.bounce = .32f; col.dampen = .38f; col.lifetimeLoss = 0; col.radiusScale = 1f; col.quality = ParticleSystemCollisionQuality.Medium;
                var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx"); r.sharedMaterial = brass; r.alignment = ParticleSystemRenderSpace.Local; r.shadowCastingMode = ShadowCastingMode.Off;
                EditorUtility.SetDirty(ps);
            }

            // Impacts.
            var oldImp = GameObject.Find("WeaponImpactFX"); if (oldImp != null) Object.DestroyImmediate(oldImp);
            var imp = new GameObject("WeaponImpactFX").AddComponent<ImpactEffects>();
            imp.decalMaterial = hole;
            imp.sparks = PS("ImpactSparks", imp.transform, add, true, ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.08f, .32f); m.startSize = new ParticleSystem.MinMaxCurve(.003f, .008f); m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f);
                m.startColor = new Color(1f, .74f, .38f); m.gravityModifier = 1f; m.maxParticles = 200;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 38; sh.radius = .005f;
                var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 1f; r.velocityScale = .022f;
            });
            imp.dust = PS("ImpactDust", imp.transform, smoke, false, ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1.3f); m.startSize = new ParticleSystem.MinMaxCurve(.05f, .12f); m.startSpeed = new ParticleSystem.MinMaxCurve(.4f, 1.5f);
                m.startColor = new Color(.5f, .47f, .42f, .6f); m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); m.gravityModifier = .05f; m.maxParticles = 200;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28; sh.radius = .01f;
                Grow(ps, 3f); Fade(ps, .5f);
                var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.drag = 3f;
            });
            imp.debris = PS("ImpactDebris", imp.transform, grit, false, ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.7f, 1.4f); m.startSize = new ParticleSystem.MinMaxCurve(.003f, .008f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.5f);
                m.gravityModifier = 1.4f; m.maxParticles = 150; m.startRotation3D = true; m.startRotationX = new ParticleSystem.MinMaxCurve(0, 6.28f); m.startRotationY = new ParticleSystem.MinMaxCurve(0, 6.28f); m.startRotationZ = new ParticleSystem.MinMaxCurve(0, 6.28f);
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 42; sh.radius = .008f;
                var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.bounce = .2f; col.dampen = .5f; col.quality = ParticleSystemCollisionQuality.Low;
                var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); r.shadowCastingMode = ShadowCastingMode.Off;
            });
            imp.blood = PS("ImpactBlood", imp.transform, smoke, false, ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .6f); m.startSize = new ParticleSystem.MinMaxCurve(.05f, .13f); m.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 1.8f);
                m.startColor = new Color(.32f, .02f, .02f, .9f); m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.gravityModifier = .3f; m.maxParticles = 200;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 32; sh.radius = .01f;
                Grow(ps, 2.4f); Fade(ps, .85f);
            });
            imp.bloodDrops = PS("ImpactBloodDrops", imp.transform, soft, false, ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.3f, .7f); m.startSize = new ParticleSystem.MinMaxCurve(.008f, .016f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
                m.startColor = new Color(.28f, .01f, .01f, 1f); m.gravityModifier = 1.3f; m.maxParticles = 200;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 30; sh.radius = .006f;
                var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .015f; r.lengthScale = 1f;
            });
            EditorUtility.SetDirty(imp);

            // Audio + feel.
            var audioT = cam.transform.Find("WeaponAudio");
            var audio = audioT != null ? audioT.GetComponent<AudioSource>() : new GameObject("WeaponAudio").AddComponent<AudioSource>();
            audio.transform.SetParent(cam.transform, false);
            audio.playOnAwake = false; audio.spatialBlend = 0; audio.volume = 1f; audio.priority = 8;
            var feel = weapon.GetComponent<WeaponFeel>() ?? weapon.gameObject.AddComponent<WeaponFeel>();
            feel.weapon = weapon; feel.bodycam = weapon.GetComponent<BodycamCamera>(); feel.recoilTarget = holder;
            feel.muzzleBurst = new[] { core, petals, sparks, puff }; feel.barrelSmoke = wisp; feel.muzzleLight = light;
            feel.source = audio; feel.shots = shots; feel.casings = casings; feel.dryFire = dry; feel.impacts = imp;
            EditorUtility.SetDirty(feel);

            driver.eventSource = audio;
            EditorUtility.SetDirty(driver);
            sb.AppendLine("WeaponFeel wired; foley events " + (driver.eventTimes?.Length ?? 0));

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            return sb.ToString();
        }

        // ================================================================ particles

        static ParticleSystem PS(string name, Transform parent, Material mat, bool additive, Action<ParticleSystem> setup)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.playOnAwake = false; m.loop = false; m.duration = .5f; m.simulationSpace = ParticleSystemSimulationSpace.World; m.scalingMode = ParticleSystemScalingMode.Hierarchy; m.maxParticles = 64;
            var e = ps.emission; e.enabled = false; e.rateOverTime = 0;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            setup(ps);
            return ps;
        }

        static void Burst(ParticleSystem ps, int min, int max)
        {
            var e = ps.emission; e.enabled = true; e.rateOverTime = 0; e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)min, (short)max) });
        }

        static void Grow(ParticleSystem ps, float to)
        {
            var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f / to), new Keyframe(.25f, .55f), new Keyframe(1, 1f)));
        }

        static void Fade(ParticleSystem ps, float peak)
        {
            var c = ps.colorOverLifetime; c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(peak, .08f), new GradientAlphaKey(peak * .55f, .45f), new GradientAlphaKey(0, 1) });
            c.color = g;
        }

        // ================================================================ materials / textures

        static Material ParticleMat(string name, Texture2D tex, bool additive)
        {
            string path = Folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", additive ? 2 : 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent; m.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(m); return m;
        }

        static Material LitMat(string name, Color c, float metal, float smooth, Texture2D tex = null, bool transparent = false)
        {
            string path = Folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            if (transparent)
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent - 10; m.SetOverrideTag("RenderType", "Transparent");
                // Decal: no specular / reflections where it is transparent.
                m.SetFloat("_BlendModePreserveSpecular", 0); m.SetFloat("_EnvironmentReflections", 0); m.SetFloat("_SpecularHighlights", 0);
                m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            EditorUtility.SetDirty(m); return m;
        }

        static float R(float x, float y) => new Vector2(x - .5f, y - .5f).magnitude;
        static float Edge(float r) => Mathf.Clamp01((.5f - r) / .08f);
        static float Fbm(float x, float y) { float s = 0, a = .5f, f = 1; for (int i = 0; i < 4; i++) { s += a * Mathf.PerlinNoise(x * f + 13.1f, y * f + 7.7f); a *= .5f; f *= 2.03f; } return s; }

        static Texture2D Tex(string name, int size, Func<float, float, float> alpha, bool dark = false)
        {
            string path = Folder + "/" + name + ".png";
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size, v = (y + .5f) / size, a = Mathf.Clamp01(alpha(u, v));
                    byte c = dark ? (byte)(18 + 40 * Mathf.Clamp01(R(u, v) * 2f - .3f)) : (byte)255;
                    px[y * size + x] = new Color32(c, c, dark ? (byte)(c * .95f) : c, (byte)(a * 255));
                }
            t.SetPixels32(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = true; imp.sRGBTexture = true; imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ================================================================ audio synthesis

        static AudioClip Wav(string name, float[] data)
        {
            string path = Folder + "/" + name + ".wav";
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int bytes = data.Length * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(SR); w.Write(SR * 2); w.Write((short)2); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                foreach (var s in data) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (AudioImporter)AssetImporter.GetAtPath(path);
            var st = imp.defaultSampleSettings; st.loadType = AudioClipLoadType.DecompressOnLoad; imp.defaultSampleSettings = st; imp.forceToMono = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static float Lp(float fc) => 1f - Mathf.Exp(-2f * Mathf.PI * fc / SR);

        static float[] Finish(float[] x, float peak, float drive = 1.6f)
        {
            float m = x.Max(Mathf.Abs); if (m < 1e-6f) return x;
            float norm = (float)Math.Tanh(drive);
            for (int i = 0; i < x.Length; i++) x[i] = (float)Math.Tanh(drive * x[i] / m) / norm * peak;
            int fade = Mathf.Min(x.Length / 4, SR / 50);
            for (int i = 0; i < fade; i++) x[x.Length - 1 - i] *= i / (float)fade;
            return x;
        }

        /// <summary>9 mm report in a concrete room: crack, body, low boom, slide clack, early reflections, long tail.</summary>
        static float[] Shot(int seed, float tone)
        {
            var rnd = new Random(seed);
            int n = (int)(SR * 1.9f);
            var dry = new float[n]; var outp = new float[n];
            float lb = 0, lt = 0, lt2 = 0, prev = 0, phase = 0, aB = Lp(1300 * tone), aT = Lp(520), aT2 = Lp(180);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR, w = (float)rnd.NextDouble() * 2 - 1;
                lb += aB * (w - lb); lt += aT * (w - lt); lt2 += aT2 * (lt - lt2);
                float crack = (w - prev) * .55f * Mathf.Exp(-t / .0045f); prev = w;
                float body = lb * 3.2f * Mathf.Exp(-t / .05f);
                phase += 2 * Mathf.PI * (40f + 115f * tone * Mathf.Exp(-t / .03f)) / SR;
                float boom = Mathf.Sin(phase) * Mathf.Exp(-t / .16f) * (1 - Mathf.Exp(-t / .0015f)) * .95f;
                float clack = t > .024f ? w * Mathf.Exp(-(t - .024f) / .0022f) * .22f : 0;
                dry[i] = crack + body + boom + clack;
                float tail = (lt * 3.4f + lt2 * 5f) * Mathf.Exp(-t / .62f) * (1 - Mathf.Exp(-t / .025f)) * .23f;
                outp[i] = dry[i] + tail;
            }
            foreach (var (d, g) in new[] { (.017f, .38f), (.031f, .28f), (.052f, .22f), (.079f, .15f), (.113f, .1f), (.161f, .07f) })
            {
                int k = (int)(d * SR); float lp = 0, a = Lp(2200);
                for (int i = k; i < n; i++) { lp += a * (dry[i - k] - lp); outp[i] += lp * g; }
            }
            return Finish(outp, .97f, 1.7f);
        }

        static float[] Casing(int seed)
        {
            var rnd = new Random(seed);
            int n = (int)(SR * .75f); var x = new float[n];
            float[] tb = { 0f, .1f + (float)rnd.NextDouble() * .02f, .175f, .228f, .262f }, ab = { 1f, .52f, .3f, .17f, .09f };
            float[] f = { 3300, 5420, 7950, 10150 }, d = { .09f, .06f, .04f, .028f }, a = { 1, .6f, .4f, .25f };
            for (int b = 0; b < tb.Length; b++)
            {
                float detune = 1 + ((float)rnd.NextDouble() - .5f) * .03f;
                for (int i = (int)(tb[b] * SR); i < n; i++)
                {
                    float s = i / (float)SR - tb[b], v = 0;
                    for (int k = 0; k < f.Length; k++) v += Mathf.Sin(2 * Mathf.PI * f[k] * detune * s + k) * Mathf.Exp(-s / d[k]) * a[k];
                    v += ((float)rnd.NextDouble() * 2 - 1) * Mathf.Exp(-s / .0015f) * .6f;
                    x[i] += v * ab[b];
                }
            }
            return Finish(x, .8f, 1.2f);
        }

        static float[] Click(float len, float at, float ring, float ringDecay, float gain, int seed, float[] into = null)
        {
            var rnd = new Random(seed);
            int n = (int)(SR * len); var x = into ?? new float[n]; float prev = 0;
            for (int i = (int)(at * SR); i < x.Length; i++)
            {
                float s = i / (float)SR - at, w = (float)rnd.NextDouble() * 2 - 1;
                x[i] += ((w - prev) * Mathf.Exp(-s / .0025f) + Mathf.Sin(2 * Mathf.PI * ring * s) * Mathf.Exp(-s / ringDecay) * .45f) * gain; prev = w;
            }
            return x;
        }

        static float[] Friction(float[] x, float from, float to, float lo, float hi, float gain, int seed)
        {
            var rnd = new Random(seed); float l1 = 0, l2 = 0, a1 = Lp(hi), a2 = Lp(lo);
            for (int i = (int)(from * SR); i < (int)(to * SR) && i < x.Length; i++)
            {
                float w = (float)rnd.NextDouble() * 2 - 1; l1 += a1 * (w - l1); l2 += a2 * (w - l2);
                float k = (i / (float)SR - from) / (to - from);
                x[i] += (l1 - l2) * Mathf.Sin(k * Mathf.PI) * gain * 2.5f;
            }
            return x;
        }

        static float[] Thunk(float[] x, float at, float freq, float decay, float gain, int seed)
        {
            var rnd = new Random(seed); float lp = 0, a = Lp(900);
            for (int i = (int)(at * SR); i < x.Length; i++)
            {
                float s = i / (float)SR - at, w = (float)rnd.NextDouble() * 2 - 1; lp += a * (w - lp);
                x[i] += (Mathf.Sin(2 * Mathf.PI * freq * s) * Mathf.Exp(-s / decay) + lp * 3f * Mathf.Exp(-s / .02f)) * gain;
            }
            return x;
        }

        static float[] DryFire() { var x = Click(.22f, 0f, 2400, .018f, 1f, 3); Click(.22f, .032f, 1700, .012f, .45f, 4, x); return Finish(x, .6f, 1.1f); }
        static float[] MagOut() { var x = Click(.5f, 0f, 2900, .015f, .6f, 5); Friction(x, .03f, .24f, 700, 3200, .5f, 6); Thunk(x, .25f, 320, .05f, .35f, 7); return Finish(x, .65f, 1.2f); }
        static float[] MagIn() { var x = new float[(int)(SR * .42f)]; Friction(x, 0f, .085f, 800, 3000, .35f, 8); Click(.42f, .09f, 2100, .02f, 1f, 9, x); Thunk(x, .09f, 720, .045f, .6f, 10); return Finish(x, .85f, 1.4f); }
        static float[] SlidePull() { var x = new float[(int)(SR * .36f)]; Friction(x, 0f, .13f, 1500, 5200, .6f, 11); Click(.36f, .125f, 3300, .03f, .7f, 12, x); return Finish(x, .62f, 1.2f); }
        static float[] SlideRelease()
        {
            var x = Click(.5f, 0f, 3100, .05f, 1f, 13); Thunk(x, 0f, 1800, .04f, .45f, 14);
            var rnd = new Random(15); float lp = 0, a = Lp(600);
            for (int i = 0; i < x.Length; i++) { float t = i / (float)SR, w = (float)rnd.NextDouble() * 2 - 1; lp += a * (w - lp); x[i] += lp * Mathf.Exp(-t / .18f) * .25f; }
            return Finish(x, .9f, 1.5f);
        }
    }
}
#endif
#if UNITY_EDITOR
namespace Reservoir.Editor
{
    /// <summary>Dev-only: in play mode, fire the real ShotFired path at whatever the camera faces and capture muzzle / impact frames.</summary>
    [UnityEditor.InitializeOnLoad]
    static class WeaponFxPlayShots
    {
        const string Key = "Reservoir.WeaponFxPlayShots";
        static UnityEngine.GameObject view;
        static readonly System.Text.StringBuilder log = new System.Text.StringBuilder();
        static WeaponFxPlayShots()
        {
            UnityEditor.EditorApplication.update += Tick;
            UnityEngine.Application.logMessageReceived += (m, s, t) => { if (UnityEditor.SessionState.GetInt(Key, 0) > 0 && (t == UnityEngine.LogType.Error || t == UnityEngine.LogType.Exception) && log.Length < 3000) log.AppendLine(t + ": " + m); };
        }
        public static string Start()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) UnityEditor.SceneManagement.EditorSceneManager.OpenScene(FrontendBuilder.FinalPath);
            UnityEditor.SessionState.SetInt(Key, 1); UnityEditor.SessionState.SetFloat(Key + ".at", 0);
            UnityEditor.EditorApplication.EnterPlaymode();
            Cleanup();
            return "play → weapon fx shots";
        }

        static void Fire()
        {
            var w = UnityEngine.Object.FindAnyObjectByType<PlayerWeapon>();
            var cam = w.GetComponentInChildren<UnityEngine.Camera>(true);
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            void Set(string prop, object v) => typeof(PlayerWeapon).GetField("<" + prop + ">k__BackingField", flags).SetValue(w, v);
            w.Ammo.TryConsumeRound();
            var ray = cam.ViewportPointToRay(new UnityEngine.Vector3(.5f, .5f, 0));
            if (UnityEngine.Physics.Raycast(ray, out var hit, 50f, ~0, UnityEngine.QueryTriggerInteraction.Ignore)) { Set("LastHitCollider", hit.collider); Set("LastHitPoint", hit.point); Set("LastHitNormal", hit.normal); UnityEditor.SessionState.SetVector3(Key + ".hit", hit.point); UnityEditor.SessionState.SetVector3(Key + ".n", hit.normal); log.AppendLine("hit " + hit.collider.name + " d " + hit.distance.ToString("F1")); }
            else Set("LastHitCollider", null);
            var flash = (UnityEngine.GameObject)typeof(PlayerWeapon).GetField("muzzleFlash", flags).GetValue(w); if (flash) flash.SetActive(true);
            var d = (System.Action)typeof(PlayerWeapon).GetField("ShotFired", flags).GetValue(w);
            d?.Invoke();
        }

        static void Cleanup()
        {
            foreach (var c in UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.Camera>())
                if (c != null && c.name == "FxShotCam") UnityEngine.Object.DestroyImmediate(c.gameObject);
        }

        static void Shot(string name, bool impactView)
        {
            var w = UnityEngine.Object.FindAnyObjectByType<PlayerWeapon>();
            var cam = w.GetComponentInChildren<UnityEngine.Camera>(true);
            if (view != null) UnityEngine.Object.DestroyImmediate(view);
            Cleanup();
            if (impactView)
            {
                view = new UnityEngine.GameObject("FxShotCam") { hideFlags = UnityEngine.HideFlags.HideAndDontSave };
                var c = view.AddComponent<UnityEngine.Camera>(); c.CopyFrom(cam); c.depth = 100; c.targetTexture = null;
                var dd = view.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); dd.renderPostProcessing = true; dd.volumeLayerMask = ~0;
                var p = UnityEditor.SessionState.GetVector3(Key + ".hit", UnityEngine.Vector3.zero); var n = UnityEditor.SessionState.GetVector3(Key + ".n", UnityEngine.Vector3.up);
                var from = p + n * .55f + UnityEngine.Vector3.Cross(n, UnityEngine.Vector3.up).normalized * .25f + UnityEngine.Vector3.up * .1f;
                view.transform.position = from; view.transform.LookAt(p); c.fieldOfView = 55; c.nearClipPlane = .01f;
                var l = new UnityEngine.GameObject("FxShotTorch").AddComponent<UnityEngine.Light>(); l.type = UnityEngine.LightType.Spot; l.range = 4; l.spotAngle = 60; l.intensity = 2.5f; l.transform.SetParent(view.transform, false);
            }
            string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "Screenshots", "Pistol"));
            UnityEngine.ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "fx_" + name + ".png"));
            var feel = UnityEngine.Object.FindAnyObjectByType<WeaponFeel>(); var imp = UnityEngine.Object.FindAnyObjectByType<ImpactEffects>();
            log.AppendLine("  counts: " + string.Join(" ", UnityEngine.Object.FindObjectsByType<UnityEngine.ParticleSystem>(UnityEngine.FindObjectsSortMode.None).Where(p => p.particleCount > 0 || p.name.StartsWith("Impact") || p.name == "Smoke").Select(p => p.name + "=" + p.particleCount + (p.isPlaying ? "p" : "") + "@" + p.transform.position.ToString("F1"))));
            log.AppendLine(name + " feel shots " + (feel ? feel.ShotsHandled : -1) + " light " + (feel && feel.muzzleLight ? feel.muzzleLight.enabled + "/" + feel.muzzleLight.intensity.ToString("F1") : "-") + " impacts " + (imp ? imp.Spawned : -1) + " recoil " + (feel && feel.recoilTarget ? feel.recoilTarget.localPosition.ToString("F3") : "-"));
        }

        static void Tick()
        {
            int stage = UnityEditor.SessionState.GetInt(Key, 0);
            if (stage == 0 || !UnityEditor.EditorApplication.isPlaying) return;
            double now = UnityEditor.EditorApplication.timeSinceStartup;
            float at = UnityEditor.SessionState.GetFloat(Key + ".at", 0);
            if (at == 0) { UnityEditor.SessionState.SetFloat(Key + ".at", (float)(now + 6)); return; }
            if (now < at) return;
            float next = .02f;
            try
            {
                switch (stage)
                {
                    case 1: Fire(); next = .001f; break;
                    case 2: Shot("1_flash", false); next = .2f; break;
                    case 3: Shot("2_smoke", false); next = .7f; break;
                    case 4: Shot("3_after", false); Fire(); next = .001f; break;
                    case 5: Shot("4_impact_sparks", true); next = .35f; break;
                    case 6: Shot("5_impact_dust", true); next = 1.5f; break;
                    case 7: Shot("6_impact_hole", true); next = .5f; break;
                    case 8: if (view != null) UnityEngine.Object.DestroyImmediate(view); Cleanup(); stage = 99; break;
                }
            }
            catch (System.Exception e) { log.AppendLine("ERROR " + e); stage = 99; }
            if (stage < 99) { UnityEditor.SessionState.SetInt(Key, stage + 1); UnityEditor.SessionState.SetFloat(Key + ".at", (float)(now + next)); return; }
            UnityEditor.SessionState.SetInt(Key, 0);
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "Logs", "ClaudeBridge")), "play.txt"), log + "\nDONE");
            log.Clear();
            UnityEditor.EditorApplication.ExitPlaymode();
        }
    }
}
#endif
