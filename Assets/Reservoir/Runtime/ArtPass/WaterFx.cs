using System.Collections.Generic;
using UnityEngine;

namespace Reservoir
{
    /// <summary>A water surface (flat renderer using Reservoir/Water). Lets gameplay FX find the water level at a point.</summary>
    [DisallowMultipleComponent]
    public sealed class WaterSurface : MonoBehaviour
    {
        public static readonly List<WaterSurface> All = new List<WaterSurface>();
        Renderer rend;

        void OnEnable() { rend = GetComponent<Renderer>(); if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        public float Height => rend != null ? rend.bounds.max.y : transform.position.y;
        public bool ContainsXZ(Vector3 p, float margin = 0f)
        {
            if (rend == null || !rend.enabled || !gameObject.activeInHierarchy) return false;
            var b = rend.bounds;
            return p.x >= b.min.x - margin && p.x <= b.max.x + margin && p.z >= b.min.z - margin && p.z <= b.max.z + margin;
        }

        /// <summary>Highest surface above (or just below) <paramref name="feet"/> within the given band.</summary>
        public static bool TryGetSurface(Vector3 feet, float below, float above, out float height)
        {
            height = float.MinValue; bool found = false;
            foreach (var s in All)
            {
                if (s == null || !s.ContainsXZ(feet)) continue;
                float h = s.Height, rel = h - feet.y;
                if (rel < -below || rel > above || h <= height) continue;
                height = h; found = true;
            }
            return found;
        }

        /// <summary>First water surface the ray crosses (top side) before <paramref name="maxDistance"/>.</summary>
        public static bool Raycast(Ray ray, float maxDistance, out Vector3 point)
        {
            point = default; float best = maxDistance; bool found = false;
            if (ray.direction.y > -1e-3f) return false;
            foreach (var s in All)
            {
                if (s == null) continue;
                float t = (s.Height - ray.origin.y) / ray.direction.y;
                if (t <= 0 || t >= best) continue;
                var p = ray.origin + ray.direction * t;
                if (!s.ContainsXZ(p)) continue;
                best = t; point = p; found = true;
            }
            return found;
        }
    }

    /// <summary>
    /// Feeds the water shader its ring ripples (global arrays) and owns the shared splash particle system.
    /// Anything can call <see cref="Emit"/> / <see cref="Splash"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(500)]
    public sealed class WaterRipples : MonoBehaviour
    {
        public const int Max = 32;
        public static WaterRipples Instance { get; private set; }
        public ParticleSystem splash;
        public AudioClip[] splashClips;
        public int Emitted { get; private set; }

        static readonly int RipplesId = Shader.PropertyToID("_WaterRipples"), DataId = Shader.PropertyToID("_WaterRippleData"),
            CountId = Shader.PropertyToID("_WaterRippleCount"), TimeId = Shader.PropertyToID("_WaterTime");
        readonly Vector4[] ripples = new Vector4[Max], data = new Vector4[Max];
        int next, count;

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; Shader.SetGlobalFloat(CountId, 0); }

        public static void Emit(Vector3 position, float strength)
        {
            var w = Instance; if (w == null) return;
            w.ripples[w.next] = new Vector4(position.x, position.y, position.z, Time.time);
            w.data[w.next] = new Vector4(strength, 0, 0, 0);
            w.next = (w.next + 1) % Max; w.count = Mathf.Min(w.count + 1, Max); w.Emitted++;
        }

        /// <summary>Droplets thrown up from the surface; <paramref name="up"/> ≈ how hard (m/s).</summary>
        public static void Splash(Vector3 position, int droplets, float up, float spread, float volume = 0f)
        {
            var w = Instance; if (w == null) return;
            if (w.splash != null)
            {
                var ep = new ParticleSystem.EmitParams();
                for (int i = 0; i < droplets; i++)
                {
                    var r = Random.insideUnitCircle * spread;
                    ep.position = position + new Vector3(r.x * .3f, .01f, r.y * .3f);
                    ep.velocity = new Vector3(r.x, Random.Range(.5f, 1f) * up, r.y);
                    ep.startSize = Random.Range(.012f, .035f);
                    ep.startLifetime = Random.Range(.35f, .7f);
                    w.splash.Emit(ep, 1);
                }
            }
            if (volume > 0f && w.splashClips != null && w.splashClips.Length > 0)
                AudioSource.PlayClipAtPoint(w.splashClips[Random.Range(0, w.splashClips.Length)], position, volume);
        }

