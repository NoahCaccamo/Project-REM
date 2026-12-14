Shader "Hologram/ClippedMapModel"
{
    Properties
    {
        [HDR] _Color ("Low Color", Color) = (0.1, 0.5, 0.8, 1)
        [HDR] _HighColor ("High Color", Color) = (0.5, 1, 1, 1)
        [HDR] _RimColor ("Rim Color", Color) = (0.8, 1, 1, 1)
        _HeightGradient ("Height For Full High Color (local)", Float) = 0.05
        _SideDarkness ("Side Face Darkness", Range(0, 1)) = 0.85 // 0.55 by default
        _RimPower ("Rim Power", Range(0.5, 8)) = 4.5 // was 2.5 by default
        _BaseAlpha ("Base Alpha", Range(0, 1)) = 0.55
        _ScanDensity ("Scanline Density", Float) = 400
        _ScanSpeed ("Scanline Speed", Float) = 2
        _ScanStrength ("Scanline Strength", Range(0, 1)) = 0.15

        // Set from HologramMapModel at runtime
        [HideInInspector] _MapRadius ("Map Radius", Float) = 0.1
        [HideInInspector] _MapHeightRange ("Map Height Range", Vector) = (0.02, 0.06, 0, 0)
        [HideInInspector] _EdgeFade ("Edge Fade", Range(0, 1)) = 0.2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half4 _HighColor;
            half4 _RimColor;
            float _HeightGradient;
            float _SideDarkness;
            float _RimPower;
            float _BaseAlpha;
            float _ScanDensity;
            float _ScanSpeed;
            float _ScanStrength;
            float4x4 _MapWorldToLocal;
            float _MapRadius;
            float4 _MapHeightRange; // x = below, y = above
            float _EdgeFade;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings vert (Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            return output;
        }

        // Shared clipping so the depth pre-pass and color pass cut identically
        float3 ClipToMap(float3 positionWS)
        {
            float3 p = mul(_MapWorldToLocal, float4(positionWS, 1.0)).xyz;

            clip(_MapRadius - length(p.xz));
            clip(p.y + _MapHeightRange.x);
            clip(_MapHeightRange.y - p.y);
            return p;
        }
        ENDHLSL

        // Pass 1: depth only, so only the front-most surface is colored in pass 2
        Pass
        {
            Name "HologramDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            ColorMask 0
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth

            half4 fragDepth (Varyings input) : SV_Target
            {
                ClipToMap(input.positionWS);
                return 0;
            }
            ENDHLSL
        }

        // Pass 2: colored hologram
        Pass
        {
            Name "HologramMap"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            half4 frag (Varyings input) : SV_Target
            {
                float3 p = ClipToMap(input.positionWS);
                float dist = length(p.xz);

                // Normal and up direction in map space, so shading follows the cube's tilt
                float3 nMap = normalize(mul((float3x3)_MapWorldToLocal, normalize(input.normalWS)));
                float topFactor = saturate(nMap.y);
                float shade = lerp(1.0 - _SideDarkness, 1.0, topFactor);

                // Height gradient: taller = brighter / different color
                float heightT = saturate(p.y / max(0.0001, _HeightGradient));
                half3 baseColor = lerp(_Color.rgb, _HighColor.rgb, heightT) * shade;

                // Rim outline separates overlapping buildings
                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                float rim = pow(1.0 - saturate(dot(normalize(input.normalWS), viewDir)), _RimPower);
                half3 color = baseColor + _RimColor.rgb * rim;

                float fade = saturate((_MapRadius - dist) / max(0.0001, _MapRadius * _EdgeFade));
                float scan = 1.0 - _ScanStrength * (0.5 + 0.5 * sin(p.y * _ScanDensity + _Time.y * _ScanSpeed));

                float alpha = saturate(_BaseAlpha + rim * 0.5) * fade * scan;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}