using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// A cracked, thrown chemlight: tumbles with physics, glows green (point light + emissive tube) after a short
    /// crack-and-shake ramp, holds for <see cref="lifetime"/> seconds and fades out over the last <see cref="fade"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ThrownChemlight : MonoBehaviour
    {
        public static readonly Color Green = new Color(.38f, 1f, .46f);
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseId = Shader.PropertyToID("_BaseColor");
        /// <summary>Unlit tube: the milky white plastic. As it lights, the albedo darkens to the material's own so the glow is not washed out.</summary>
        static readonly Color UnlitTube = new Color(.84f, .88f, .82f);

        [SerializeField] private Light glow;
        [Tooltip("Renderers whose material carries the emissive tube (both LODs).")]
        [SerializeField] private Renderer[] tubes;
        [SerializeField, Min(0f)] private float peakIntensity = 2.6f;
        [SerializeField, Min(0f)] private float emission = .9f;
        [SerializeField, Min(0f)] private float rampTime = .6f;
        [SerializeField, Min(1f)] private float lifetime = 180f;
        [SerializeField, Min(0f)] private float fade = 30f;
        [SerializeField] private Color litTube = new Color(.05f, .14f, .07f);
        [Header("Lure")]
        [Tooltip("Seconds after landing that the stick draws nearby residents (see EnemyAI.TryLure). The glow lasts longer than this.")]
        [SerializeField, Min(0f)] private float lureDuration = 18f;
        [Tooltip("Seconds between lure offers while it lasts (residents that come into range or lose the player join in).")]
        [SerializeField, Min(.1f)] private float lurePulse = .75f;

        Rigidbody rb;
        MaterialPropertyBlock block;
        AudioSource tapSource;
        float born, expireFrom = -1f, expireLevel;
        float lastTap;
        float launchedAt = -1f, landedAt = -1f, nextLurePulse;
        bool held, lit = true;
        Collider[] colliders;

        /// <summary>0 → 1 glow level (light and tube).</summary>
        public float Brightness { get; private set; }
        public Light Glow => glow;
        public float Lifetime => lifetime;
        /// <summary>True while still in the player's hand (kinematic, no collisions).</summary>
        public bool Held => held;
        /// <summary>Landed, glowing and still inside its lure window: residents nearby are drawn to it.</summary>
        public bool Luring => landedAt >= 0f && lit && expireFrom < 0f && Time.time - landedAt < lureDuration && Brightness > .2f;
        public float LureDuration => lureDuration;
        /// <summary>Residents that took the lure so far.</summary>
        public int Lured { get; private set; }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            block = new MaterialPropertyBlock();
            born = Time.time;
            if (glow == null) glow = GetComponentInChildren<Light>(true);
            if (tubes == null || tubes.Length == 0) tubes = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>();
            Apply(0f);
        }

        /// <summary>Puts the stick in the hand: kinematic, no collisions, dark until <see cref="Ignite"/>.</summary>
        public void Hold()
        {
            held = true; lit = false;
            rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
            foreach (var c in colliders) c.enabled = false;
            Apply(0f);
        }

        /// <summary>The ampoule breaks: the glow starts its crack-and-shake ramp.</summary>
        public void Ignite() { if (lit) return; lit = true; born = Time.time; }

        public void Launch(Vector3 velocity, Vector3 angularVelocity, Collider[] ignore)
        {
            Ignite();
            if (held)
            {
                held = false;
                rb.isKinematic = false; rb.interpolation = RigidbodyInterpolation.Interpolate;
                foreach (var c in colliders) c.enabled = true;
            }
            if (ignore != null)
                foreach (var mine in GetComponentsInChildren<Collider>())
                    foreach (var other in ignore)
                        if (other != null) Physics.IgnoreCollision(mine, other);
            rb.linearVelocity = velocity;
            rb.angularVelocity = angularVelocity;
            launchedAt = Time.time;
        }

        /// <summary>Fades out over two seconds (too many sticks glowing).</summary>
        public void Expire()
        {
            if (expireFrom >= 0f) return;
            expireFrom = Time.time; expireLevel = Brightness;
        }

        void Update()
        {
            if (!lit) { Apply(0f); return; }
            float t = Time.time - born;
            // crack + shake: flickers up to full over rampTime
            float level = Mathf.SmoothStep(0f, 1f, t / rampTime);
            if (t < rampTime) level *= .75f + .25f * Mathf.Abs(Mathf.Sin(t * 38f));
            if (t > lifetime - fade) level *= Mathf.Clamp01((lifetime - t) / Mathf.Max(.01f, fade));
            if (expireFrom >= 0f) level = Mathf.Min(level, expireLevel * Mathf.Clamp01(1f - (Time.time - expireFrom) / 2f));
            // the chemical glow is steady; a very slight shimmer keeps it alive
            level *= 1f + .025f * (Mathf.PerlinNoise(t * 1.7f, 3.1f) - .5f);
            Apply(level);

            // landed: it has come (nearly) to rest after the throw, or has been flying for 2 s
            if (landedAt < 0f && launchedAt >= 0f && !held && Time.time - launchedAt > .25f
                && (rb.linearVelocity.sqrMagnitude < .3f * .3f || Time.time - launchedAt > 2f))
                landedAt = nextLurePulse = Time.time;
            if (Luring && Time.time >= nextLurePulse)
            {
                nextLurePulse = Time.time + lurePulse;
                Lured += EnemyAI.OfferLure(this);
            }

            if (t >= lifetime || (expireFrom >= 0f && Time.time - expireFrom >= 2f) || transform.position.y < -200f)
                Destroy(gameObject);
        }

        void LateUpdate()
        {
            // keep the point light a little above the stick (and above shallow water), so the floor is lit evenly and the stick itself is not blown out
            // in the hand it sits just beyond the stick instead, so the stick is seen in its own rim light, not washed green
            if (glow == null) return;
            var cam = held ? Camera.main : null;
            Vector3 at = cam != null ? transform.position + cam.transform.forward * .3f + Vector3.up * .05f : transform.position + Vector3.up * .22f;
            glow.transform.SetPositionAndRotation(at, Quaternion.identity);
        }

        void Apply(float level)
        {
            Brightness = level;
            if (glow != null) { glow.intensity = peakIntensity * level * (held ? .45f : 1f); glow.enabled = level > .002f; }
            block.SetColor(EmissionId, Green * (emission * level));
            block.SetColor(BaseId, Color.Lerp(UnlitTube, litTube, Mathf.Clamp01(level * 3f)));
            foreach (var r in tubes) if (r != null) r.SetPropertyBlock(block, 0);   // submesh 0 is the tube; cap and text keep their own colours
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.relativeVelocity.magnitude < 1.2f || Time.time - lastTap < .08f) return;
            lastTap = Time.time;
            if (tapSource == null)
            {
                tapSource = gameObject.AddComponent<AudioSource>();
                tapSource.playOnAwake = false; tapSource.spatialBlend = 1f; tapSource.minDistance = 1f; tapSource.maxDistance = 18f;
                tapSource.rolloffMode = AudioRolloffMode.Linear;
            }
            tapSource.pitch = Random.Range(.85f, 1.2f);
            tapSource.PlayOneShot(ChemlightSfx.Tick, Mathf.Clamp01(c.relativeVelocity.magnitude / 7f));
        }

        /// <summary>Used only if the Resources prefab is missing (e.g. a test scene): a plain glowing capsule.</summary>
        public static ThrownChemlight CreateFallback(Vector3 position, Quaternion rotation)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = new Vector3(.03f, .1f, .03f);
            var r = go.GetComponent<Renderer>();
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(.6f, 1f, .65f)); m.EnableKeyword("_EMISSION");
            r.sharedMaterial = m;
            var rb = go.AddComponent<Rigidbody>(); rb.mass = .06f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var lg = new GameObject("Glow"); lg.transform.SetParent(go.transform, false);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = Green; l.range = 7f; l.shadows = LightShadows.None;
            return go.AddComponent<ThrownChemlight>();
        }
    }
}
