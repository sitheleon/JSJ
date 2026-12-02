using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Chest-mounted body camera feel for the player camera: the lens sits a little below and in front of the eyes,
    /// trails fast turns, rolls with each step, jolts on landing, firing and damage, and drifts slightly while idle.
    /// Runs in LateUpdate on top of the controller's pitch, so aiming still follows the view.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class BodycamCamera : MonoBehaviour
    {
        [Header("Mount")]
        public Vector3 mountOffset = new Vector3(0f, -.16f, .1f);
        [Range(60f, 110f)] public float fieldOfView = 88f;

        [Header("Motion")]
        [Range(0f, 2f)] public float intensity = 1f;
        public float stepFrequency = 1.85f;
        public float bobHeight = .03f, bobSide = .022f, stepRoll = 1.4f;
        [Tooltip("Bank into turns (deg per deg/s). Roll keeps the screen centre, so aim is unaffected.")] public float turnRoll = .022f;
        [Tooltip("Yaw trail behind turns; shifts the aim point, keep small.")] public float turnLag = 0f;
        public float maxTurnOffset = 3.5f;
        public float idleDrift = .25f;

        ReservoirFirstPersonController controller;
        CharacterController body;
        PlayerHealth health;
        PlayerWeapon weapon;
        PlayerFoley foley;
        [Tooltip("Small downward jolt each time a foot lands.")] public float footfallKick = 1f;
        Camera cam;
        float phase, speedBlend, yawVelocity, lastYaw, noiseSeed;
        bool wasGrounded = true;
        float fallSpeed;
        Vector3 joltPos; Vector3 joltRot;   // decaying impulse (position m, rotation deg)
        Vector3 joltPosVel; Vector3 joltRotVel;

        public Vector3 CurrentOffset { get; private set; }

        void Awake()
        {
            controller = GetComponent<ReservoirFirstPersonController>();
            body = GetComponent<CharacterController>();
            health = GetComponent<PlayerHealth>();
            weapon = GetComponentInChildren<PlayerWeapon>(true);
            if (weapon == null) weapon = FindAnyObjectByType<PlayerWeapon>();
            foley = GetComponent<PlayerFoley>();
            noiseSeed = Random.value * 100f;
            lastYaw = transform.eulerAngles.y;
        }

        void Start()
        {
            cam = controller != null ? controller.PlayerCamera : GetComponentInChildren<Camera>();
            if (cam != null) cam.fieldOfView = fieldOfView;
        }

        void OnEnable()
        {
            if (health != null) health.Damaged += OnDamaged;
            if (weapon != null) weapon.ShotFired += OnShot;
            if (foley != null) foley.Stepped += OnStep;
        }

        void OnDisable()
        {
            if (health != null) health.Damaged -= OnDamaged;
            if (weapon != null) weapon.ShotFired -= OnShot;
            if (foley != null) foley.Stepped -= OnStep;
        }

        void OnStep(bool sprint)
        {
            float k = footfallKick * intensity * (sprint ? 1.5f : 1f);
            Kick(new Vector3(0f, -.006f * k, 0f), new Vector3(.45f * k, 0f, Random.Range(-.3f, .3f) * k));
        }

        void OnDamaged(int amount) => Kick(new Vector3(0f, -.03f, -.04f), new Vector3(-4f, Random.Range(-3f, 3f), Random.Range(-6f, 6f)));
        void OnShot() => Kick(new Vector3(0f, .004f, -.02f), new Vector3(-1.4f, Random.Range(-.5f, .5f), Random.Range(-.8f, .8f)));

        public void Kick(Vector3 position, Vector3 rotation) { joltPosVel += position * 30f; joltRotVel += rotation * 30f; }

        void LateUpdate()
        {
            if (cam == null || controller == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float sdt = Mathf.Min(dt, .033f);

            // Horizontal speed drives the gait.
            Vector3 v = body != null ? body.velocity : Vector3.zero; v.y = 0f;
            float speed = v.magnitude;
            bool grounded = body == null || body.isGrounded;
            float targetBlend = grounded ? Mathf.Clamp01(speed / Mathf.Max(.1f, controller.WalkSpeed)) : 0f;
            speedBlend = Mathf.MoveTowards(speedBlend, targetBlend, dt * 4f);
            if (foley != null)
                phase = Mathf.PI * (foley.Steps + foley.StrideProgress);   // one bob per footstep, dip on the footfall
            else phase += dt * stepFrequency * Mathf.Lerp(.6f, 1f, speedBlend) * Mathf.Max(.5f, speed / Mathf.Max(.1f, controller.WalkSpeed)) * Mathf.PI * 2f * (speedBlend > .01f ? 1f : 0f);
            float sprint = Mathf.Clamp01((speed - controller.WalkSpeed) / Mathf.Max(.1f, controller.SprintSpeed - controller.WalkSpeed));
            float amp = speedBlend * (1f + sprint * .8f) * intensity;

            Vector3 pos = new Vector3(Mathf.Sin(phase) * bobSide, -Mathf.Abs(Mathf.Cos(phase)) * bobHeight, 0f) * amp;
            Vector3 rot = new Vector3(Mathf.Abs(Mathf.Cos(phase)) * .9f, 0f, Mathf.Sin(phase) * stepRoll) * amp;

            // Turning: the chest mount trails the body and banks into the turn.
            float yaw = transform.eulerAngles.y;
            float dYaw = Mathf.DeltaAngle(lastYaw, yaw); lastYaw = yaw;
            // A snap (respawn, scripted look-at) is not a body turn: no lag, no bank.
            if (Mathf.Abs(dYaw) > 25f) { dYaw = 0f; yawVelocity = 0f; }
            float rate = Mathf.Clamp(dYaw / dt, -400f, 400f);
            yawVelocity = Mathf.Lerp(yawVelocity, rate, 1f - Mathf.Exp(-dt * 10f));
            rot.y += Mathf.Clamp(-yawVelocity * turnLag, -maxTurnOffset, maxTurnOffset) * intensity;
            rot.z += Mathf.Clamp(-yawVelocity * turnRoll, -maxTurnOffset, maxTurnOffset) * intensity;

            // Idle hand-held drift.
            float t = Time.time * .35f + noiseSeed;
            rot += new Vector3(Mathf.PerlinNoise(t, 0f) - .5f, Mathf.PerlinNoise(0f, t) - .5f, (Mathf.PerlinNoise(t, t) - .5f) * .6f) * idleDrift * 2f * intensity;

            // Landing.
            if (!grounded) fallSpeed = Mathf.Min(fallSpeed, controller.VerticalSpeed);
            if (grounded && !wasGrounded && fallSpeed < -4f)
            {
                float k = Mathf.Clamp01((-fallSpeed - 4f) / 10f) + .3f;
                Kick(new Vector3(0f, -.06f * k, 0f), new Vector3(5f * k, 0f, Random.Range(-2f, 2f) * k));
            }
            if (grounded) fallSpeed = 0f;
            wasGrounded = grounded;

            // Damped spring for jolts.
            Spring(ref joltPos, ref joltPosVel, sdt);
            Spring(ref joltRot, ref joltRotVel, sdt);
            pos += joltPos; rot += joltRot;

            CurrentOffset = mountOffset + pos;
            cam.transform.localPosition = new Vector3(0f, controller.EyeHeight, 0f) + CurrentOffset;
            cam.transform.localRotation = Quaternion.Euler(controller.Pitch, 0f, 0f) * Quaternion.Euler(rot);
        }

        static void Spring(ref Vector3 x, ref Vector3 v, float dt)
        {
            const float k = 160f, d = 18f;
            v += (-k * x - d * v) * dt;
            x += v * dt;
        }
    }
}
