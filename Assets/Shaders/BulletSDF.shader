Shader "Fangame/BulletSDF"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [KeywordEnum(Circle, Ring, Rice, Needle, Star, Arrow, Sparkle)] _Shape ("Shape", Float) = 0

        [Header(Geometry)]
        _Radius ("Outer Radius / Size (0..0.5)", Range(0.05, 0.5)) = 0.45
        _Thickness ("Width / Ring Thick / Waist", Range(0.02, 0.95)) = 0.32
        _Length ("Half Length (Rice/Needle/Arrow)", Range(0.05, 0.48)) = 0.34
        _Notch ("Arrow Tail Notch (0..0.9)", Range(0.0, 0.9)) = 0.45
        _Rays ("Sparkle Rays (3..12)", Range(3, 12)) = 4

        [Header(Core and Glow)]
        _EdgeSoftness ("Edge Anti-Aliasing", Range(0.002, 0.15)) = 0.015
        _CoreSize ("White Core Size", Range(0.0, 1.0)) = 0.62
        _CoreSoftness ("Core Gradient Softness", Range(0.01, 1.0)) = 0.32
        _CoreBrightness ("Core Brightness (HDR)", Range(1.0, 3.0)) = 1.9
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

    sampler2D _MainTex;
    float _Shape;
    float _Radius;
    float _Thickness;
    float _Length;
    float _Notch;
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

    float SdSegment(float2 p, float2 a, float2 b)
    {
        float2 pa = p - a;
        float2 ba = b - a;
        float h = clamp(dot(pa, ba) / max(0.00001, dot(ba, ba)), 0.0, 1.0);
        return length(pa - ba * h);
    }

    float EvaluateSdf(float2 p, out float maxDepth)
    {
        // 0: Circle / Orb / Bubble
        if (_Shape < 0.5)
        {
            maxDepth = _Radius;
            return length(p) - _Radius;
        }

        // 1: Ring
        if (_Shape < 1.5)
        {
            maxDepth = _Thickness * 0.5;
            return abs(length(p) - _Radius) - maxDepth;
        }

        // 2: Rice (заострённое зерно вдоль +X)
        if (_Shape < 2.5)
        {
            float w = clamp(_Thickness, 0.02, _Length * 0.92);
            float l = max(_Length, w + 0.01);
            float r = (l * l + w * w) / (2.0 * w);
            float d = r - w;
            float2 q = abs(p);
            maxDepth = w;

            return ((q.x - l) * d > q.y * l)
                ? length(q - float2(l, 0.0))
                : length(q - float2(0.0, -d)) - r;
        }

        // 3: Needle (острый вытянутый ромб)
        if (_Shape < 3.5)
        {
            float2 b = float2(max(0.02, _Length), max(0.01, _Thickness));
            float2 q = abs(p);
            float h = clamp((-2.0 * dot(q, b) + dot(b, b)) / dot(b, b), -1.0, 1.0);
            maxDepth = b.y * 0.65;
            return length(q - 0.5 * b * float2(1.0 - h, 1.0 + h))
                * sign(q.x * b.y + q.y * b.x - b.x * b.y);
        }

        // 4: Star (классическая 5-конечная звезда)
        if (_Shape < 4.5)
        {
            float2 sp = float2(p.y, p.x);
            float r = _Radius;
            float rf = clamp(_Thickness, 0.2, 0.8);
            const float2 k1 = float2(0.809016994375, -0.587785252292);
            const float2 k2 = float2(-k1.x, k1.y);

            sp.x = abs(sp.x);
            sp -= 2.0 * max(dot(k1, sp), 0.0) * k1;
            sp -= 2.0 * max(dot(k2, sp), 0.0) * k2;
            sp.x = abs(sp.x);
            sp.y -= r;

            float2 ba = rf * float2(-k1.y, k1.x) - float2(0.0, 1.0);
            float h = clamp(dot(sp, ba) / dot(ba, ba), 0.0, r);
            maxDepth = r * rf * 0.7;

            return length(sp - ba * h) * sign(sp.y * ba.x - sp.x * ba.y);
        }

        // 5: Arrow (стрелка-наконечник с вырезом сзади, носом в +X)
        if (_Shape < 5.5)
        {
            float l = max(0.05, _Length);
            float w = max(0.03, _Thickness);
            float tailX = -l * (1.0 - _Notch);

            float2 q = float2(p.x, abs(p.y));
            float2 tip = float2(l, 0.0);
            float2 wing = float2(-l, w);
            float2 notch = float2(tailX, 0.0);

            float dOuter = SdSegment(q, tip, wing);
            float dInner = SdSegment(q, wing, notch);
            float dist = min(dOuter, dInner);

            float outerLine = (q.x - tip.x) * (wing.y - tip.y) - (q.y - tip.y) * (wing.x - tip.x);
            float innerLine = (q.x - notch.x) * (wing.y - notch.y) - (q.y - notch.y) * (wing.x - notch.x);
            bool inside = (outerLine >= 0.0) && (innerLine <= 0.0);

            maxDepth = min(w, (l - tailX) * 0.5) * 0.65;
            return inside ? -dist : dist;
        }

        // 6: Sparkle (многоугольник с вогнутыми сторонами и выбором числа лучей)
        float rays = max(3.0, round(_Rays));
        float halfSector = 3.14159265 / rays;
        float sector = 2.0 * halfSector;

        float theta = atan2(p.y, p.x);
        float folded = abs(theta - sector * floor((theta + halfSector) / sector));
        float2 q = length(p) * float2(cos(folded), sin(folded));

        float R = _Radius;
        float cosB = cos(halfSector);
        float sinB = sin(halfSector);

        // _Thickness задаёт насколько глубоко вогнута талия между лучами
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
            "CanUseSpriteAtlas" = "False"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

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