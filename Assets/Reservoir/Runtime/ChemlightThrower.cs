using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Throws a cracked chemlight from the player's camera (quickbar key 3, via <see cref="RecoveryItems.TryUse"/>).
    /// The thrown stick is <see cref="ThrownChemlight"/> loaded from Resources/Chemlight_Thrown (built by
    /// Editor/ChemlightPass from Assets/_Game/Assets/clight.gltf). At most <see cref="maxActive"/> glow at once;
    /// the oldest fades out when another is thrown. Before it flies it is held up close for a moment
    /// (<see cref="holdTime"/>): raised into view, bent until the ampoule cracks, shaken, then thrown, so the
    /// modelled detail (ribbed cap, ring, printed markings) is seen at arm's length every time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChemlightThrower : MonoBehaviour
    {
        public const string ResourcePath = "Chemlight_Thrown";

        [SerializeField] private ThrownChemlight prefab;
        [SerializeField, Min(1)] private int maxActive = 5;
        [SerializeField, Min(0f)] private float throwSpeed = 9f;
        [SerializeField, Min(0f)] private float upward = 2.5f;
        [Tooltip("Seconds the stick is held up in view (raise, crack, shake) before it is thrown. 0 throws at once.")]
        [SerializeField, Min(0f)] private float holdTime = .9f;
        [Tooltip("Hand pose relative to the camera: right, up, forward (metres).")]
        [SerializeField] private Vector3 holdOffset = new Vector3(-.15f, -.02f, .32f);

        static readonly List<ThrownChemlight> active = new List<ThrownChemlight>();
        public static IReadOnlyList<ThrownChemlight> Active { get { active.RemoveAll(c => c == null); return active; } }
        public ThrownChemlight Last { get; private set; }
        /// <summary>A stick is in the hand and about to be thrown.</summary>
        public bool Holding { get; private set; }

        ReservoirFirstPersonController controller;
        CharacterController body;
        AudioSource voice;

        void Awake()
        {
            controller = GetComponent<ReservoirFirstPersonController>();
            body = GetComponent<CharacterController>();
        }

        public bool Throw(out string result)
        {
            if (Holding) { result = "이미 케미라이트를 꺾고 있다"; return false; }
            var cam = controller != null && controller.PlayerCamera != null ? controller.PlayerCamera : Camera.main;
            if (cam == null) { result = "던질 수 없습니다."; return false; }
            var ct = cam.transform;

            if (prefab == null) prefab = Resources.Load<ThrownChemlight>(ResourcePath);
            var stick = prefab != null ? Instantiate(prefab, HoldPosition(ct, 0f), HoldRotation(ct, 0f)) : ThrownChemlight.CreateFallback(ct.position + ct.forward * .35f, ct.rotation);
            stick.name = "Chemlight_Thrown";
            Last = stick;
            active.RemoveAll(c => c == null);
            active.Add(stick);
            while (active.Count > maxActive) { active[0].Expire(); active.RemoveAt(0); }

            if (holdTime > 0f && isActiveAndEnabled) { stick.Hold(); StartCoroutine(HoldAndThrow(stick, cam)); }
            else { PlayCrack(); Release(stick, ct); }
            result = "케미라이트를 꺾어 던졌다 — 한동안 주변이 밝아진다";
            return true;
        }

        // hand pose over the hold: 0 → .2 raise, .2 → .35 bend, crack at .35, shake, throw at 1
        Vector3 HoldPosition(Transform ct, float u)
        {
            float raise = Mathf.SmoothStep(0f, 1f, u / .2f);
            Vector3 local = Vector3.Lerp(holdOffset + new Vector3(-.04f, -.16f, -.06f), holdOffset, raise);
            if (u > .35f && u < .9f) local.y += Mathf.Sin((u - .35f) * 70f) * .012f * (1f - (u - .35f) / .55f);   // shake
            if (u > .9f) local += new Vector3(.06f, .05f, -.05f) * Mathf.SmoothStep(0f, 1f, (u - .9f) / .1f);   // wind-up
            return ct.TransformPoint(local);
        }

        Quaternion HoldRotation(Transform ct, float u)
        {
            // held in the free left hand (the pistol owns the centre): it lies across the view, ring up and to the left, turning slowly on its axis so the markings pass by
            float bend = u < .35f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.2f, .35f, u)) * 14f : Mathf.Lerp(14f, 0f, (u - .35f) / .1f);
            float roll = Mathf.Lerp(65f, 115f, u);   // the markings are printed on the tube's local ±x faces; 90° turns one to the camera
            return ct.rotation * Quaternion.Euler(bend, 0f, 76f) * Quaternion.Euler(0f, roll, 0f);
        }

        IEnumerator HoldAndThrow(ThrownChemlight stick, Camera cam)
        {
            Holding = true;
            float start = Time.time; bool cracked = false;
            while (stick != null && cam != null)
            {
                float u = (Time.time - start) / holdTime;
                if (!cracked && u >= .35f) { cracked = true; stick.Ignite(); PlayCrack(); }
                if (u >= 1f) break;
                stick.transform.SetPositionAndRotation(HoldPosition(cam.transform, u), HoldRotation(cam.transform, u));
                yield return null;
            }
            Holding = false;
            if (stick == null || cam == null) yield break;
            if (!cracked) PlayCrack();
            Release(stick, cam.transform);
        }

        void Release(ThrownChemlight stick, Transform ct)
        {
            // spawn by the right hand, pulled back if a wall is closer than that
            Vector3 origin = ct.position;
            Vector3 spawn = origin + ct.forward * .35f + ct.right * .12f - ct.up * .12f;
            Vector3 dir = spawn - origin;
            foreach (var hit in Physics.SphereCastAll(origin, .03f, dir.normalized, dir.magnitude + .05f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(transform) && hit.distance < (spawn - origin).magnitude)
                    spawn = origin + dir.normalized * Mathf.Max(0f, hit.distance - .06f);

            stick.transform.SetPositionAndRotation(spawn, ct.rotation * Quaternion.Euler(70f, 0f, 0f));

            Vector3 velocity = ct.forward * throwSpeed + Vector3.up * upward;
            if (body != null) velocity += Vector3.ProjectOnPlane(body.velocity, Vector3.up) * .5f;
            Vector3 spin = ct.right * Random.Range(9f, 14f) + Random.insideUnitSphere * 2f;
            stick.Launch(velocity, spin, GetComponentsInChildren<Collider>());
        }

        void OnDisable() { Holding = false; }

        void PlayCrack()
        {
            if (voice == null)
            {
                voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false; voice.spatialBlend = 0f;
                var foley = GetComponent<PlayerFoley>();
                if (foley != null && foley.oneShots != null) voice.outputAudioMixerGroup = foley.oneShots.outputAudioMixerGroup;
            }
            voice.pitch = Random.Range(.95f, 1.05f);
            voice.PlayOneShot(ChemlightSfx.Crack, .8f);
        }
    }

    /// <summary>Small procedural sounds for the chemlight (no clip assets needed).</summary>
    public static class ChemlightSfx
    {
        static AudioClip crack, tick;
        const int Rate = 44100;

        /// <summary>Two plastic snaps (the inner ampoule breaking) then a short liquid shake.</summary>
        public static AudioClip Crack => crack != null ? crack : crack = Build("ChemlightCrack", .62f, (t, rnd) =>
        {
            float s = 0f;
            s += Snap(t, 0f, rnd) + Snap(t, .045f, rnd) * .6f;
            if (t > .14f)
            {
                float u = t - .14f;
                float shake = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 9f)) * Mathf.Exp(-u * 3.2f);
                s += (float)(rnd.NextDouble() * 2 - 1) * .16f * shake;
            }
            return s;
        }, lowpass: .35f);

        /// <summary>A light plastic tap on the floor.</summary>
        public static AudioClip Tick => tick != null ? tick : tick = Build("ChemlightTick", .06f, (t, rnd) =>
            (float)(rnd.NextDouble() * 2 - 1) * Mathf.Exp(-t * 120f) * .7f + Mathf.Sin(t * 2f * Mathf.PI * 1900f) * Mathf.Exp(-t * 90f) * .3f, lowpass: .6f);

        static float Snap(float t, float at, System.Random rnd)
        {
            float u = t - at;
            if (u < 0f || u > .03f) return 0f;
            return ((float)(rnd.NextDouble() * 2 - 1) * .9f + Mathf.Sin(u * 2f * Mathf.PI * 2600f) * .4f) * Mathf.Exp(-u * 180f);
        }

        static AudioClip Build(string name, float seconds, System.Func<float, System.Random, float> f, float lowpass)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            var rnd = new System.Random(7);
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                y += (f(i / (float)Rate, rnd) - y) * lowpass;
                data[i] = Mathf.Clamp(y, -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
