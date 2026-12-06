using System.Collections.Generic;
using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// "Bodycam footage" for the news ending: during the escape run it renders the player camera (no HUD, no OSD —
    /// overlay canvases are not part of a camera render) into a few small RenderTextures, keeping the frames where
    /// monsters are closest and most centred. NewsEnding cuts between them. Added at runtime by ExitSequence.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NewsFootage : MonoBehaviour
    {
        public const int Width = 960, Height = 540, Keep = 3;

        sealed class Shot { public RenderTexture tex; public float score, time; }
        static readonly List<Shot> shots = new List<Shot>();
        float next;

        /// <summary>Kept shots, oldest first.</summary>
        public static List<RenderTexture> Shots
        {
            get { var l = new List<RenderTexture>(); shots.Sort((a, b) => a.time.CompareTo(b.time)); foreach (var s in shots) if (s.tex != null) l.Add(s.tex); return l; }
        }

        /// <summary>The kept shot with the most monster in it, or null.</summary>
        public static RenderTexture Best
        {
            get { Shot best = null; foreach (var s in shots) if (s.tex != null && (best == null || s.score > best.score)) best = s; return best?.tex; }
        }

        public static void Begin(GameObject host)
        {
            Clear();
            if (!host.TryGetComponent(out NewsFootage _)) host.AddComponent<NewsFootage>();
        }

        public static void Clear()
        {
            foreach (var s in shots) if (s.tex != null) { s.tex.Release(); Destroy(s.tex); }
            shots.Clear();
        }

        /// <summary>Renders a camera into a new RenderTexture (caller owns it). Null without a camera.</summary>
        public static RenderTexture Grab(Camera cam)
        {
            if (cam == null) return null;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "NewsShot" };
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            try { cam.Render(); }
            finally { cam.targetTexture = prev; }
            return rt;
        }

        void LateUpdate()
        {
            if (Time.time < next) return;
            next = Time.time + .25f;
            var cam = Camera.main;
            if (cam == null) return;
            float score = Score(cam);
            if (score <= 0f) return;
            Shot worst = null;
            foreach (var s in shots) if (worst == null || s.score < worst.score) worst = s;
            if (shots.Count >= Keep && score <= worst.score) return;
            var rt = Grab(cam);
            if (rt == null) return;
            if (shots.Count >= Keep) { shots.Remove(worst); worst.tex.Release(); Destroy(worst.tex); }
            shots.Add(new Shot { tex = rt, score = score, time = Time.time });
            next = Time.time + 1.6f;   // spaced out so the kept frames differ
        }

        static float Score(Camera cam)
        {
            float score = 0f;
            foreach (var e in FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude))
            {
                if (e.State == EnemyState.Dead) continue;
                var v = cam.WorldToViewportPoint(e.transform.position + Vector3.up * 1.2f);
                if (v.z < 1.2f || v.z > 14f || v.x < .12f || v.x > .88f || v.y < .1f || v.y > .9f) continue;
                if (Physics.Linecast(cam.transform.position, e.transform.position + Vector3.up * 1.2f, out var hit, ~0, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(e.transform)) continue;   // behind a wall
                score += (1.2f - Mathf.Abs(v.x - .5f) * 1.6f) * (8f / v.z);
            }
            return score;
        }

    }
}
