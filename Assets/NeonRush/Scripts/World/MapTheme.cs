using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeonRush
{
    /// <summary>
    /// Свет и небо выбранной карты. Ночной город настроен в самой сцене,
    /// а для «Островов сакуры» здесь включается жаркий летний день и летящие лепестки.
    /// </summary>
    public class MapTheme : MonoBehaviour
    {
        Transform _petals;
        Material _water;

        static void ShadowDistance(float d)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp) rp.shadowDistance = d;
        }

        public static void Apply()
        {
            if (!Modes.Day)
            {
                ShadowDistance(50f);
                return;
            }
            ShadowDistance(130f);
            var m = NeonMaterials.I;

            if (m.skyDay != null) RenderSettings.skybox = m.skyDay;
            if (m.cubeDay != null) RenderSettings.customReflectionTexture = m.cubeDay;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.66f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.6f, 0.58f, 0.6f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.36f, 0.3f);
            RenderSettings.fogColor = new Color(0.74f, 0.86f, 0.95f);
            RenderSettings.fogStartDistance = 130f;
            RenderSettings.fogEndDistance = 1050f;
            RenderSettings.reflectionIntensity = 0.85f;

            var sun = GameObject.Find("Moon Light");
            if (sun != null)
            {
                var l = sun.GetComponent<Light>();
                l.color = new Color(1f, 0.94f, 0.82f);
                l.intensity = 1.9f;
                l.shadowStrength = 0.75f;
                sun.transform.rotation = Quaternion.Euler(46f, 35f, 0f); // солнце спереди слева: тени ложатся к игроку
            }

            var vg = GameObject.Find("Global Volume");
            var vol = vg != null ? vg.GetComponent<Volume>() : null;
            if (vol != null)
            {
                var pr = vol.profile; // своя копия, файл не меняется
                if (pr.TryGet(out ColorAdjustments ca))
                {
                    ca.postExposure.Override(0.28f);
                    ca.contrast.Override(10f);
                    ca.saturation.Override(16f);
                }
                if (pr.TryGet(out SplitToning st))
                {
                    st.shadows.Override(new Color(0.48f, 0.5f, 0.55f));
                    st.highlights.Override(new Color(0.55f, 0.51f, 0.48f));
                }
                if (pr.TryGet(out Bloom bl))
                {
                    bl.intensity.Override(0.35f);
                    bl.threshold.Override(1.25f);
                }
                if (pr.TryGet(out Vignette vi)) vi.intensity.Override(0.16f);
            }

            var t = new GameObject("MapTheme").AddComponent<MapTheme>();
            t._water = m.waterDay;
            t.MakePetals(m.petal);
        }

        void MakePetals(Material mat)
        {
            if (mat == null) return;
            var go = new GameObject("Petals");
            _petals = go.transform;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = 5f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.15f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.maxParticles = 900;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 150f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(46f, 9f, 110f);
            var v = ps.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-1.8f, 0.4f);
            v.y = new ParticleSystem.MinMaxCurve(-1.6f, -0.6f);
            v.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
        }

        void Update()
        {
            var p = PlayerCarController.I;
            if (p == null) return;
            if (_petals != null)
            {
                var pos = new Vector3(p.X, 6.5f, p.Z + 45f + p.SpeedMs * 0.8f);
                _petals.position = RingTrack.Active != null ? RingTrack.Active.ToWorld(pos) : pos;
            }
            if (_water != null)
            {
                float t = Time.time * 0.012f;
                _water.SetTextureOffset("_BaseMap", new Vector2(t, t * 0.7f));
            }
        }
    }
}
