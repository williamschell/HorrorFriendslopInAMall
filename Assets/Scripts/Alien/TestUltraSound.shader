Shader "Custom/Ultrasound"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.95, 0.88, 0.75, 1)

        [Header(Always Visible Around You)]
        _NearRadius ("Radius (meters)", Float) = 4
        _NearBrightness ("Brightness", Range(0, 2)) = 1

        // scans are fired by the alien talking: timing + speed come from AlienUltrasound.cs.
        // this shader only draws the travelling scan line; what it hits is captured as dots (AlienScanDots.shader)
        [Header(Scans)]
        _MaxDistance ("Pulse Reach (meters)", Float) = 50
        _FadeTime ("Fade After Reveal (seconds)", Float) = 1.2
        _ScanBrightness ("Scan Brightness", Range(0, 2)) = 0.8
        _ScanDistanceDim ("Far Stuff Dimmer", Range(0, 0.2)) = 0.03
        _FrontStrength ("Wavefront Brightness", Range(0, 3)) = 1.2
        _PulseWidth ("Wavefront Width (meters)", Float) = 1.5

        [Header(Look)]
        _SceneAmount ("Real Lighting Leak", Range(0, 1)) = 0.3
        _EdgeStrength ("Edge Strength", Float) = 2.5
        _EdgeWidth ("Edge Width (pixels)", Float) = 1.5
        _Grain ("Speckle Amount", Range(0, 1)) = 0.5
        _GrainSize ("Speckle Size (pixels)", Float) = 2
        _FanAmount ("Fan Shape", Range(0, 1)) = 0.6
        _FanAngle ("Fan Half Angle", Range(10, 80)) = 42

        [Header(Characters)]
        _CharacterColor ("Character Color", Color) = (1, 0.45, 0.05, 1)
        _CharacterBoost ("Character Scan Boost", Range(0, 3)) = 1.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "Ultrasound"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            half4 _Tint;
            float _NearRadius, _NearBrightness;
            float _MaxDistance, _FadeTime;
            // set every frame by AlienUltrasound.cs: seconds since the last scan, and how fast its line travels
            float _AlienScanAge, _AlienScanSpeed;
            float _ScanBrightness, _ScanDistanceDim, _FrontStrength, _PulseWidth;
            float _SceneAmount, _EdgeStrength, _EdgeWidth;
            float _Grain, _GrainSize, _FanAmount, _FanAngle;
            half4 _CharacterColor;
            float _CharacterBoost;

            float WorldDistance(float2 uv)
            {
                float rawDepth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawDepth);
                #endif
                float3 worldPos = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                return distance(worldPos, _WorldSpaceCameraPos);
            }


            float EyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            // just the line itself, live. the world it passes over is captured as dots, not lit up here
            float Scan(float age, float dist)
            {
                float speed = max(_AlienScanSpeed, 0.1);
                float since = age - dist / speed;
                if (since < 0.0) return 0.0;

                float front = saturate(1.0 - since * speed / max(_PulseWidth, 0.01)) * _FrontStrength;
                float dim = 1.0 / (1.0 + dist * _ScanDistanceDim);
                return front * dim;
            }

            // AlienScanMarker draws characters in (1, 0, 0.5), see AlienScanHighlight.cs
            float IsCharacterMarker(half3 scene)
            {
                return (scene.r > 0.98 && scene.g < 0.02 && abs(scene.b - 0.5) < 0.02) ? 1.0 : 0.0;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float FanMask(float2 uv)
            {
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 d = float2((uv.x - 0.5) * aspect, 1.2 - uv.y);
                float angle = degrees(abs(atan2(d.x, d.y)));
                float radius = length(d);

                float sides = 1.0 - smoothstep(_FanAngle - 3.0, _FanAngle, angle);
                float top = smoothstep(0.3, 0.38, radius);
                float bottom = 1.0 - smoothstep(1.2, 1.28, radius);
                return sides * top * bottom;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                float dist = WorldDistance(uv);

                half3 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                float character = IsCharacterMarker(scene);

                float ambient = exp(-dist / max(_NearRadius, 0.01)) * _NearBrightness;

                float scan = Scan(_AlienScanAge, dist);
                scan *= 1.0 - smoothstep(_MaxDistance * 0.75, _MaxDistance, dist);
                scan *= lerp(1.0, _CharacterBoost, character);

                float visible = ambient + scan;
                float v = visible;


                // the marker color isn't real lighting, so characters skip the lighting leak
                float lum = lerp(dot(scene, half3(0.299, 0.587, 0.114)), 0.5, character);
                v *= lerp(1.0, saturate(lum * 2.0), _SceneAmount);


                float depth = EyeDepth(uv);
                float2 texel = _EdgeWidth / _ScreenParams.xy;
                float dl = EyeDepth(uv - float2(texel.x, 0));
                float dr = EyeDepth(uv + float2(texel.x, 0));
                float dd = EyeDepth(uv - float2(0, texel.y));
                float du = EyeDepth(uv + float2(0, texel.y));
                float edge = saturate((abs(dl - dr) + abs(du - dd)) / max(depth, 0.01) * _EdgeStrength);
                v += edge * saturate(visible);


                float2 cell = floor(uv * _ScreenParams.xy / max(_GrainSize, 1.0));
                float speckle = Hash(cell + floor(_Time.y * 24.0));
                v *= lerp(1.0, speckle * 2.0, _Grain);

                v *= lerp(1.0, FanMask(uv), _FanAmount);

                half3 tint = lerp(_Tint.rgb, _CharacterColor.rgb, character);
                return half4(tint * saturate(v), 1.0);
            }
            ENDHLSL
        }
    }
}