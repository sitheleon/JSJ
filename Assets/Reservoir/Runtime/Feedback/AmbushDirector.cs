using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Reservoir
{
    /// <summary>
    /// Residents are not standing around in plain sight: each one is kept out of the level until the player gets close,
    /// then it steps out from where the player is NOT looking (behind a corner, a pillar, a doorway) with a sting
    /// and comes straight at them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AmbushDirector : MonoBehaviour
    {
        [Serializable] public sealed class Ambush
        {
            public GameObject enemy;
            [Min(1f)] public float radius = 9f;
            [Tooltip("Wait until the spot is out of the player's view so the resident never pops in on screen.")] public bool requireHidden = true;
            [Range(0f, 1f)] public float stingVolume = .85f;
            [NonSerialized] public bool done;
        }

        public Transform player;
        public Camera view;
        public Ambush[] ambushes = new Ambush[0];
        public AudioClip[] stings = new AudioClip[0];
        public AudioClip[] screams = new AudioClip[0];
        [Tooltip("Spatial source used for the sting (moved to the resident).")] public AudioSource stingSource;
        [Min(1f)] public float maxPathFactor = 1.9f;

        public int Released { get; private set; }
        float nextPoll;
        NavMeshPath scratch;

        void Awake()
        {
            foreach (var a in ambushes) if (a.enemy != null) a.enemy.SetActive(false);
            if (player == null) { var p = FindAnyObjectByType<ReservoirFirstPersonController>(); if (p != null) { player = p.transform; view = p.PlayerCamera; } }
        }

        void Update()
        {
            if (player == null || Time.timeScale <= 0f || Time.time < nextPoll) return;
            nextPoll = Time.time + .12f;
            var session = FinalSession.Instance;
            foreach (var a in ambushes)
            {
                if (a.done || a.enemy == null) continue;
                var id = a.enemy.GetComponent<StableSaveId>();
                if (session != null && id != null && session.IsEnemyDead(id.Id)) { a.done = true; continue; }
                Vector3 at = a.enemy.transform.position, d = at - player.position;
                if (Mathf.Abs(d.y) > 2.6f) continue;
                d.y = 0f;
                if (d.sqrMagnitude > a.radius * a.radius) continue;
                if (a.requireHidden && Visible(at) && d.magnitude > 2.2f) continue;
                if (!Reachable(at, a.radius * maxPathFactor)) continue;
                StartCoroutine(Release(a));
            }
        }

        bool Visible(Vector3 at)
        {
            if (view == null) return false;
            foreach (float h in new[] { .4f, 1.1f, 1.7f })
            {
                Vector3 point = at + Vector3.up * h;
                Vector3 v = view.WorldToViewportPoint(point);
                if (v.z <= 0f || v.x < -.08f || v.x > 1.08f || v.y < -.08f || v.y > 1.08f) continue;
                Vector3 o = view.transform.position;
                if (!Physics.Raycast(o, point - o, out var hit, Vector3.Distance(o, point) - .3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }

        bool Reachable(Vector3 at, float maxLength)
        {
            scratch ??= new NavMeshPath();
            if (!NavMesh.SamplePosition(at, out var a, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(player.position, out var b, 1.5f, NavMesh.AllAreas)) return false;
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, scratch) || scratch.status != NavMeshPathStatus.PathComplete) return false;
            float len = 0f; var c = scratch.corners; for (int i = 1; i < c.Length; i++) len += Vector3.Distance(c[i - 1], c[i]);
            return len <= maxLength;
        }

        IEnumerator Release(Ambush a)
        {
            a.done = true; Released++;
            var e = a.enemy;
            e.SetActive(true);
            var gsm = GameStateManager.Instance;
            if (e.TryGetComponent(out EnemyAI ai) && gsm != null && !gsm.mainMenu) ai.enabled = gsm.State == ReservoirGameState.Playing;
            if (stingSource != null)
            {
                stingSource.transform.position = e.transform.position + Vector3.up * 1.5f;
                if (stings.Length > 0) stingSource.PlayOneShot(stings[UnityEngine.Random.Range(0, stings.Length)], a.stingVolume * GameSettings.Sfx);
                if (screams.Length > 0) stingSource.PlayOneShot(screams[UnityEngine.Random.Range(0, screams.Length)], a.stingVolume * .8f * GameSettings.Sfx);
            }
            var cam = player.GetComponent<BodycamCamera>();
            if (cam != null) cam.Kick(new Vector3(0f, -.01f, -.02f), new Vector3(-2.2f, UnityEngine.Random.Range(-1.5f, 1.5f), UnityEngine.Random.Range(-2f, 2f)));
            yield return null; yield return null;   // let EnemyAI.Start put the agent on the NavMesh
            if (ai != null) ai.Alert(Time.time);
        }
    }
}
