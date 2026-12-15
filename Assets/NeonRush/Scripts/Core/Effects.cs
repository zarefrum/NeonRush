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

        /// <summary>Взрыв: огненные клубы, искры и вспышка света.</summary>
        public static void Explosion(Vector3 pos)
        {
            Sparks(pos, 220, 2.2f);
            var go = new GameObject("Explosion");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.15f;
            var em = ps.emission;
            em.enabled = false;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.12f), 0.35f), new GradientColorKey(new Color(0.5f, 0.1f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = NeonMaterials.I.lightPoolWarm;
            for (int i = 0; i < 90; i++)
                ps.Emit(new ParticleSystem.EmitParams
                {
                    position = pos + Random.insideUnitSphere * 0.8f,
                    velocity = new Vector3(Random.Range(-7f, 7f), Random.Range(1f, 9f), Random.Range(-6f, 8f)),
                    startLifetime = Random.Range(0.6f, 1.7f),
                    startSize = Random.Range(2.5f, 6f),
                    startColor = Color.white,
                }, 1);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.6f, 0.25f);
            l.range = 45f;
            l.intensity = 40f;
            l.shadows = LightShadows.None;
            go.AddComponent<FadeLight>();
            Object.Destroy(go, 3f);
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

    /// <summary>Гаснущая вспышка.</summary>
    public class FadeLight : MonoBehaviour
    {
        void Update()
        {
            var l = GetComponent<Light>();
            l.intensity *= Mathf.Exp(-5f * Time.deltaTime);
        }
    }
}
