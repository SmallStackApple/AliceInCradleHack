Shader "AliceInCradleHack/LiquidGlass"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _GlassBackdrop ("Scene", 2D) = "black" {}
        _GlassBlur ("Soft blur", 2D) = "black" {}
        _GlassHaze ("Wide haze", 2D) = "black" {}
        _GlassTint ("Tint", Color) = (0, 0, 0, 0.5)
        _GlassRect ("Pane rect", Vector) = (0, 0, 0, 0)
        _GlassDrawRect ("Draw rect", Vector) = (0, 0, 0, 0)
        _GlassClip ("Clip rect", Vector) = (0, 0, 0, 0)
        _GlassScreen ("Screen size", Vector) = (1, 1, 0, 0)
        _GlassShape ("Width, height, bevel, frost", Vector) = (0, 0, 20, 2.5)
        _GlassRadius ("Radius", Float) = 12
        _GlassOptics ("Refraction, saturation, brightness", Vector) = (60, 1.5, 1, 0)
        _GlassLight ("Rim, rim width, end shade", Vector) = (0.6, 1.3, 0, 0)
        _GlassEdge ("HairedgeLine, dispersion, rim blur", Vector) = (0, 0, 0, 0)
        _GlassRim ("Tail, focus, added, side edgeLine", Vector) = (0, 0, 0, 0)
        _GlassHazeOptics ("Haze, haze blur, contrast", Vector) = (0, 0, 0, 0)
        _GlassInteraction ("Hover, press, selected, focused", Vector) = (0, 0, 0, 0)
        _GlassGlow ("Glow x, y, strength, reach", Vector) = (0, 0, 0, 0)
        _GlassGlowWash ("Glow background wash", Float) = 0.08
        _GlassOpacity ("Opacity", Float) = 1
        _GlassLayerOpacity ("Layer opacity", Float) = 1
    }

    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        CGINCLUDE
        #include "UnityCG.cginc"

        struct appdata
        {
            float4 vertex : POSITION;
            float2 uv : TEXCOORD0;
            float4 color : COLOR;
        };

        struct v2f
        {
            float4 vertex : SV_POSITION;
            float2 uv : TEXCOORD0;
            float4 color : COLOR0;
        };

        sampler2D _MainTex;
        sampler2D _GlassBackdrop;
        sampler2D _GlassBlur;
        sampler2D _GlassHaze;
        float4 _GlassTint;
        float4 _GlassRect;
        float4 _GlassDrawRect;
        float4 _GlassClip;
        float4 _GlassScreen;
        float4 _GlassShape;
        float _GlassRadius;
        float4 _GlassOptics;
        float4 _GlassLight;
        float4 _GlassEdge;
        float4 _GlassRim;
        float4 _GlassHazeOptics;
        float4 _GlassInteraction;
        float4 _GlassGlow;
        float _GlassGlowWash;
        float _GlassOpacity;
        float _GlassLayerOpacity;

        static const float3 kLuma = float3(0.2126, 0.7152, 0.0722);
        static const float kGoldenAngle = 2.39996322973;
        static const float kFrostReach = 2.07846096908;
        static const float kLine = 0.67;
        static const float kLineCap = 0.298;
        static const float kRimTail = 4.5;

        v2f vert(appdata input)
        {
            v2f output;
            output.vertex = UnityObjectToClipPos(input.vertex);
            output.uv = input.uv;
            output.color = input.color;
            return output;
        }

        float2 topUv(float2 uv)
        {
            return float2(uv.x, 1.0 - uv.y);
        }

        float2 screenPoint(float2 uv)
        {
            return _GlassDrawRect.xy + topUv(uv) * _GlassDrawRect.zw;
        }

        float2 localPoint(float2 uv)
        {
            return screenPoint(uv) - _GlassRect.xy;
        }

        float2 screenUv(float2 position)
        {
            return float2(position.x / _GlassScreen.x, 1.0 - position.y / _GlassScreen.y);
        }

        float2 paneUv(float2 position)
        {
            return screenUv(_GlassRect.xy + position);
        }

        bool clipped(float2 position)
        {
            return position.x < _GlassClip.x || position.y < _GlassClip.y ||
                position.x > _GlassClip.z || position.y > _GlassClip.w;
        }

        float roundedBoxDistance(float2 p, float2 halfSize, float radius)
        {
            float2 q = abs(p) - halfSize + radius;
            return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
        }

        float2 roundedBoxNormal(float2 p, float2 halfSize, float radius)
        {
            float2 q = abs(p) - halfSize + radius;
            float2 n = q.x > 0.0 && q.y > 0.0
                ? normalize(q)
                : (q.x > q.y ? float2(1.0, 0.0) : float2(0.0, 1.0));
            return n * float2(p.x < 0.0 ? -1.0 : 1.0, p.y < 0.0 ? -1.0 : 1.0);
        }

        float4 scene(float2 uv)
        {
            return tex2D(_GlassBackdrop, clamp(uv, 0.001, 0.999));
        }

        #define FROST_DISC(taps) \
            float decay = exp(-falloff / float(taps)); \
            float weight = sqrt(decay); \
            float2 turn = float2(cos(kGoldenAngle), sin(kGoldenAngle)); \
            float2 ray = float2(1.0, 0.0); \
            float4 sum = float4(0.0, 0.0, 0.0, 0.0); \
            float total = 0.0; \
            for (int i = 0; i < taps; i++) { \
                float spread = sqrt((float(i) + 0.5) / float(taps)); \
                sum += tex2Dlod(source, float4(uv + ray * reach * spread / _GlassScreen.xy, 0.0, 0.0)) * weight; \
                total += weight; \
                weight *= decay; \
                ray = float2(ray.x * turn.x - ray.y * turn.y, ray.x * turn.y + ray.y * turn.x); \
            } \
            return sum / total;

        float4 frost16(sampler2D source, float2 uv, float2 reach, float falloff)
        {
            FROST_DISC(16)
        }

        float4 frost32(sampler2D source, float2 uv, float2 reach, float falloff)
        {
            FROST_DISC(32)
        }

        float4 frost64(sampler2D source, float2 uv, float2 reach, float falloff)
        {
            FROST_DISC(64)
        }

        float4 frosted(float2 uv, float frost)
        {
            float4 result = scene(uv);
            if (frost > 0.01)
            {
                float baseSigma = 0.0;
                float4 base = result;
                if (frost >= 8.0)
                {
                    base = tex2D(_GlassHaze, uv);
                    baseSigma = 12.0;
                }
                else if (frost >= 4.0)
                {
                    base = tex2D(_GlassBlur, uv);
                    baseSigma = 4.0;
                }

                float sigma = sqrt(max(frost * frost - baseSigma * baseSigma, 0.0));
                result = base;
                if (sigma > 0.5)
                {
                    float reach = max(sigma - 0.5, 0.0) * kFrostReach;
                    float falloff = 0.5;
                    if (sigma <= 2.0)
                        result = frost16(_GlassBackdrop, uv, reach, falloff);
                    else if (sigma <= 3.5)
                        result = frost32(_GlassBlur, uv, reach, falloff);
                    else if (frost >= 8.0)
                        result = frost64(_GlassHaze, uv, reach, falloff);
                    else
                        result = frost64(_GlassBlur, uv, reach, falloff);
                }
            }
            return result;
        }

        float4 shadowFrag(v2f input) : SV_Target
        {
            float2 screen = screenPoint(input.uv);
            if (clipped(screen)) discard;
            float2 position = screen - _GlassRect.xy;
            float2 centered = position - _GlassShape.xy * 0.5;
            float distance = roundedBoxDistance(centered, _GlassShape.xy * 0.5, _GlassRadius);
            if (distance < 0.0) discard;
            float sigma = 12.0;
            float alpha = exp(-distance * distance / (2.0 * sigma * sigma)) * 0.34 * _GlassOpacity;
            return float4(0.0, 0.0, 0.0, alpha);
        }

        float4 glassFrag(v2f input) : SV_Target
        {
            float2 screen = screenPoint(input.uv);
            if (clipped(screen)) discard;

            float2 position = screen - _GlassRect.xy;
            float2 halfSize = _GlassShape.xy * 0.5;
            float halfMinor = min(halfSize.x, halfSize.y);
            float2 centered = position - halfSize;
            float distance = roundedBoxDistance(centered, halfSize, _GlassRadius);
            float inset = max(-distance, 0.0);
            float2 normal = roundedBoxNormal(centered, halfSize, _GlassRadius);

            float bevel = max(min(_GlassShape.z, halfMinor * 0.5), 0.001);
            float rise = 1.0 - saturate(inset / bevel);
            bool lens = _GlassOptics.x < 0.0;
            float2 shift;
            if (lens)
            {
                shift = normal * -_GlassOptics.x * smoothstep(0.0, bevel, inset) *
                    (1.0 - smoothstep(bevel, halfMinor, inset));
            }
            else
            {
                float depth = min(_GlassOptics.x, halfMinor) * (1.0 - sqrt(max(1.0 - rise * rise, 0.0)));
                shift = -normal * depth;
            }

            float frost = _GlassShape.w + _GlassEdge.z * rise * rise;
            float2 uv = paneUv(position + shift);
            float4 base = frosted(uv, frost);

            if (_GlassEdge.y > 0.0 && inset < 10.0)
            {
                float2 part = normal.yx * 0.5 * _GlassEdge.y *
                    (0.6 + 0.4 * abs(normal.y) * max(1.0 - inset / 7.0, 0.0)) *
                    (1.0 - smoothstep(7.0, 10.0, inset));
                float red = frosted(paneUv(position + shift + part), frost).r;
                float blue = frosted(paneUv(position + shift - part), frost).b;
                base = float4(red, base.g, blue, max(base.a, 1.0));
            }

            if (_GlassHazeOptics.x > 0.0)
            {
                base = lerp(base, frosted(paneUv(position + shift), _GlassHazeOptics.y),
                    _GlassHazeOptics.x);
            }

            float alpha = base.a;
            float3 color = base.rgb / max(alpha, 0.0001);
            color = lerp(dot(color, kLuma).xxx, color, _GlassOptics.y) * _GlassOptics.z;
            color *= 1.0 - _GlassLight.z * abs(normal.x) * exp(-inset / 3.0);

            float2 center = halfSize;
            float3 behind = tex2D(_GlassHaze, paneUv(center)).rgb * 0.2;
            behind += tex2D(_GlassHaze, paneUv(halfSize * float2(0.4, 0.6))).rgb * 0.2;
            behind += tex2D(_GlassHaze, paneUv(halfSize * float2(1.6, 0.6))).rgb * 0.2;
            behind += tex2D(_GlassHaze, paneUv(halfSize * float2(0.4, 1.4))).rgb * 0.2;
            behind += tex2D(_GlassHaze, paneUv(halfSize * float2(1.6, 1.4))).rgb * 0.2;
            float behindLuma = dot(behind, kLuma);
            float clash = saturate((sign(_GlassHazeOptics.z) *
                (dot(_GlassTint.rgb, kLuma) - behindLuma) - 0.3) / 0.5);
            float cover = _GlassTint.a + (1.0 - _GlassTint.a) * clash * abs(_GlassHazeOptics.z);
            float coverage = alpha * (1.0 - cover) + cover;
            float3 glass = color * alpha * (1.0 - cover) + _GlassTint.rgb * cover;

            float within = max(inset - kLine, 0.0);
            float rise2 = normal.y * normal.y;
            float rise4 = rise2 * rise2;
            float rise16 = rise4 * rise4 * rise4 * rise4;
            float facing = lens
                ? smoothstep(0.65, 0.95, abs(normal.y))
                : lerp(rise2, 0.5 * rise2 * abs(normal.y) * (1.0 + rise16), _GlassRim.y);
            float band = saturate(1.0 - within / max(_GlassLight.y, 0.0001));
            float tail = saturate(1.0 - max(inset - kLine, 0.0) / kRimTail);
            float shine = min(_GlassLight.x * facing * lerp(band, tail, _GlassRim.x), 1.0);
            glass += (coverage.xxx - (1.0 - _GlassRim.z) * glass) * shine;

            float edgeLine = saturate((kLine - inset) + 0.5);
            float darken = lerp(_GlassEdge.x, _GlassRim.w,
                abs(normal.x) * abs(normal.x) * abs(normal.x));
            if ((_GlassEdge.x > 0.0 || _GlassRim.w > 0.0) && edgeLine > 0.0)
            {
                float3 under = scene(paneUv(position)).rgb;
                float3 dark = max(under - kLineCap, 0.22 * under);
                glass = lerp(glass, lerp(under, dark, darken), edgeLine);
                coverage = lerp(coverage, 1.0, edgeLine);
            }

            float2 toGlow = position - _GlassGlow.xy;
            float glowReach = max(_GlassGlow.w, 1.0);
            float glow = exp(-dot(toGlow, toGlow) / (glowReach * glowReach));
            glass += _GlassGlow.z * coverage * lerp(glow, 1.0, _GlassGlowWash);
            glass += coverage * _GlassInteraction.x * 0.018;
            glass += coverage * _GlassInteraction.w * 0.025;

            float antialias = max(fwidth(distance), 0.75);
            float shapeAlpha = saturate(0.5 - distance / antialias);
            coverage *= shapeAlpha * _GlassOpacity * _GlassLayerOpacity;
            glass = min(glass, max(coverage, 0.001).xxx);
            return float4(glass, coverage);
        }
        ENDCG

        Pass
        {
            Name "GlassShadow"
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment shadowFrag
            ENDCG
        }

        Pass
        {
            Name "GlassOptics"
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment glassFrag
            ENDCG
        }
    }

    Fallback Off
}