        void LateUpdate()
        {
            Shader.SetGlobalFloat(TimeId, Time.time);
            Shader.SetGlobalVectorArray(RipplesId, ripples);
            Shader.SetGlobalVectorArray(DataId, data);
            Shader.SetGlobalFloat(CountId, count);
        }
    }

    /// <summary>Ripples (and a little spray) under anything that wades: the player and the residents.</summary>
    [DisallowMultipleComponent]
    public sealed class WaterWader : MonoBehaviour
    {
        public float stride = .55f, strength = 1f, idleInterval = 1.8f;
        public int droplets = 4;
        EnemyHealth enemyHealth; Vector3 last; float idleAt;
        public bool InWater { get; private set; }

        void Awake() { enemyHealth = GetComponent<EnemyHealth>(); }
        void OnEnable() { last = transform.position; }

        void Update()
        {
            if (enemyHealth != null && enemyHealth.IsDead) { InWater = false; return; }
            var pos = transform.position;
            InWater = WaterSurface.TryGetSurface(pos, .15f, 1.4f, out float h);
            if (!InWater) { last = pos; return; }
            var delta = pos - last; delta.y = 0;
            float moved = delta.magnitude;
            if (moved >= stride)
            {
                float speed = moved / Mathf.Max(Time.deltaTime, 1e-3f);
                var at = new Vector3(pos.x, h, pos.z) + delta.normalized * .15f;
                WaterRipples.Emit(at, strength * Mathf.Clamp(.5f + moved, .6f, 1.4f));
                WaterRipples.Splash(at, droplets, Mathf.Clamp(.6f + speed * .12f, .7f, 1.8f), .7f);
                last = pos; idleAt = Time.time + idleInterval;
            }
            else if (Time.time >= idleAt)
            {
                WaterRipples.Emit(new Vector3(pos.x, h, pos.z), strength * .3f);
                idleAt = Time.time + idleInterval * Random.Range(.8f, 1.3f);
            }
        }
    }

    /// <summary>Gunshots that cross a water surface throw up a splash and a strong ripple where they enter.</summary>
    [DisallowMultipleComponent]
    public sealed class WaterShotFx : MonoBehaviour
    {
        public PlayerWeapon weapon;
        public int Splashes { get; private set; }
        void OnEnable() { if (weapon == null) weapon = FindAnyObjectByType<PlayerWeapon>(); if (weapon != null) weapon.ShotFired += OnShot; }
        void OnDisable() { if (weapon != null) weapon.ShotFired -= OnShot; }

        void OnShot()
        {
            var player = weapon.GetComponent<ReservoirFirstPersonController>();
            var cam = player != null ? player.PlayerCamera : Camera.main; if (cam == null) return;
            var ray = cam.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
            float max = weapon.LastHitCollider != null ? Vector3.Distance(ray.origin, weapon.LastHitPoint) + .05f : weapon.Range;
            if (!WaterSurface.Raycast(ray, max, out var p)) return;
            Splashes++;
            WaterRipples.Emit(p, 1.6f);
            WaterRipples.Splash(p, 16, 2.6f, .9f, .55f);
        }
    }

    /// <summary>Ceiling drips: now and then a drop lands on a water surface at one of its points.</summary>
    [DisallowMultipleComponent]
    public sealed class WaterDrips : MonoBehaviour
    {
        public Vector3[] points = new Vector3[0];
        public Vector2 interval = new Vector2(1.2f, 3.5f);
        float[] nextAt;

        void Start() { nextAt = new float[points.Length]; for (int i = 0; i < nextAt.Length; i++) nextAt[i] = Time.time + Random.Range(0f, interval.y); }

        void Update()
        {
            for (int i = 0; i < points.Length; i++)
            {
                if (Time.time < nextAt[i]) continue;
                nextAt[i] = Time.time + Random.Range(interval.x, interval.y);
                var p = points[i];
                // Only where there is water right now (follows a rising flood). A drip point over a floor that is still
                // dry (the B3 flood before it starts) used to throw splash droplets up out of bare concrete.
                if (!WaterSurface.TryGetSurface(p + Vector3.down * .3f, .5f, 1f, out float h)) continue;
                p.y = h;
                WaterRipples.Emit(p, .55f);
                WaterRipples.Splash(p, 2, .9f, .25f);
            }
        }
    }
}
