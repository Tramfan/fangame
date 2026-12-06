Shader "Fangame/VFX_SDF_Additive"
{
    Properties
    {
        [PerRendererData] _MainTex ("Particle Texture", 2D) = "white" {}
        [KeywordEnum(Sparkle, Needle, Ring)] _Shape ("Shape", Float) = 0

        [Header(Geometry)]
        _Radius ("Outer Radius / Size (0..0.5)", Range(0.05, 0.5)) = 0.46
        _Thickness ("Width / Ring Thick / Waist", Range(0.02, 0.95)) = 0.22
        _Length ("Half Length (Needle)", Range(0.05, 0.48)) = 0.40
        _Rays ("Sparkle Rays (3..12)", Range(3, 12)) = 4

        [Header(Core and Glow)]
        _EdgeSoftness ("Edge Anti-Aliasing", Range(0.002, 0.2)) = 0.025
        _CoreSize ("White Core Size", Range(0.0, 1.0)) = 0.65
        _CoreSoftness ("Core Gradient Softness", Range(0.01, 1.0)) = 0.30
        _CoreBrightness ("Core Brightness (HDR)", Range(1.0, 4.0)) = 2.2
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    struct appdata
    {
        float4 vertex : POSITION;
        float4 color : COLOR;
        float2 uv : TEXCOORD0;
    };

    struct v2f
    {
        float4 pos : SV_POSITION;
        fixed4 color : COLOR;
        float2 uv : TEXCOORD0;
    };

    float _Shape;
    float _Radius;
    float _Thickness;
    float _Length;
    float _Rays;
    float _EdgeSoftness;
    float _CoreSize;
    float _CoreSoftness;
    float _CoreBrightness;

    v2f vert(appdata v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.color = v.color;
        o.uv = v.uv;
        return o;
    }

    float EvaluateSdf(float2 p, out float maxDepth)
    {
        // 0: Sparkle (4-лучевая вогнутая искра)
        if (_Shape < 0.5)
        {
            float rays = max(3.0, round(_Rays));
            float halfSector = 3.14159265 / rays;
            float sector = 2.0 * halfSector;

            float theta = atan2(p.y, p.x);
            float folded = abs(theta - sector * floor((theta + halfSector) / sector));
            float2 q = length(p) * float2(cos(folded), sin(folded));

            float R = _Radius;
            float cosB = cos(halfSector);
            float sinB = sin(halfSector);

            float rIn = R * clamp(_Thickness, 0.12, cosB * 0.96);
            float c = (R * R - rIn * rIn) / max(0.0001, 2.0 * (R * cosB - rIn));
            float rc = c - rIn;

            float2 C = float2(c * cosB, c * sinB);
            float2 A = float2(R, 0.0);
            float2 vA = A - C;
            float2 outTangent = float2(-vA.y, vA.x);

            maxDepth = rIn;
            if (dot(q - A, outTangent) > 0.0)
            {
                return length(q - A);
            }
            return rc - length(q - C);
        }

        // 1: Needle (вытянутый росчерк вдоль +X)
        if (_Shape < 1.5)
        {
            float2 b = float2(max(0.02, _Length), max(0.01, _Thickness));
            float2 q = abs(p);
            float h = clamp((-2.0 * dot(q, b) + dot(b, b)) / dot(b, b), -1.0, 1.0);
            maxDepth = b.y * 0.65;
            return length(q - 0.5 * b * float2(1.0 - h, 1.0 + h))
                * sign(q.x * b.y + q.y * b.x - b.x * b.y);
        }

        // 2: Ring (волна вспышки / импульс)
        maxDepth = _Thickness * 0.5;
        return abs(length(p) - _Radius) - maxDepth;
    }

    fixed4 frag(v2f i) : SV_Target
    {
        float2 p = i.uv - 0.5;
        float maxDepth;
        float d = EvaluateSdf(p, maxDepth);

        float aa = max(_EdgeSoftness, fwidth(d));
        float alpha = 1.0 - smoothstep(-aa, aa, d);

        if (alpha <= 0.001)
        {
            discard;
        }

        float normalizedDepth = saturate(-d / max(0.001, maxDepth));
        float coreStart = 1.0 - _CoreSize;
        float coreMask = (_CoreSize <= 0.001)
            ? 0.0
            : smoothstep(coreStart - _CoreSoftness, coreStart + 0.01, normalizedDepth);

        float3 baseRgb = i.color.rgb;
        float3 coreRgb = float3(1.0, 1.0, 1.0) * _CoreBrightness;
        float3 finalRgb = lerp(baseRgb, coreRgb, coreMask);

        return fixed4(finalRgb, alpha * i.color.a);
    }
    ENDCG

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDCG
        }
    }
}