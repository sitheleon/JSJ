using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Reservoir
{
    /// <summary>
    /// Drives the animated pistol + arms view model from one baked clip that holds every action back to back.
    /// Sections are picked by game events: shots, the last shot (slide stays locked open), reload / empty reload
    /// (time-scaled to WeaponAmmo.ReloadDuration), a slide rack when the level starts, and an idle loop.
    /// The clip is evaluated manually through a PlayableGraph, so nothing else drives the Animator.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PistolViewModel : MonoBehaviour
    {
        [System.Serializable]
        public struct Section { public float start, end; public Section(float s, float e) { start = s; end = e; } public float Length => end - start; }

        public Animator animator;
        public AnimationClip clip;
        public PlayerWeapon weapon;
        public WeaponAmmo ammo;

        [Header("Sections (seconds in the clip)")]
        public Section fire = new Section(0f, .45f);
        public Section reload = new Section(.5f, 2.75f);
        public Section lastShot = new Section(2.75f, 3.1f);
        public Section emptyReload = new Section(3.1f, 5.8f);
        public Section rack = new Section(5.8f, 7.8f);
        public Section idle = new Section(7.8f, 8.8f);
        [Tooltip("Optional walk loop used instead of idle while the player moves (zero length = off).")]
        public Section walk;
        public CharacterController mover;
        [Tooltip("Horizontal speed (m/s) above which the walk loop plays.")] public float walkSpeed = 1.2f;
        [Tooltip("Fire section playback speed (the baked shot is slower than the fire interval).")]
        public float fireSpeed = 1.35f;
        public bool rackOnStart = true;

        [Header("Foley (clip times → sounds)")]
        public AudioSource eventSource;
        public float[] eventTimes;
        public AudioClip[] eventClips;
        [Range(0f, 1f)] public float eventVolume = .7f;

        PlayableGraph graph;
        AnimationClipPlayable playable;
        Section current;
        float time, speed = 1f;
        bool looping, holdEnd, wasReloading, lockedOpen;

        public string State { get; private set; } = "idle";
        public int EventsPlayed { get; private set; }
        public string LastEvent { get; private set; } = "";
        public float ClipTime => time;

        void OnEnable()
        {
            if (animator == null || clip == null) { enabled = false; return; }
            graph = PlayableGraph.Create("PistolViewModel");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "ViewModel", animator);
            playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            playable.SetSpeed(0);
            output.SetSourcePlayable(playable);
            if (weapon != null) weapon.ShotFired += OnShot;
            lockedOpen = ammo != null && ammo.Magazine == 0;
            if (lockedOpen) Hold(lastShot.end, "locked");
            else if (rackOnStart) Play(rack, 1f, false, "rack");
            else Idle();
            Evaluate();
        }

        void OnDisable()
        {
            if (weapon != null) weapon.ShotFired -= OnShot;
            if (graph.IsValid()) graph.Destroy();
        }

        /// <summary>Plays the shot section as if a round was fired (previews / tests).</summary>
        public void PreviewShot() => OnShot();

        void OnShot()
        {
            if (ammo != null && ammo.Magazine == 0) { lockedOpen = true; Play(lastShot, 1.4f, false, "lastshot", hold: true); }
            else Play(fire, fireSpeed, false, "fire");
        }

        void Play(Section s, float playbackSpeed, bool loop, string state, bool hold = false)
        {
            current = s; time = s.start; speed = playbackSpeed; looping = loop; holdEnd = hold; State = state;
        }

        void Hold(float at, string state) { current = new Section(at, at); time = at; speed = 0; looping = false; holdEnd = true; State = state; }
        void Idle() { if (lockedOpen) Hold(lastShot.end, "locked"); else if (Moving) Play(walk, 1f, true, "walk"); else Play(idle, 1f, true, "idle"); }

        bool Moving { get { if (mover == null || walk.Length <= 0f) return false; var v = mover.velocity; v.y = 0f; return v.magnitude > walkSpeed; } }

        void LateUpdate()
        {
            if (!graph.IsValid()) return;
            bool reloading = ammo != null && ammo.IsReloading;
            if (reloading && !wasReloading)
            {
                var s = lockedOpen ? emptyReload : reload;
                Play(s, s.Length / Mathf.Max(.1f, ammo.ReloadDuration), false, lockedOpen ? "emptyreload" : "reload");
            }
            else if (!reloading && wasReloading)
            {
                // Finished: the section plays out to its end, then idles with the slide forward. Cancelled: back to rest.
                if (ammo.Magazine > 0) lockedOpen = false;
                else Idle();
            }
            wasReloading = reloading;
            // Idle and walk loops swap as the player starts or stops moving.
            if ((State == "idle" && Moving) || (State == "walk" && !Moving)) Idle();

            float before = time;
            time += Time.deltaTime * speed;
            if (eventSource != null && eventTimes != null && speed > 0)
                for (int i = 0; i < eventTimes.Length && i < eventClips.Length; i++)
                    if (eventTimes[i] > before && eventTimes[i] <= Mathf.Min(time, current.end) && eventClips[i] != null) { eventSource.PlayOneShot(eventClips[i], eventVolume); EventsPlayed++; LastEvent = eventClips[i].name; }
            if (time >= current.end)
            {
                if (looping) time = current.start + Mathf.Repeat(time - current.start, Mathf.Max(.01f, current.Length));
                else if (holdEnd) { time = current.end; speed = 0; if (State == "lastshot") State = "locked"; }
                else if (!reloading) Idle();
                else time = current.end;
            }
            Evaluate();
        }

        void Evaluate()
        {
            playable.SetTime(time);
            graph.Evaluate();
        }
    }
}
