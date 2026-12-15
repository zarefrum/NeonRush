using System.Collections.Generic;
using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Руки водителя в гоночных перчатках. Держат хваты и едут вместе с рулём, предплечья тянутся от локтей.
    /// При смене передачи палец нажимает подрулевой лепесток.
    /// </summary>
    public class DriverHands : MonoBehaviour
    {
        const float R = 0.168f;         // радиус руля
        const float Rest = 20f, MaxAngle = 27f; // руки чуть выше середины; дальше руль скользит в ладонях, иначе руки закрыли бы приборы

        class Hand
        {
            public float side, flick;
            public Transform root, finger, sleeve;
            public Vector3 wrist, elbow, knuckle;
        }

        readonly Hand[] _hands = new Hand[2];
        int _gear = 1;

        /// <param name="tilt">узел, в котором крутится руль</param>
        /// <param name="elbowFrom">где центр руля относительно глаз</param>
        public static DriverHands Create(Transform tilt, Vector3 elbowFrom, Material glove, Material accent, Material suit)
        {
            var go = new GameObject("DriverHands");
            go.transform.SetParent(tilt, false);
            var d = go.AddComponent<DriverHands>();
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                var elbowEye = new Vector3(s * 0.29f, -0.53f, -0.04f);
                d._hands[i] = d.Build(s, Quaternion.Inverse(tilt.localRotation) * (elbowEye - elbowFrom), glove, accent, suit);
            }
            d.Pose(0f);
            return d;
        }

        Hand Build(float s, Vector3 elbow, Material glove, Material accent, Material suit)
        {
            var h = new Hand { side = s, elbow = elbow };
            h.root = new GameObject(s < 0 ? "LeftHand" : "RightHand").transform;
            h.root.SetParent(transform, false);
            var b = new MeshBatcher();
            var c = new Vector3(s * R, 0f, 0f);
            h.wrist = new Vector3(s * (R + 0.03f), -0.034f, -0.092f);
            var back = new Vector3(s * 0.12f, -0.42f, -0.9f).normalized;

            float[] fr = { 0.0099f, 0.0103f, 0.0099f, 0.0089f };
            for (int i = 0; i < 4; i++)
            {
                float y = 0.033f - i * 0.0212f, ro = 0.0178f + fr[i];
                Vector3 At(float deg, float dy)
                {
                    float a = deg * Mathf.Deg2Rad;
                    return c + new Vector3(s * Mathf.Cos(a) * ro, y + dy, Mathf.Sin(a) * ro);
                }
                // палец обхватывает обод: от костяшки наружу, за обод и к внутренней стороне
                var path = new List<Vector3>();
                var rad = new List<float>();
                float[] deg = { -62f, -35f, -8f, 20f, 48f, 76f, 102f, 126f, 146f, 164f };
                for (int k = 0; k < deg.Length; k++)
                {
                    path.Add(At(deg[k], -0.0006f * k));
                    // лёгкие утолщения на суставах
                    rad.Add(fr[i] * (1f - 0.018f * k) * (k == 0 || k == 3 || k == 6 ? 1.06f : 0.98f));
                }
                var finger = CockpitMesh.Tube(path, rad, 1f, null, 12, 40f);
                if (i == 0)
                {
                    h.knuckle = path[0];
                    h.finger = new GameObject("Index").transform;
                    h.finger.SetParent(h.root, false);
                    h.finger.localPosition = h.knuckle;
                    var fb = new MeshBatcher();
                    fb.AddMesh(finger, -h.knuckle, glove);
                    fb.Build(h.finger);
                }
                else b.AddMesh(finger, Vector3.zero, glove);

                // тыльная сторона ладони
                var w = h.wrist + new Vector3(0f, (1.5f - i) * 0.0095f, 0f);
                var mid = Vector3.Lerp(path[0], w, 0.45f) + new Vector3(s * 0.007f, 0.002f, -0.002f);
                b.AddMesh(CockpitMesh.Tube(new List<Vector3> { path[0], mid, w }, new List<float> { fr[i] * 1.12f, 0.0135f, 0.0155f }, 1f, null, 12, 40f), Vector3.zero, glove);
                // защита костяшек
                b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.012f, 0.015f, 0.019f), 0.005f), path[0] + new Vector3(s * 0.0065f, 0f, -0.0055f), accent);
            }
            // ладонь и основание большого пальца
            b.AddMesh(CockpitMesh.Tube(new List<Vector3> { c + new Vector3(s * 0.006f, 0.002f, -0.036f), h.wrist }, new List<float> { 0.023f, 0.0235f }, 1f, null, 16, 40f), Vector3.zero, glove);
            var thumb = new List<Vector3> { h.wrist + new Vector3(-s * 0.012f, 0.014f, 0.016f), new Vector3(s * (R - 0.002f), 0.026f, -0.048f), new Vector3(s * (R - 0.008f), 0.05f, -0.0285f), new Vector3(s * (R - 0.016f), 0.072f, -0.0235f) };
            var tr = new List<float> { 0.0165f, 0.0142f, 0.0116f, 0.0096f };
            CockpitMesh.Smooth(ref thumb, ref tr, 5);
            b.AddMesh(CockpitMesh.Tube(thumb, tr, 1f, null, 12, 40f), Vector3.zero, glove);
            // манжета с цветной лентой
            b.AddMesh(CockpitMesh.Tube(new List<Vector3> { h.wrist - back * 0.004f, h.wrist + back * 0.03f, h.wrist + back * 0.062f }, new List<float> { 0.0245f, 0.0272f, 0.0288f }, 1f, null, 18, 40f, false), Vector3.zero, glove);
            b.AddMesh(CockpitMesh.Tube(new List<Vector3> { h.wrist + back * 0.02f, h.wrist + back * 0.034f }, new List<float> { 0.0284f, 0.0298f }, 1f, null, 18, 40f, false), Vector3.zero, accent);
            b.Build(h.root);

            // рукав: труба длиной 1, каждый кадр тянется от запястья к локтю
            h.wrist += back * 0.054f; // сустав: рукав начинается шариком и закрывает край манжеты под любым углом
            h.sleeve = new GameObject("Sleeve").transform;
            h.sleeve.SetParent(transform, false);
            var sb = new MeshBatcher();
            sb.AddMesh(CockpitMesh.Tube(new List<Vector3> { Vector3.zero, Vector3.forward * 0.12f, Vector3.forward * 0.5f, Vector3.forward }, new List<float> { 0.0318f, 0.0355f, 0.043f, 0.05f }, 1f, null, 20, 8f), Vector3.zero, suit);
            sb.AddMesh(CockpitMesh.Tube(new List<Vector3> { Vector3.forward * 0.17f, Vector3.forward * 0.21f }, new List<float> { 0.0378f, 0.0388f }, 1f, null, 20, 8f, false), Vector3.zero, accent);
            sb.Build(h.sleeve);
            return h;
        }

        /// <summary>wheelDeg — угол руля в градусах (по часовой — плюс).</summary>
        public void Pose(float wheelDeg)
        {
            float a = MaxAngle * (float)System.Math.Tanh(wheelDeg / MaxAngle);
            foreach (var h in _hands)
            {
                var rot = Quaternion.Euler(0f, 0f, h.side * Rest - a);
                h.root.localRotation = rot;
                h.finger.localRotation = Quaternion.Euler(0f, h.side * -16f * Press(h), 0f);
                var w = rot * h.wrist;
                var to = h.elbow - w;
                h.sleeve.localPosition = w;
                h.sleeve.localRotation = Quaternion.LookRotation(to, Vector3.up);
                h.sleeve.localScale = new Vector3(1f, 1f, to.magnitude);
            }
        }

        static float Press(Hand h) => Mathf.Sin(Mathf.Clamp01(h.flick / 0.15f) * Mathf.PI);

        /// <summary>Нажат ли лепесток: 0..1 (0 — левый, 1 — правый).</summary>
        public float Paddle(int i) => Press(_hands[i]);

        public void Tick(float wheelDeg, int gear, float dt)
        {
            if (gear != _gear)
            {
                _hands[gear > _gear ? 1 : 0].flick = 0.15f; // правый лепесток — выше, левый — ниже
                _gear = gear;
            }
            foreach (var h in _hands) h.flick = Mathf.Max(0f, h.flick - dt);
            Pose(wheelDeg);
        }
    }
}
