// ============================================================================
// ObjectTornadoSweep.shader
// - 3D 오브젝트 또는 UI Canvas 요소를 투명 배경으로 캡처한 RenderTexture를 받아,
//   원래 형태를 유지한 채 중앙 토네이도 축(_VortexCenter.x)을 쳐다보며
//   3D 나선 공전으로 위로 상승(_TopY)하면서 작아져 사라지는 연출 쉐이더.
// ============================================================================
Shader "Util/ObjectTornadoSweep"
{
    Properties
    {
        [PerRendererData] _MainTex ("Captured Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _Progress ("Progress (0~1)", Range(0, 1)) = 0
        _CardOriginUV ("Origin Viewport UV (XY)", Vector) = (0.5, 0.5, 0, 0)
        _VortexCenter ("Tornado Axis Viewport UV (XY)", Vector) = (0.5, 0.5, 0, 0)
        _TopY ("Top Exit Viewport Y", Float) = 1.15
        _Aspect ("Screen Aspect (W/H)", Float) = 1.777778

        _OrbitTurns ("Orbit Turns", Float) = 2.2
        _OrbitPower ("Orbit Acceleration Power", Float) = 1.35
        _MinOrbitRadius ("Min Orbit Radius", Range(0, 0.3)) = 0.10
        _TopOrbitRadius ("Top Funnel Radius", Range(0, 0.35)) = 0.05
        _FunnelPower ("Funnel Narrow Power", Float) = 1.2
        _OrbitVerticalTilt ("3D Ring Vertical Tilt", Range(0, 0.5)) = 0.16

        _RisePower ("Upward Rise Acceleration", Float) = 1.45
        _EndScale ("End Scale At Top", Range(0.01, 1.0)) = 0.08
        _ShrinkPower ("Shrink Curve Power", Float) = 1.25

        _BankAngle ("Spiral Bank Tilt (Degrees)", Range(-60, 60)) = 18.0
        _DepthPerspective ("Front/Back Depth Scale", Range(0, 0.45)) = 0.22
        _PerspectiveSkew ("Center-Facing 3D Perspective", Range(0, 1.0)) = 0.45
        _BackDimStrength ("Back Side Dimming", Range(0, 0.7)) = 0.25

        _VortexTint ("Vortex Rim Tint", Color) = (0.6, 0.9, 1.0, 1.0)
        _VortexTintStrength ("Vortex Tint Strength", Range(0, 1.5)) = 0.25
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
            float _Progress; float4 _CardOriginUV; float4 _VortexCenter; float _TopY; float _Aspect;
            float _OrbitTurns; float _OrbitPower; float _MinOrbitRadius; float _TopOrbitRadius; float _FunnelPower; float _OrbitVerticalTilt;
            float _RisePower; float _EndScale; float _ShrinkPower;
            float _BankAngle; float _DepthPerspective; float _PerspectiveSkew; float _BackDimStrength;
            fixed4 _VortexTint; float _VortexTintStrength; float _RecoverAlphaFromColor;

            fixed4 SampleCaptured(float2 uv, fixed4 tint)
            {
                fixed4 c = tex2D(_MainTex, uv) * tint;
                float lum = max(c.r, max(c.g, c.b));
                c.a = max(c.a, smoothstep(0.003, 0.015, lum) * _RecoverAlphaFromColor);
                return c;
            }

            float2 Rotate2D(float2 v, float rad)
            {
                float s = sin(rad); float c = cos(rad);
                return float2(v.x * c - v.y * s, v.x * s + v.y * c);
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
                float2 originUV = _CardOriginUV.xy;
                float axisX = _VortexCenter.x;

                float dx0 = originUV.x - axisX;
                float absR0 = abs(dx0);
                float startPhase = (dx0 >= 0.0) ? 0.0 : 3.14159265;

                float engage = smoothstep(0.0, 0.22, p);
                float baseRadius = max(absR0, lerp(absR0, _MinOrbitRadius, engage));
                float currentRadius = lerp(baseRadius, _TopOrbitRadius, pow(p, _FunnelPower));

                float orbitDelta = _OrbitTurns * 6.2831853 * pow(p, _OrbitPower);
                float theta = startPhase + orbitDelta;
                float cosT = cos(theta);
                float sinT = sin(theta);

                float currentX = axisX + cosT * currentRadius;
                float currentY = lerp(originUV.y, _TopY, pow(p, _RisePower)) + sinT * currentRadius * _OrbitVerticalTilt * engage;
                float2 currentPos = float2(currentX, currentY);

                float totalScale = max(lerp(1.0, _EndScale, pow(p, _ShrinkPower)) * (1.0 - sinT * _DepthPerspective * engage), 0.005);

                float cosYaw = cos(orbitDelta);
                float sinYaw = sin(orbitDelta);
                float edgeVisibility = smoothstep(0.03, 0.12, abs(cosYaw));
                if (edgeVisibility <= 0.001) return fixed4(0, 0, 0, 0);

                float bankRad = radians(_BankAngle) * cosT * engage;

                float2 local = i.uv - currentPos;
                local.x *= aspect;
                local /= totalScale;
                local = Rotate2D(local, -bankRad);

                float safeCosYaw = (cosYaw >= 0.0) ? max(cosYaw, 0.03) : min(cosYaw, -0.03);
                local.x /= safeCosYaw;
                float persp = 1.0 + local.x * sinYaw * _PerspectiveSkew * engage;
                if (persp <= 0.05) return fixed4(0, 0, 0, 0);
                local.y *= persp;

                local.x /= aspect;
                float2 srcUV = originUV + local;

                float inBounds = step(0.0, srcUV.x) * step(srcUV.x, 1.0) * step(0.0, srcUV.y) * step(srcUV.y, 1.0);
                fixed4 col = SampleCaptured(saturate(srcUV), i.color);
                col.a *= inBounds * edgeVisibility;

                col.rgb *= (1.0 - saturate(sinT) * engage * _BackDimStrength);
                col.rgb = lerp(col.rgb, col.rgb + _VortexTint.rgb * _VortexTintStrength, p * saturate(col.a));
                col.a *= (1.0 - smoothstep(0.84, 1.0, p));
                return col;
            }
            ENDCG
        }
    }
}
