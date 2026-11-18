// the alien's captured ultrasound dots. each dot is a frozen snapshot of a spot the scan line hit:
// it appears the moment the line reaches it and stays where it was, even if what it hit has moved on.
// drawn by AlienUltrasound.cs on top of the Ultrasound full screen effect, only for the alien's camera.
// lives in Resources so it ships in builds (nothing references it from a scene)
Shader "Hidden/AlienScanDots"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Dots"
            ZWrite Off
            ZTest Always // occlusion is done by hand against the depth texture, see Frag
            Cull Off
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // keep in sync with the Dot struct in AlienUltrasound.cs
            struct Dot
            {
                float4 positionAndRevealTime; // xyz = world position, w = when the scan line reached it
                float4 info;                  // x = character (0/1), y = facing (0-1), z = distance from the alien
            };
            StructuredBuffer<Dot> _Dots;

            float _ScanNow;
            float _DotLife;
            float _DotPixels;
            float _DotBrightness;
            float _DotDistanceDim;
            half4 _DotTint;
            half4 _DotCharacterColor;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                half3 color : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
            };

            static const float2 Corners[6] =
            {
                float2(-1, -1), float2(1, -1), float2(1, 1),
                float2(-1, -1), float2(1, 1), float2(-1, 1)
            };

            Varyings Vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                Varyings o = (Varyings)0;
                Dot d = _Dots[instanceID];

                float age = _ScanNow - d.positionAndRevealTime.w;
                if (age < 0.0 || age > _DotLife)
                {
                    // not revealed yet / long gone: collapse to nothing
                    o.positionCS = float4(-2, -2, -2, 1);
                    return o;
                }

                float3 world = d.positionAndRevealTime.xyz;
                float isCharacter = d.info.x;
                float2 corner = Corners[vertexID];

                // a fixed size on screen, so far dots don't vanish and near ones don't become blobs
                float4 positionCS = TransformWorldToHClip(world);
                float pixels = _DotPixels * lerp(1.0, 1.6, isCharacter);
                positionCS.xy += corner * pixels * 2.0 / _ScreenParams.xy * positionCS.w;

                o.positionCS = positionCS;
                o.corner = corner;
                o.eyeDepth = -TransformWorldToView(world).z;

                float fade = 1.0 - age / max(_DotLife, 0.01);
                fade *= fade;
                float flash = 1.0 + 2.0 * exp(-age * 8.0); // bright pop right when the line hits it
                float dim = 1.0 / (1.0 + d.info.z * _DotDistanceDim);
                float facing = lerp(0.35, 1.0, d.info.y);
                half3 color = lerp(_DotTint.rgb * facing, _DotCharacterColor.rgb * 1.5, isCharacter);
                o.color = color * fade * flash * dim * _DotBrightness;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float r = dot(input.corner, input.corner);
                if (r > 1.0) discard; // round dots

                // hidden behind something that's there NOW (a wall you've since walked behind).
                // a little slack so dots sitting on a surface don't flicker against it
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                if (input.eyeDepth > sceneEye + 0.25 + sceneEye * 0.03) discard;

                return half4(input.color * (1.0 - r * 0.6), 1.0);
            }
            ENDHLSL
        }
    }
}
