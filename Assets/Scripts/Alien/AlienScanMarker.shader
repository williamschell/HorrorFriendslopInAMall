// draws characters in a flat marker color right after the normal opaque pass, only for the alien's camera.
// the Ultrasound full screen shader spots this color and swaps it for the orange character highlight.
// used by the "Character Highlight" Render Objects feature on Alien_Renderer
Shader "Hidden/AlienScanMarker"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Marker"
            // same mesh at the same depth, so LEqual only passes where the character is actually visible
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            // GPU Resident Drawer draws through BatchRendererGroup, which needs a DOTS_INSTANCING_ON variant
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            // keep in sync with IsCharacterMarker in TestUltraSound.shader
            half4 Frag(Varyings input) : SV_Target
            {
                // not pure magenta: that is also what Unity draws for missing materials
                return half4(1, 0, 0.5, 1);
            }
            ENDHLSL
        }
    }
}
