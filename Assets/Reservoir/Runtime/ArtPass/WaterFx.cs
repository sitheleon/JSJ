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
}
