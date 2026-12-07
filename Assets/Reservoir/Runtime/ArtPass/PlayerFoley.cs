using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// The wearer's own sounds: footsteps by surface (concrete / metal / water) paced by distance travelled, landing,
    /// exertion and injury breathing, a heartbeat that follows the bodycam HR readout at low health, damage impacts,
    /// item pickup / use, and the bodycam's start-of-recording beep.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerFoley : MonoBehaviour
    {
        public CharacterController body;
        public ReservoirFirstPersonController controller;
        public PlayerHealth health;
        public PlayerHydration hydration;
        public PlayerInventory inventory;
        public BodycamHud hud;

        [Header("Sources")]
        public AudioSource oneShots;
        public AudioSource breathLoop, heartLoop;
        [Tooltip("Churning water bed while moving through water.")] public AudioSource wadeLoop;

        [Header("Clips")]
        public AudioClip[] stepsConcrete, stepsMetal, stepsWater;
        public AudioClip land, hurt, recBeep;
        [Tooltip("Player death (once, when health hits zero).")] public AudioClip death;
        public AudioClip pickupBottle, pickupGlass, drinkWater, drinkBacchus;
        [Tooltip("Duty-belt / kit rattle layered under some steps.")] public AudioClip[] gearClips;
        [Tooltip("Sole scuff when stopping or turning sharply.")] public AudioClip[] scuffClips;
        [Tooltip("Dedicated footstep source at the feet (falls back to oneShots).")] public AudioSource feetSource;

        [Header("Tuning")]
        [Range(0f, 1f)] public float unease;
        public float strideWalk = .78f, strideSprint = 1.12f, strideWater = .85f;
        [Range(0, 1)] public float gearChance = .55f, gearVolume = .22f;
        [Range(0, 1)] public float stepVolume = .5f;
        public string[] metalHints = { "grate", "metal", "catwalk", "steel", "plate", "stair", "bridge", "walkway" };

        float travelled, breathVol, heartVol, airTime, wadeVol;
        bool wasGrounded = true;
        int lastStep = -1, lastGear = -1;
        float currentStride = .78f, peakSpeed, scuffCooldown;

        /// <summary>A foot landed (true while sprinting). BodycamCamera dips the view on it.</summary>
        public event System.Action<bool> Stepped;
        /// <summary>0 at a footfall → 1 just before the next one.</summary>
        public float StrideProgress => Mathf.Clamp01(travelled / Mathf.Max(.1f, currentStride));

        public int Steps { get; private set; }
        public string LastSurface { get; private set; } = "";
        public float WadeTarget { get; private set; }

        void OnEnable()
        {
            if (health != null) { health.Damaged += OnDamaged; health.Died += OnDied; }
            if (inventory != null) { inventory.ItemAdded += OnAdded; inventory.ItemUsed += OnUsed; }
        }

        void OnDisable()
        {
            if (health != null) { health.Damaged -= OnDamaged; health.Died -= OnDied; }
            if (inventory != null) { inventory.ItemAdded -= OnAdded; inventory.ItemUsed -= OnUsed; }
        }

        void Start()
        {
            if (recBeep != null && oneShots != null) oneShots.PlayOneShot(recBeep, .35f);
            foreach (var s in new[] { breathLoop, heartLoop, wadeLoop }) if (s != null) { s.volume = 0; s.loop = true; if (s.clip != null) s.Play(); }
        }

        void OnDied() { if (death != null) Play(death, 1f, 1f); }
        void OnDamaged(int amount) { if (hurt != null) Play(hurt, Mathf.Lerp(.6f, 1f, amount / 40f), Random.Range(.92f, 1.06f)); }
        void OnAdded(RecoveryItemType t) => Play(t == RecoveryItemType.WaterBottle || t == RecoveryItemType.Chemlight ? pickupBottle : pickupGlass, .55f, Random.Range(.95f, 1.05f));
        void OnUsed(RecoveryItemType t) { if (t != RecoveryItemType.Chemlight) Play(t == RecoveryItemType.WaterBottle ? drinkWater : drinkBacchus, .65f, 1f); } // the chemlight plays its own crack (ChemlightThrower)

        void Play(AudioClip c, float vol, float pitch)
        {
            if (c == null || oneShots == null) return;
            oneShots.pitch = pitch;
            oneShots.PlayOneShot(c, vol);
        }

        void Update()
        {
            if (body == null || controller == null) return;
            bool dead = health != null && health.IsDead;
            Vector3 v = body.velocity; v.y = 0; float speed = v.magnitude;
            bool grounded = body.isGrounded;

            // Footsteps.
            if (!dead && grounded && speed > .4f)
            {
                bool sprint = speed > controller.WalkSpeed + .3f;
                travelled += speed * Time.deltaTime;
                bool wet = hydration != null && hydration.IsInWater;
                float stride = wet ? strideWater * (sprint ? 1.15f : 1f) : sprint ? strideSprint : strideWalk;
                currentStride = Mathf.MoveTowards(currentStride, stride, Time.deltaTime * 2f);
                if (travelled >= currentStride) { travelled -= currentStride; Step(speed, sprint); }
                peakSpeed = Mathf.Max(peakSpeed * (1f - Time.deltaTime * .8f), speed);
            }
            else if (speed <= .4f)
            {
                // Coming to a halt after real movement: the last foot plants with a short scuff.
                if (!dead && grounded && peakSpeed > controller.WalkSpeed * .6f && scuffCooldown <= 0f) { Scuff(Mathf.Clamp01(peakSpeed / Mathf.Max(.1f, controller.SprintSpeed))); scuffCooldown = .8f; }
                peakSpeed = 0f;
                travelled = Mathf.Min(travelled, (strideWalk * .6f));
            }
            scuffCooldown -= Time.deltaTime;

            // Landing.
            if (!grounded) airTime += Time.deltaTime;
            if (grounded && !wasGrounded && airTime > .25f && land != null) Play(land, Mathf.Clamp01(airTime * 1.2f) * .8f + .2f, 1f);
            if (grounded) airTime = 0;
            wasGrounded = grounded;

            // Wading bed: follows speed while in water.
            float wadeTarget = !dead && hydration != null && hydration.IsInWater && grounded ? Mathf.Clamp01(speed / Mathf.Max(.1f, controller.WalkSpeed)) * .55f : 0f;
            wadeVol = Mathf.MoveTowards(wadeVol, wadeTarget, Time.deltaTime * (wadeTarget > wadeVol ? 2.2f : 1.2f));
            WadeTarget = wadeTarget;
            if (wadeLoop != null) { wadeLoop.volume = wadeVol * GameSettings.Sfx; wadeLoop.pitch = .9f + Mathf.Clamp01(speed / 5f) * .2f; }

            // Breath: sprinting or badly hurt; heartbeat: low health or thirst, tempo from the HUD heart rate.
            float hp = health != null && health.MaxHealth > 0 ? (float)health.CurrentHealth / health.MaxHealth : 1f;
            float exertion = Mathf.Clamp01((speed - controller.WalkSpeed) / Mathf.Max(.1f, controller.SprintSpeed - controller.WalkSpeed));
            float fear = Mathf.Max(unease, FearDirector.Fear);
            float breathTarget = dead ? 0 : Mathf.Max(fear * .5f, Mathf.Max(exertion * .5f, Mathf.InverseLerp(.45f, .15f, hp) * .45f));
            breathVol = Mathf.MoveTowards(breathVol, breathTarget, Time.deltaTime * (breathTarget > breathVol ? .35f : .15f));
            if (breathLoop != null) { breathLoop.volume = breathVol * GameSettings.Sfx; breathLoop.pitch = 1f + exertion * .18f; }

            float heartTarget = dead ? 0 : Mathf.Max(fear * .75f, Mathf.InverseLerp(.4f, .12f, hp) * .8f);
            heartVol = Mathf.MoveTowards(heartVol, heartTarget, Time.deltaTime * .4f);
            if (heartLoop != null)
            {
                heartLoop.volume = heartVol * GameSettings.Sfx;
                float hr = hud != null ? hud.HeartRate : Mathf.Lerp(70f, 125f, 1f - hp);
                heartLoop.pitch = Mathf.Clamp(hr / 70f, .8f, 2f);
            }
        }

        void Step(float speed, bool sprint)
        {
            AudioClip[] set = stepsConcrete; string surface = "concrete";
            if (hydration != null && hydration.IsInWater) { set = stepsWater; surface = "water"; }
            else if (Physics.Raycast(transform.position + Vector3.up * .3f, Vector3.down, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore) && IsMetal(hit.collider)) { set = stepsMetal; surface = "metal"; }
            if (set == null || set.Length == 0) return;
            int i = Random.Range(0, set.Length); if (set.Length > 1 && i == lastStep) i = (i + 1) % set.Length; lastStep = i;
            Steps++; LastSurface = surface;
            // Louder and a touch lower when running, softer when creeping; every step slightly different.
            float pace = Mathf.Clamp01(speed / Mathf.Max(.1f, controller.SprintSpeed));
            float vol = stepVolume * Mathf.Lerp(.55f, 1.2f, pace) * Random.Range(.85f, 1.05f);
            float pitch = Random.Range(.92f, 1.06f) * (sprint ? .96f : 1f);
            var src = feetSource != null ? feetSource : oneShots;
            if (src != null && set[i] != null) { src.pitch = pitch; src.PlayOneShot(set[i], vol); }
            if (surface != "water" && gearClips != null && gearClips.Length > 0 && Random.value < gearChance * (sprint ? 1.4f : 1f))
            {
                int g = Random.Range(0, gearClips.Length); if (gearClips.Length > 1 && g == lastGear) g = (g + 1) % gearClips.Length; lastGear = g;
                Play(gearClips[g], gearVolume * Mathf.Lerp(.6f, 1.3f, pace), Random.Range(.95f, 1.08f));
            }
            Stepped?.Invoke(sprint);
        }

        void Scuff(float strength)
        {
            if (scuffClips == null || scuffClips.Length == 0 || (hydration != null && hydration.IsInWater)) return;
            var src = feetSource != null ? feetSource : oneShots; if (src == null) return;
            src.pitch = Random.Range(.94f, 1.06f);
            src.PlayOneShot(scuffClips[Random.Range(0, scuffClips.Length)], stepVolume * Mathf.Lerp(.35f, .75f, strength));
        }

        bool IsMetal(Collider c)
        {
            string n = (c.name + " " + (c.sharedMaterial != null ? c.sharedMaterial.name : "") + " " + (c.TryGetComponent<Renderer>(out var r) && r.sharedMaterial != null ? r.sharedMaterial.name : "")).ToLowerInvariant();
            foreach (var h in metalHints) if (n.Contains(h)) return true;
            return false;
        }
    }
}
