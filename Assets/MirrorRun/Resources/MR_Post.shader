// Mirror Run cinematic post-processing (built-in render pipeline).
// Pass 0: bloom prefilter  1: downsample  2: upsample (additive)  3: final composite
Shader "Hidden/MirrorRun/Post"
{
    Properties { _MainTex ("", 2D) = "white" {} }

    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    float _Threshold, _Knee, _Intensity, _Exposure;
    float _Vignette, _Grain, _Aberration, _Seed, _Saturation, _Contrast, _SeamY, _Blend;
    float4 _TopTint, _BotTint, _Lift;

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

    half3 Box (float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float2(-d, d).xxyy;
        return (tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb +
                tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb) * 0.25;
    }

    half3 Prefilter (half3 c)
    {
        half b = max(c.r, max(c.g, c.b));
        half soft = clamp(b - _Threshold + _Knee, 0, 2 * _Knee);
        soft = soft * soft / (4 * _Knee + 1e-5);
        return c * max(soft, b - _Threshold) / max(b, 1e-5);
    }

    // Filmic curve (ACES fitted): rich highlights instead of flat clipping.
    half3 ACES (half3 x)
    {
        const half a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
        return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
    }

    float Hash (float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass // 0 prefilter
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target { return half4(Prefilter(Box(i.uv, 1)), 1); }
            ENDCG
        }
        Pass // 1 downsample
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target { return half4(Box(i.uv, 1), 1); }
            ENDCG
        }
        Pass // 2 upsample, added onto the larger mip
        {
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target { return half4(Box(i.uv, 0.5), 1); }
            ENDCG
        }
        Pass // 3 composite
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target
            {
                float2 d = i.uv - 0.5;
                // lens fringing, stronger toward the edges
                float2 off = d * dot(d, d) * _Aberration;
                half3 c;
                c.r = tex2D(_MainTex, i.uv - off).r;
                c.g = tex2D(_MainTex, i.uv).g;
                c.b = tex2D(_MainTex, i.uv + off).b;

                c += tex2D(_BloomTex, i.uv).rgb * _Intensity;

                // warm grade above the seam, cold grade below, a soft mix at the seam itself
                float side = smoothstep(_SeamY - 0.04, _SeamY + 0.04, i.uv.y);
                half3 tint = lerp(_BotTint.rgb, _TopTint.rgb, side);
                tint = lerp(tint, half3(1, 1, 1), _Blend);
                c *= tint;

                c = ACES(c * _Exposure);
                c += _Lift.rgb * (1 - c);

                half l = dot(c, half3(0.2126, 0.7152, 0.0722));
                c = lerp(l.xxx, c, _Saturation);
                c = saturate((c - 0.5) * _Contrast + 0.5);

                // vignette
                float v = saturate(1 - dot(d * float2(1.1, 1.0), d * float2(1.1, 1.0)) * _Vignette * 2.2);
                c *= lerp(0.35, 1, v);

                // film grain
                float n = Hash(i.uv * _ScreenParams.xy + _Seed) - 0.5;
                c += n * _Grain * (1.2 - l);

                return half4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
