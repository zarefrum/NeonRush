// Огонь нитро. Сетка — «капля» вокруг оси Z: t = 0 у трубы, t = 1 на кончике.
// Края мягкие с любой стороны, язык рвётся бегущим шумом, внутри ядра — светлые «бусины».
Shader "NeonRush/Flame"
{
    Properties
    {
        [HDR] _ColA ("У трубы", Color) = (1,1,1,1)
        [HDR] _ColB ("На кончике", Color) = (0,0.3,1,1)
        _Power ("Сила", Float) = 1
        _Wobble ("Дрожание", Float) = 0.4
        _Erode ("Рваность", Float) = 0.9
        _Beads ("Бусины", Float) = 0
        _BeadCount ("Число бусин", Float) = 5
        _Soft ("Мягкость края", Float) = 1.6
        _Flow ("Скорость потока", Float) = 9
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Back ZWrite Off Blend One One
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _ColA, _ColB;
            float _Power, _Wobble, _Erode, _Beads, _BeadCount, _Soft, _Flow;

            float hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            struct a { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; float3 axis : TEXCOORD2; float3 q : TEXCOORD3; };

            v2f vert(a i)
            {
                v2f o;
                float t = i.uv.y, ang = i.uv.x * 6.2831853;
                float2 dir = float2(cos(ang), sin(ang));
                float seed = unity_ObjectToWorld._m03 * 0.0 + _BeadCount;
                float w = noise(float3(dir * 1.3 + seed, t * 4.0 - _Time.y * _Flow)) * 2.0 - 1.0;
                float3 p = i.vertex.xyz;
                p.xy *= 1.0 + _Wobble * t * w;
                o.pos = UnityObjectToClipPos(float4(p, 1));
                float3 wp = mul(unity_ObjectToWorld, float4(p, 1)).xyz;
                o.n = normalize(mul((float3x3)unity_ObjectToWorld, float3(dir, 0)));
                o.axis = normalize(mul((float3x3)unity_ObjectToWorld, float3(0, 0, 1)));
                o.v = _WorldSpaceCameraPos - wp;
                o.q = float3(dir, t);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float t = i.q.z;
                float3 V = normalize(i.v), ax = normalize(i.axis);
                float3 side = V - ax * dot(V, ax);
                float l = length(side);
                float f = saturate(dot(normalize(i.n), side / max(l, 1e-4)));
                f = lerp(0.75, f, smoothstep(0.03, 0.2, l));
                float edge = pow(f, _Soft);

                float3 np = float3(i.q.xy * 1.7, t * 4.5 - _Time.y * _Flow);
                float n = noise(np) * 0.65 + noise(np * 2.3 + 7.1) * 0.35;
                float body = smoothstep(0.0, 0.5, (1.0 - t) - _Erode * n * (0.15 + t));
                float beads = pow(0.5 + 0.5 * cos(6.2831853 * t * _BeadCount), 4.0) * exp(-2.2 * t) * _Beads;
                float3 col = lerp(_ColA.rgb, _ColB.rgb, saturate(t * 1.35 + (n - 0.5) * 0.5));
                col = col * body * (0.55 + 0.9 * n) + _ColA.rgb * beads * body;
                return float4(col * edge * _Power, 0);
            }
            ENDHLSL
        }
    }
}
