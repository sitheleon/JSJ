using System.Collections;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Weight of a pistol shot: layered report with room echo (random variant / pitch), spring recoil on the view model
    /// (kick back, muzzle rise, twist), a camera jolt through the bodycam rig, a short hot muzzle light, muzzle particles
    /// (flash core, side petals, sparks, smoke, lingering barrel wisp), a casing landing a moment later, impacts and a dry-fire click.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WeaponFeel : MonoBehaviour
    {
        public PlayerWeapon weapon;
        public BodycamCamera bodycam;
        [Tooltip("View model holder that receives the spring recoil.")] public Transform recoilTarget;

        [Header("Muzzle")]
        public ParticleSystem[] muzzleBurst;
        public ParticleSystem barrelSmoke;
        public Light muzzleLight;
        public float lightIntensity = 9f;

        [Header("Audio")]
        public AudioSource source;
        public AudioClip[] shots;
        public AudioClip[] casings;
        public AudioClip dryFire;
        [Range(0f, 1f)] public float shotVolume = 1f;

        [Header("Impacts")]
        public ImpactEffects impacts;

        [Header("Recoil")]
        public Vector3 kickPosition = new Vector3(0f, .014f, -.075f);
        public Vector3 kickRotation = new Vector3(-11f, 2.5f, 4.5f);
        public float cameraPitch = 3.4f;
        public float stiffness = 210f, damping = 19f;

        Vector3 restPos, pos, posVel, rot, rotVel;
        Quaternion restRot;
        float lightAt = -1f;

        public int ShotsHandled { get; private set; }

        void Awake()
        {
            if (recoilTarget != null) { restPos = recoilTarget.localPosition; restRot = recoilTarget.localRotation; }
            if (muzzleLight != null) muzzleLight.enabled = false;
        }

        void OnEnable()
        {
            if (weapon != null) { weapon.ShotFired += OnShot; weapon.DryFired += OnDry; }
        }

        void OnDisable()
        {
            if (weapon != null) { weapon.ShotFired -= OnShot; weapon.DryFired -= OnDry; }
            if (recoilTarget != null) { recoilTarget.localPosition = restPos; recoilTarget.localRotation = restRot; }
            if (muzzleLight != null) muzzleLight.enabled = false;
        }

        void OnDry()
        {
            if (source != null && dryFire != null) source.PlayOneShot(dryFire, .8f);
            posVel += new Vector3(0, 0, -.01f) * 30f;
        }

        void OnShot()
        {
            ShotsHandled++;
            if (muzzleBurst != null) foreach (var ps in muzzleBurst) if (ps != null) { ps.Stop(true, ParticleSystemStopBehavior.StopEmitting); ps.Play(true); }
            if (barrelSmoke != null) { barrelSmoke.Stop(true, ParticleSystemStopBehavior.StopEmitting); barrelSmoke.Play(true); }
            lightAt = Time.time;

            if (source != null && shots != null && shots.Length > 0)
            {
                source.pitch = Random.Range(.95f, 1.04f);
                source.PlayOneShot(shots[Random.Range(0, shots.Length)], shotVolume);
            }
            if (casings != null && casings.Length > 0 && isActiveAndEnabled) StartCoroutine(Casing(Random.Range(.42f, .62f)));

            // Spring recoil (impulses), random sideways component.
            var k = kickRotation;
            posVel += kickPosition * 32f;
            rotVel += new Vector3(k.x, Random.Range(-k.y, k.y), Random.Range(-k.z, k.z)) * 32f;
            if (bodycam != null) bodycam.Kick(new Vector3(0f, .006f, -.04f), new Vector3(-cameraPitch, Random.Range(-1.1f, 1.1f), Random.Range(-2.4f, 2.4f)));

            if (impacts != null && weapon.LastHitCollider != null)
                impacts.Spawn(weapon.LastHitPoint, weapon.LastHitNormal, weapon.LastHitCollider);
        }

        IEnumerator Casing(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (source != null) source.PlayOneShot(casings[Random.Range(0, casings.Length)], Random.Range(.22f, .34f));
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, .033f);
            Spring(ref pos, ref posVel, dt);
            Spring(ref rot, ref rotVel, dt);
            if (recoilTarget != null)
            {
                recoilTarget.localPosition = restPos + pos;
                recoilTarget.localRotation = restRot * Quaternion.Euler(rot);
            }
            if (muzzleLight != null)
            {
                float t = Time.time - lightAt;
                bool on = lightAt >= 0 && t < .07f;
                muzzleLight.enabled = on;
                if (on) muzzleLight.intensity = lightIntensity * Mathf.Exp(-t / .016f) * Random.Range(.85f, 1.1f);
            }
        }

        void Spring(ref Vector3 x, ref Vector3 v, float dt)
        {
            v += (-stiffness * x - damping * v) * dt;
            x += v * dt;
        }
    }
}
