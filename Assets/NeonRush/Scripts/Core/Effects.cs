using UnityEngine;

namespace NeonRush
{
    /// <summary>Искры (удар об отбойник, авария). Одна система частиц на всю игру.</summary>
    public static class Effects
    {
        static ParticleSystem _sparks;

        public static void Sparks(Vector3 pos, int count, float speed = 1f)
        {
            if (_sparks == null) Create();
            _sparks.transform.position = pos;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            for (int i = 0; i < count; i++)
            {
                p.velocity = new Vector3(Random.Range(-6f, 6f), Random.Range(2f, 7f), Random.Range(-4f, 10f)) * speed;
                p.startLifetime = Random.Range(0.25f, 0.7f);
                p.startSize = Random.Range(0.05f, 0.12f);
                _sparks.Emit(p, 1);
            }
        }

        static void Create()
        {
            var go = new GameObject("Sparks");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;

            var em = ps.emission;
            em.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = NeonMaterials.I.sparks;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.lengthScale = 1.5f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            _sparks = ps;
        }
    }
}
