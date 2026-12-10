// ============================================================================
// ObjectBombShatter.shader
// - 3D 오브젝트 또는 UI Canvas 요소를 투명 배경으로 캡처한 RenderTexture를 받아,
//   폭탄 중심점(_BombCenter)에서 폭발하며 불규칙한 Voronoi 조각으로 산산조각 나
//   방사형으로 회전·텀블링하며 날아가는 연출 쉐이더.
// ============================================================================
Shader "Util/ObjectBombShatter"
{
    Properties
    {
        [PerRendererData] _MainTex ("Captured Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _Progress ("Progress (0~1)", Range(0, 1)) = 0
        _BombCenter ("Bomb Center Viewport UV (XY)", Vector) = (0.5, 0.5, 0, 0)
        _Aspect ("Screen Aspect (W/H)", Float) = 1.777778
        _RandomSeed ("Random Seed", Float) = 0.0

        _ShardDensity ("Shard Density", Range(3, 30)) = 12.0
        _ShardIrregularity ("Shard Irregularity", Range(0, 1)) = 0.85

        _BlastPush ("Radial Blast Push", Float) = 0.42
        _RadialSpread ("Radial Spread Multiplier", Float) = 1.35
        _BlastPower ("Blast Ease-Out Power", Range(0.5, 4.0)) = 2.1
        _CenterBoost ("Center Proximity Boost", Range(0, 1.0)) = 0.30
        _ShockwaveDelay ("Shockwave Distance Delay", Range(0, 0.8)) = 0.22
        _ScatterJitter ("Per-Shard Scatter Jitter", Range(0, 1.0)) = 0.65
        _Gravity ("Gravity Pull", Float) = 0.45

        _SpinStrength ("2D Spin Turns", Float) = 1.4
        _TumbleStrength ("3D Tumble Turns", Float) = 1.1
        _TumbleDimStrength ("3D Tumble Back Dimming", Range(0, 0.8)) = 0.30
        _PopScale ("Initial Explosion Pop Scale", Range(0, 0.6)) = 0.16
        _EndScale ("End Shard Scale", Range(0.05, 1.2)) = 0.45
        _ShrinkPower ("Shrink Curve Power", Float) = 1.3
        _FadeStart ("Fade Out Start Progress", Range(0.2, 0.98)) = 0.62

        _CrackColor ("Crack Glow Color", Color) = (1.0, 0.65, 0.2, 1.0)
        _CrackWidth ("Crack Edge Width", Range(0, 0.25)) = 0.07
        _CrackGlow ("Crack Glow Intensity", Range(0, 3.0)) = 1.25
        _ExplosionTint ("Explosion Flash Tint", Color) = (1.0, 0.45, 0.12, 1.0)
        _ExplosionTintStrength ("Explosion Tint Strength", Range(0, 2.0)) = 0.45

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
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color;
            float _Progress; float4 _BombCenter; float _Aspect; float _RandomSeed;

            float _ShardDensity; float _ShardIrregularity;
            float _BlastPush; float _RadialSpread; float _BlastPower;
            float _CenterBoost; float _ShockwaveDelay; float _ScatterJitter; float _Gravity;

            float _SpinStrength; float _TumbleStrength; float _TumbleDimStrength;
            float _PopScale; float _EndScale; float _ShrinkPower; float _FadeStart;

            fixed4 _CrackColor; float _CrackWidth; float _CrackGlow;
            fixed4 _ExplosionTint; float _ExplosionTintStrength;
            float _RecoverAlphaFromColor;

            fixed4 SampleCapturedLod(float2 uv, fixed4 tint)
            {
                fixed4 c = tex2Dlod(_MainTex, float4(uv, 0, 0)) * tint;
                float lum = max(c.r, max(c.g, c.b));
                c.a = max(c.a, smoothstep(0.003, 0.015, lum) * _RecoverAlphaFromColor);
                return c;
            }

            float2 Rotate2D(float2 v, float rad)
            {
                float s = sin(rad); float c = cos(rad);
                return float2(v.x * c - v.y * s, v.x * s + v.y * c);
            }

            float2 Hash22(float2 p, float seed)
            {
                float3 p3 = frac(float3(p.xyx + seed) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float3 Hash32(float2 p, float seed)
            {
                float3 p3 = frac(float3(p.xyx + seed) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yxz + 33.33);
                return frac((p3.xxy + p3.yzz) * p3.zyx);
            }

            float2 GetCellSeedGrid(float2 cid)
            {
                float2 jitter = 0.08 + 0.84 * Hash22(cid, _RandomSeed);
                return cid + lerp(float2(0.5, 0.5), jitter, _ShardIrregularity);
            }

            float EaseOutBlast(float t)
            {
                return 1.0 - pow(1.0 - saturate(t), max(_BlastPower, 0.1));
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
                if (p <= 0.0001) return SampleCapturedLod(i.uv, i.color);

                float aspect = max(_Aspect, 0.0001);
                float density = max(_ShardDensity, 1.0);
                float invDensity = 1.0 / density;

                // 폭탄 중심을 원점(0, 0)으로 둔 종횡비 보정 좌표
                float2 P = float2((i.uv.x - _BombCenter.x) * aspect, i.uv.y - _BombCenter.y);

                // 기본 방사형 폭발 + 중력 + 충격파 지연의 근사 역변환으로 후보 원본 위치 추정
                float d0Est = length(P);
                float lpEst = p;
                [unroll]
                for (int it = 0; it < 2; it++)
                {
                    float delayEst = min(max(d0Est, 0.0) * _ShockwaveDelay, 0.35);
                    lpEst = saturate((p - delayEst) / max(1.0 - delayEst, 0.001));
                    float easeEst = EaseOutBlast(lpEst);
                    float2 pNoGrav = P + float2(0.0, _Gravity * lpEst * lpEst);
                    float dNoGrav = length(pNoGrav);
                    float boostEst = 1.0 + _CenterBoost * exp(-max(d0Est, 0.0) * 3.5);
                    d0Est = (dNoGrav - _BlastPush * easeEst * boostEst) / max(1.0 + _RadialSpread * easeEst, 0.001);
                }

                float2 pNoGravFinal = P + float2(0.0, _Gravity * lpEst * lpEst);
                float dNoGravFinal = length(pNoGravFinal);
                float2 dirEst = (dNoGravFinal > 1e-5) ? (pNoGravFinal / dNoGravFinal) : float2(1.0, 0.0);
                float2 approxOrigin = dirEst * max(d0Est, 0.0);
                float2 baseCell = floor(approxOrigin * density);

                fixed4 bestCol = fixed4(0, 0, 0, 0);
                float bestDepth = -1e5;

                // 근사 원본 위치 주변 3x3 Voronoi 조각 후보 탐색
                [unroll]
                for (int oy = -1; oy <= 1; oy++)
                {
                    [unroll]
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        float2 cid = baseCell + float2(ox, oy);
                        float2 seedGrid = GetCellSeedGrid(cid);
                        float2 seedAspect = seedGrid * invDensity;

                        float d0 = length(seedAspect);
                        float delay = min(d0 * _ShockwaveDelay, 0.35);
                        float lp = saturate((p - delay) / max(1.0 - delay, 0.001));
                        float ease = EaseOutBlast(lp);

                        float3 rnd = Hash32(cid, _RandomSeed);
                        float2 fallbackDir = Rotate2D(float2(1.0, 0.0), rnd.x * 6.2831853);
                        float2 blastDir = (d0 > 1e-4) ? (seedAspect / d0) : fallbackDir;

                        float boost = 1.0 + _CenterBoost * exp(-d0 * 3.5);
                        float radialDist = d0 * (1.0 + _RadialSpread * ease) + _BlastPush * ease * boost;
                        float2 shardPos = blastDir * radialDist - float2(0.0, _Gravity * lp * lp);

                        // 3x3 탐색 범위를 벗어나지 않도록 제한된 조각별 산개 지터
                        float2 jitterDir = Rotate2D(float2(1.0, 0.0), rnd.z * 6.2831853);
                        float jitterMag = (0.25 + 0.75 * rnd.y) * 0.42 * _ScatterJitter * invDensity * (1.0 + _RadialSpread * ease) * ease;
                        shardPos += jitterDir * jitterMag;

                        // 조각 크기 (초반 튀어오름 팝 + 점진적 축소)
                        float pop = 1.0 + _PopScale * sin(lp * 3.14159265) * (0.5 + 0.5 * rnd.z);
                        float shardScale = max(lerp(1.0, _EndScale, pow(lp, _ShrinkPower)) * pop, 0.02);

                        // 빠른 바운딩 반경 필터 (조각 최대 반경 ~1.25 셀)
                        float2 local = (P - shardPos) / shardScale;
                        if (dot(local, local) > (1.35 * invDensity) * (1.35 * invDensity))
                            continue;

                        // 2D 스핀 및 3D 텀블링 역변환
                        float spinAngle = (rnd.x * 2.0 - 1.0) * _SpinStrength * lp * 6.2831853;
                        float tumbleAngle = (rnd.y * 2.0 - 1.0) * _TumbleStrength * lp * 6.2831853;
                        float tumbleAxis = rnd.z * 3.14159265;

                        float cosTumble = cos(tumbleAngle);
                        float edgeVis = smoothstep(0.04, 0.14, abs(cosTumble));
                        if (edgeVis <= 0.001) continue;

                        local = Rotate2D(local, -spinAngle);
                        local = Rotate2D(local, -tumbleAxis);
                        float safeCos = (cosTumble >= 0.0) ? max(cosTumble, 0.04) : min(cosTumble, -0.04);
                        local.x /= safeCos;
                        local = Rotate2D(local, tumbleAxis);

                        float2 candAspect = seedAspect + local;
                        float2 candGrid = candAspect * density;

                        // 정확한 Voronoi 셀 소속 판정 및 균열 경계 거리 계산
                        float minEdgeDist = 10.0;
                        bool inside = true;
                        [unroll]
                        for (int ny = -1; ny <= 1; ny++)
                        {
                            [unroll]
                            for (int nx = -1; nx <= 1; nx++)
                            {
                                if (nx == 0 && ny == 0) continue;
                                float2 nid = cid + float2(nx, ny);
                                float2 nSeed = GetCellSeedGrid(nid);
                                float2 toN = nSeed - seedGrid;
                                float lenToN = length(toN);
                                float bisectorDist = dot(0.5 * (seedGrid + nSeed) - candGrid, toN / max(lenToN, 1e-5));
                                if (bisectorDist < 0.0)
                                {
                                    inside = false;
                                }
                                minEdgeDist = min(minEdgeDist, bisectorDist);
                            }
                        }

                        if (!inside) continue;

                        float2 srcUV = float2(candAspect.x / aspect + _BombCenter.x, candAspect.y + _BombCenter.y);
                        float inBounds = step(0.0, srcUV.x) * step(srcUV.x, 1.0) * step(0.0, srcUV.y) * step(srcUV.y, 1.0);
                        if (inBounds <= 0.5) continue;

                        fixed4 col = SampleCapturedLod(saturate(srcUV), i.color);
                        if (col.a <= 0.005) continue;

                        // 겹치는 조각 간 깊이 정렬 (팝 높이 + 고유 시드)
                        float depth = rnd.z + pop * 0.25;
                        if (depth <= bestDepth) continue;

                        // 조각 외곽 안티앨리어싱 (초반 0 부근에서는 틈새 방지)
                        float aaWidth = 0.025 * smoothstep(0.0, 0.06, lp);
                        float shardEdgeAA = (aaWidth > 0.0001) ? smoothstep(0.0, aaWidth, minEdgeDist) : 1.0;

                        // 조각별 자연스러운 페이드 아웃
                        float fadeStart = saturate(_FadeStart - (rnd.x - 0.5) * 0.16);
                        float fadeAlpha = 1.0 - smoothstep(fadeStart, 1.0, lp);

                        // 3D 텀블링 각도에 따른 음영
                        col.rgb *= (1.0 - (1.0 - abs(cosTumble)) * _TumbleDimStrength * smoothstep(0.0, 0.15, lp));

                        // 균열 경계 발광 및 폭발 화염 틴트
                        float crackMask = (1.0 - smoothstep(_CrackWidth * 0.25, max(_CrackWidth, 0.001), minEdgeDist))
                            * smoothstep(0.0, 0.10, lp)
                            * (1.0 - smoothstep(0.55, 0.95, lp));
                        float flash = sin(saturate(lp * 2.4) * 3.14159265) * _ExplosionTintStrength;

                        col.rgb += _CrackColor.rgb * crackMask * _CrackGlow;
                        col.rgb = lerp(col.rgb, col.rgb + _ExplosionTint.rgb * flash, saturate(col.a));
                        col.a *= edgeVis * shardEdgeAA * fadeAlpha;

                        if (col.a > 0.005)
                        {
                            bestDepth = depth;
                            bestCol = col;
                        }
                    }
                }

                return bestCol;
            }
            ENDCG
        }
    }
}
