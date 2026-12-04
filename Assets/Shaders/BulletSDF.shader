Shader "Fangame/BulletSDF"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [KeywordEnum(Circle, Ring, Capsule, Diamond)] _Shape ("Shape", Float) = 0

        [Header(Geometry)]
        _Radius ("Outer Radius (0..0.5)", Range(0.05, 0.5)) = 0.44
        _Thickness ("Thickness / Width", Range(0.02, 0.5)) = 0.14
        _Length ("Half Length (Capsule/Diamond)", Range(0.0, 0.45)) = 0.26

        [Header(Core and Glow)]
        _EdgeSoftness ("Edge Anti-Aliasing", Range(0.002, 0.15)) = 0.015
        _CoreSize ("White Core Size", Range(0.0, 1.0)) = 0.55
        _CoreSoftness ("Core Gradient Softness", Range(0.01, 1.0)) = 0.30
        _CoreBrightness ("Core Brightness (HDR)", Range(1.0, 3.0)) = 1.15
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

    float EvaluateSdf(float2 p)
    {
        // 0: Circle / Orb / Bubble
        if (_Shape < 0.5)
        {
            return length(p) - _Radius;
        }

        // 1: Ring
        if (_Shape < 1.5)
        {
            return abs(length(p) - _Radius) - (_Thickness * 0.5);
        }

        // 2: Capsule / Rice (ориентирована вдоль +X под AlignToMovement)
        if (_Shape < 2.5)
        {
            float2 q = p;
            q.x -= clamp(q.x, -_Length, _Length);
            return length(q) - _Thickness;
        }

        // 3: Diamond / Needle
        float2 b = float2(max(0.01, _Length + _Thickness), max(0.01, _Thickness));
        float2 q = abs(p);
        float h = clamp((-2.0 * dot(q, b) + dot(b, b)) / dot(b, b), -1.0, 1.0);
        return length(q - 0.5 * b * float2(1.0 - h, 1.0 + h))
            * sign(q.x * b.y + q.y * b.x - b.x * b.y);
    }

    fixed4 frag(v2f i) : SV_Target
    {
        // Переводим UV [0..1] в локальные координаты [-0.5..+0.5]
        float2 p = i.uv - 0.5;
        float d = EvaluateSdf(p);

        // Антиалиасинг по экранной производной — без лесенок на любом разрешении
        float aa = max(_EdgeSoftness, fwidth(d));
        float alpha = 1.0 - smoothstep(-aa, aa, d);

        if (alpha <= 0.001)
        {
            discard;
        }

        // Расчёт внутреннего белого ядра
        float maxDepth = (_Shape < 0.5)
            ? _Radius
            : ((_Shape < 1.5) ? _Thickness * 0.5 : _Thickness);

        float normalizedDepth = saturate(-d / max(0.001, maxDepth));
        float coreStart = 1.0 - _CoreSize;
        float coreMask = (_CoreSize <= 0.001)
            ? 0.0
            : smoothstep(coreStart - _CoreSoftness, coreStart + 0.01, normalizedDepth);

        // i.color автоматически подхватывает цвет пресета, вспышку спавна и подсветку грейза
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

        // Проход для URP 2D Renderer
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDCG
        }

        // Запасной проход для Built-in RP и URP Forward
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDCG
        }
    }
}