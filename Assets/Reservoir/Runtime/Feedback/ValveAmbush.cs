using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// B2 valve 1: the moment the valve is shut, a resident comes out from behind the pillar in the room
    /// (pipe groan from the pillar, lights stutter, sting + shriek, camera flinch) and hunts the player.
    /// A loaded save after the scare simply puts the living resident back once the player is near.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ValveAmbush : MonoBehaviour
    {
        public string id = "valve1_pillar";
        public ValveController valve;
        public EnemyAI enemy;
        [Tooltip("Behind the pillar as seen from the valve.")] public Transform hideSpot;
        public AudioSource source;
        public AudioClip creak, sting, shriek;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Seconds after the valve reports closed.")] [Min(0f)] public float delay = .9f;
        [Min(0f)] public float lightRadius = 10f;

        public bool Fired { get; private set; }
        public bool Released { get; private set; }

        Light[] lights; float[] baseIntensity;

        void Awake()
        {
            if (enemy != null) enemy.gameObject.SetActive(false);
        }

        void OnEnable() { if (valve != null) valve.Closed += OnClosed; }
        void OnDisable() { if (valve != null) valve.Closed -= OnClosed; }

        void Start()
        {
            var found = new List<Light>(); var vals = new List<float>();
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type != LightType.Directional && Vector3.Distance(l.transform.position, transform.position) <= lightRadius && l.GetComponentInParent<PlayerHealth>() == null)
                { found.Add(l); vals.Add(l.intensity); }
            lights = found.ToArray(); baseIntensity = vals.ToArray();
        }

        void OnClosed(ValveController v)
        {
            if (Fired) return;
            var subs = FindAnyObjectByType<StorySubtitles>();
            if (subs != null && !string.IsNullOrEmpty(id) && subs.HasSpoken("scare_" + id)) { Fired = true; return; }
            Fired = true;
            subs?.MarkSpoken("scare_" + id);   // saved: a loaded game does not replay it
            StartCoroutine(Run());
        }

        bool Alive()
        {
            if (enemy == null) return false;
            var sid = enemy.GetComponent<StableSaveId>(); var session = FinalSession.Instance;
            return !(session != null && sid != null && session.IsEnemyDead(sid.Id));
        }

        IEnumerator Run()
        {
            yield return new WaitForSeconds(delay);
            var at = hideSpot != null ? hideSpot.position : transform.position;
            Play(creak, at + Vector3.up * 2f, .8f);
            yield return new WaitForSeconds(.45f);
            StartCoroutine(Stutter(1.2f));
            Play(sting, at + Vector3.up * 1.4f, 1f);
            var player = FindAnyObjectByType<ReservoirFirstPersonController>();
            var cam = player != null ? player.GetComponent<BodycamCamera>() : null;
            if (cam != null) cam.Kick(new Vector3(0f, -.012f, -.025f), new Vector3(-2.5f, Random.Range(-2f, 2f), Random.Range(-2f, 2f)));
            if (Alive()) Wake(at);
            yield return new WaitForSeconds(.35f);
            Play(shriek, at + Vector3.up * 1.6f, .8f);
            Released = true;
        }

        void Wake(Vector3 at)
        {
            if (at != Vector3.zero) enemy.transform.position = at;
            enemy.gameObject.SetActive(true);
            var gsm = GameStateManager.Instance;
            if (gsm != null && !gsm.mainMenu) enemy.enabled = gsm.State == ReservoirGameState.Playing;
            StartCoroutine(AlertSoon());
        }

        IEnumerator AlertSoon() { yield return null; yield return null; if (enemy != null && enemy.isActiveAndEnabled) enemy.Alert(Time.time); }   // after EnemyAI.Start puts the agent on the NavMesh

        void Update()
        {
            // Loaded after the scare: the living resident is back in the room once the player comes near.
            if (Fired || enemy == null || valve == null || !valve.IsClosed) return;
            var subs = FindAnyObjectByType<StorySubtitles>();
            if (subs == null || !subs.HasSpoken("scare_" + id)) return;
            var p = FindAnyObjectByType<ReservoirFirstPersonController>();
            if (p == null || Vector3.Distance(p.transform.position, transform.position) > 14f) return;
            Fired = Released = true;
            if (Alive()) Wake(Vector3.zero);
        }

        IEnumerator Stutter(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) { SetLights(Mathf.PerlinNoise(Time.time * 24f, 7.3f) > .45f ? .85f : .06f); yield return null; }
            for (int f = 0; f < 6; f++) { SetLights(f % 2 == 0 ? .1f : .7f); yield return new WaitForSeconds(Random.Range(.05f, .12f)); }
            SetLights(1f);
        }

        void SetLights(float k)
        {
            if (lights == null) return;
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                var fl = lights[i].GetComponent<LightFlicker>();
                if (fl != null && fl.enabled) fl.Override = k >= .99f ? -1f : k;
                else lights[i].intensity = baseIntensity[i] * k;
            }
        }

        void Play(AudioClip clip, Vector3 at, float vol)
        {
            if (source == null || clip == null) return;
            source.transform.position = at;
            source.PlayOneShot(clip, vol * volume * GameSettings.Sfx);
        }
    }
}
