Shader "Hologram/MapMarker"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (1, 0.6, 0.1, 1)
        _CoreBoost ("Visible Brightness Boost", Range(1, 8)) = 2.5
        _OccludedAlpha ("Occluded Alpha", Range(0, 1)) = 0.85
        _OccludedBoost ("Occluded Brightness Boost", Range(0.5, 8)) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+100" // after the miniature, so its depth is already written
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _CoreBoost;
            float _OccludedAlpha;
            float _OccludedBoost;
        CBUFFER_END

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

        Varyings vert (Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            return output;
        }
        ENDHLSL

        // Marker in front of the miniature: solid
        Pass
        {
            Name "MarkerVisible"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            half4 frag (Varyings input) : SV_Target
            {
                return half4(_BaseColor.rgb * _CoreBoost, 1.0);
            }
            ENDHLSL
        }

        // Marker behind the miniature: solid colour, no dashes, replaces the hologram behind it
        Pass
        {
            Name "MarkerOccluded"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Greater
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            half4 frag (Varyings input) : SV_Target
            {
                return half4(_BaseColor.rgb * _OccludedBoost, _OccludedAlpha);
            }
            ENDHLSL
        }
    }
}