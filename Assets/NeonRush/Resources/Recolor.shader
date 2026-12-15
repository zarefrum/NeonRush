// Перекраска кузова на картинке машины: пиксели цвета _Key становятся цветом _To, остальное не трогаем.
Shader "Hidden/NeonRush/Recolor"
{
    Properties { _MainTex ("Tex", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Key, _To;
            float _Neutral;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float4 c = tex2D(_MainTex, i.uv);
                float mc = max(max(c.r, c.g), max(c.b, 1e-4)), mk = max(_Key.r, max(_Key.g, _Key.b));
                float dist = length(c.rgb / mc - _Key.rgb / mk);
                float mask = 1 - smoothstep(0.35, 0.7, dist);
                // белый кузов: берём только светлое, чтобы не красить резину и решётки
                mask *= lerp(smoothstep(0.0004, 0.004, mc), smoothstep(0.12, 0.3, mc), _Neutral);
                float shade = min(mc / mk, 1.25);
                return float4(lerp(c.rgb, _To.rgb * shade, mask), c.a);
            }
            ENDHLSL
        }
    }
}
