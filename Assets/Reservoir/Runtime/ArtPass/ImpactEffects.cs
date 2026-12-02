using UnityEngine;

namespace Reservoir
{
    /// <summary>
    /// Bullet impacts: on hard surfaces sparks, a dust puff, small debris and a bullet hole (pooled quads);
    /// on enemies a blood mist and droplets, no hole. Particle systems simulate in world space and are moved to each hit.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ImpactEffects : MonoBehaviour
    {
        public ParticleSystem sparks, dust, debris, blood, bloodDrops;
        public Material decalMaterial;
        [Min(0)] public int decalCount = 48;
        public float decalSize = .075f;

        Transform[] decals;
        int next;

        public int Spawned { get; private set; }

        void Awake()
        {
            if (decalMaterial == null || decalCount == 0) return;
            decals = new Transform[decalCount];
            var mesh = BuildQuad();
            for (int i = 0; i < decalCount; i++)
            {
                var g = new GameObject("BulletHole_" + i, typeof(MeshFilter), typeof(MeshRenderer));
                g.transform.SetParent(transform, false);
                g.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = decalMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                g.SetActive(false);
                decals[i] = g.transform;
            }
        }

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "BulletHoleQuad" };
            m.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateBounds();
            return m;
        }

        public void Spawn(Vector3 point, Vector3 normal, Collider hit)
        {
            Spawned++;
            if (normal.sqrMagnitude < .01f) normal = -transform.forward;
            bool flesh = hit != null && (hit.GetComponentInParent<EnemyHitbox>() != null || hit.GetComponentInParent<EnemyHealth>() != null);
            var look = Quaternion.LookRotation(normal);
            // A body still falling (ragdoll) takes the hit.
            if (hit != null && hit.attachedRigidbody != null && !hit.attachedRigidbody.isKinematic) hit.attachedRigidbody.AddForceAtPosition(-normal * 18f, point, ForceMode.Impulse);
            if (flesh)
            {
                Emit(blood, point, look, Random.Range(8, 13));
                Emit(bloodDrops, point, look, Random.Range(6, 10));
                return;
            }
            Emit(sparks, point, look, Random.Range(7, 14));
            Emit(dust, point, look, Random.Range(5, 8));
            Emit(debris, point, look, Random.Range(3, 6));
            if (decals != null)
            {
                var d = decals[next++ % decals.Length];
                d.gameObject.SetActive(true);
                d.SetPositionAndRotation(point + normal * .003f, Quaternion.LookRotation(-normal) * Quaternion.Euler(0, 0, Random.Range(0f, 360f)));
                d.localScale = Vector3.one * decalSize * Random.Range(.8f, 1.2f);
            }
        }

        static void Emit(ParticleSystem ps, Vector3 p, Quaternion r, int count)
        {
            if (ps == null) return;
            ps.transform.SetPositionAndRotation(p, r);
            ps.Emit(count);
        }
    }
}
