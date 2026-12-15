using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NeonRush
{
    /// <summary>
    /// Зеркала: маленькая камера смотрит назад и рисует картинку для салонного и боковых зеркал.
    /// 30 кадров в секунду, без теней и эффектов. Клавиша Z выключает (для слабых ПК).
    /// </summary>
    public class RearView : MonoBehaviour
    {
        Camera _cam;
        RenderTexture _rt;
        Material _live, _dead;
        float _wait;
        bool _shownOn = true;
        readonly List<Renderer> _glass = new List<Renderer>();

        public static RearView Create(Transform car, CarSize size)
        {
            var go = new GameObject("RearCamera");
            go.transform.SetParent(car, false);
            go.transform.localPosition = new Vector3(0f, Mathf.Clamp(size.height * 0.85f, 1.05f, 2.4f), -size.length / 2f - 0.1f);
            go.transform.localRotation = Quaternion.Euler(2.5f, 180f, 0f);
            var r = go.AddComponent<RearView>();
            r._rt = new RenderTexture(512, 192, 16) { name = "Mirror", antiAliasing = 2, useMipMap = false };
            var c = r._cam = go.AddComponent<Camera>();
            c.targetTexture = r._rt;
            c.fieldOfView = 21f;
            c.aspect = 512f / 192f;
            c.nearClipPlane = 0.2f;
            c.farClipPlane = 220f;
            c.allowHDR = false;
            c.depth = -5;
            c.enabled = false;
            var d = c.GetUniversalAdditionalCameraData();
            d.renderShadows = false;
            d.renderPostProcessing = false;
            d.antialiasing = AntialiasingMode.None;
            d.requiresColorOption = CameraOverrideOption.Off;
            d.requiresDepthOption = CameraOverrideOption.Off;
            var m = NeonMaterials.I;
            r._live = new Material(m.mirror);
            r._live.SetTexture("_BaseMap", r._rt);
            r._live.SetColor("_BaseColor", Modes.Day ? new Color(0.86f, 0.9f, 0.95f) : new Color(1.15f, 1.15f, 1.25f));
            r._dead = new Material(m.mirror);
            r._dead.SetColor("_BaseColor", Modes.Day ? new Color(0.42f, 0.5f, 0.58f) : new Color(0.06f, 0.06f, 0.09f));
            return r;
        }

        /// <summary>Стекло зеркала. from..to — какая часть картинки слева направо; она отражена, как в настоящем зеркале.</summary>
        public void Glass(Transform parent, Vector3 pos, Quaternion rot, float w, float h, float from, float to)
        {
            var mesh = CockpitMesh.Quad(w, h, Rect.MinMaxRect(1f - from, 0f, 1f - to, 1f));
            var go = Geo.Part(parent, "MirrorGlass", mesh, _live, pos, rot, Vector3.one, false);
            _glass.Add(go.GetComponent<Renderer>());
        }

        public void Tick(bool inside)
        {
            bool on = !SaveSystem.Data.mirrorsOff;
            if (inside && GameInput.MirrorsPressed)
            {
                SaveSystem.Data.mirrorsOff = on;
                SaveSystem.Save();
                on = !on;
            }
            if (on != _shownOn)
            {
                _shownOn = on;
                foreach (var g in _glass) g.sharedMaterial = on ? _live : _dead;
            }
            _wait -= Time.unscaledDeltaTime;
            bool draw = inside && on && _wait <= 0f;
            if (draw) _wait = Mathf.Max(_wait + 1f / 30f, 0f);
            _cam.enabled = draw;
        }

        void OnDestroy()
        {
            _cam.targetTexture = null;
            _rt.Release();
            Destroy(_rt);
            Destroy(_live);
            Destroy(_dead);
        }
    }
}
