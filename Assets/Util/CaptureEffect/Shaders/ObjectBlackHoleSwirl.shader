// ============================================================================
// ObjectBlackHoleSwirl.shader
// - 3D 오브젝트 또는 UI Canvas 요소를 투명 배경으로 캡처한 RenderTexture를 받아,
//   지정된 블랙홀 중심(_Center)으로 회전하며 길게 늘어나 빨려 들어가는 연출 쉐이더.
// ============================================================================
Shader "Util/ObjectBlackHoleSwirl"
{
    Properties
    {
        [PerRendererData] _MainTex ("Captured Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _Progress ("Progress (0~1)", Range(0, 1)) = 0
        _Center ("Black Hole Viewport UV (XY)", Vector) = (0.5, 0.5, 0, 0)
        _Aspect ("Screen Aspect (W/H)", Float) = 1.777778

        _SwirlStrength ("Swirl Strength (Radians)", Float) = 10.0
        _SwirlFalloff ("Swirl Radial Falloff", Float) = 2.6
        _SwirlPower ("Swirl Acceleration Power", Float) = 1.6

        _PullMaxRadius ("Pull Max Radius", Float) = 1.35
        _PullPower ("Pull Acceleration Power", Float) = 1.9
        _ShrinkStrength ("Scale Shrink Strength", Float) = 2.2
        _StretchExponent ("Radial Stretch Exponent", Range(1.0, 3.5)) = 1.95

        _HorizonRadius ("Event Horizon Fade Radius", Range(0, 0.25)) = 0.055
        _HorizonTint ("Horizon Edge Tint", Color) = (0.55, 0.25, 1.0, 1.0)
        _HorizonTintStrength ("Horizon Tint Strength", Range(0, 2)) = 0.45
        _RecoverAlphaFromColor ("Recover Alpha From RGB", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color;
            float _Progress; float4 _Center; float _Aspect;
            float _SwirlStrength; float _SwirlFalloff; float _SwirlPower;
            float _PullMaxRadius; float _PullPower; float _ShrinkStrength; float _StretchExponent;
            float _HorizonRadius; fixed4 _HorizonTint; float _HorizonTintStrength; float _RecoverAlphaFromColor;

            fixed4 SampleCaptured(float2 uv, fixed4 tint)
            {
                fixed4 c = tex2D(_MainTex, uv) * tint;
                float lum = max(c.r, max(c.g, c.b));
                c.a = max(c.a, smoothstep(0.003, 0.015, lum) * _RecoverAlphaFromColor);
                return c;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float p = saturate(_Progress);
                if (p <= 0.0001) return SampleCaptured(i.uv, i.color);

                float aspect = max(_Aspect, 0.0001);
                float2 delta = i.uv - _Center.xy;
                delta.x *= aspect;

                float dist = length(delta);
                float angle = atan2(delta.y, delta.x);

                float pullCurve = pow(p, _PullPower);
                float stretchCurve = lerp(1.0, _StretchExponent, sin(p * 3.14159265) * 0.75 + p * 0.25);

                float normDist = dist / max(_PullMaxRadius, 0.001);
                float stretchedDist = pow(max(normDist, 0.0), stretchCurve) * _PullMaxRadius;
                float srcDist = stretchedDist * (1.0 + _ShrinkStrength * pullCurve) + _PullMaxRadius * pullCurve;

                float twist = _SwirlStrength * pow(p, _SwirlPower) * (0.25 + 0.75 * exp(-dist * _SwirlFalloff));
                float srcAngle = angle - twist;

                float2 srcDelta = float2(cos(srcAngle), sin(srcAngle)) * srcDist;
                srcDelta.x /= aspect;
                float2 srcUV = _Center.xy + srcDelta;

                float inBounds = step(0.0, srcUV.x) * step(srcUV.x, 1.0) * step(0.0, srcUV.y) * step(srcUV.y, 1.0);
                fixed4 col = SampleCaptured(saturate(srcUV), i.color);
                col.a *= inBounds;

                float activeHorizon = _HorizonRadius * smoothstep(0.0, 0.35, p);
                float horizonMask = smoothstep(activeHorizon * 0.25, activeHorizon * 1.4, dist);
                float rimGlow = (1.0 - smoothstep(activeHorizon, activeHorizon * 3.5, dist)) * p * _HorizonTintStrength;
                col.rgb = lerp(col.rgb, col.rgb + _HorizonTint.rgb * rimGlow, saturate(col.a));
                col.a *= horizonMask * (1.0 - smoothstep(0.92, 1.0, p));
                return col;
            }
            ENDCG
        }
    }
}
