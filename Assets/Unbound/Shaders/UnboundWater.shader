Shader "Unbound/Water"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.14, 0.56, 0.62, 0.78)
        _DeepColor ("Deep Color", Color) = (0.04, 0.16, 0.28, 0.96)
        _FoamColor ("Shoreline Foam Color", Color) = (0.90, 0.96, 0.98, 1.0)
        _DepthFade ("Depth Absorption Distance", Float) = 10.0
        _FoamDistance ("Shoreline Foam Distance", Float) = 1.6
        _WaveSpeed ("Wave Speed", Float) = 0.85
        _WaveAmplitude ("Wave Amplitude", Float) = 0.22
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 4.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "UnboundWaterForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float4 screenPos   : TEXCOORD1;
                float  fogFactor   : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _DepthFade;
                float _FoamDistance;
                float _WaveSpeed;
                float _WaveAmplitude;
                float _FresnelPower;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                float wave = sin(posWS.x * 0.18 + t) * cos(posWS.z * 0.15 - t * 0.8) * _WaveAmplitude;
                posWS.y += wave;

                o.positionWS = posWS;
                o.positionHCS = TransformWorldToHClip(posWS);
                o.screenPos = ComputeScreenPos(o.positionHCS);
                o.fogFactor = ComputeFogFactor(o.positionHCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 screenUV = i.screenPos.xy / max(i.screenPos.w, 0.0001);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float surfaceEyeDepth = i.screenPos.w;
                float waterDepth = max(0.0, sceneEyeDepth - surfaceEyeDepth);

                float depthT = saturate(1.0 - exp(-waterDepth / max(_DepthFade, 0.01)));
                half4 waterCol = lerp(_ShallowColor, _DeepColor, depthT);

                // Animated procedural surface normal ripples
                float t = _Time.y * _WaveSpeed;
                float nx = cos(i.positionWS.x * 0.45 + t * 1.4) * 0.08 + sin(i.positionWS.z * 0.72 - t) * 0.05;
                float nz = sin(i.positionWS.z * 0.48 - t * 1.2) * 0.08 + cos(i.positionWS.x * 0.65 + t) * 0.05;
                float3 normalWS = normalize(float3(nx, 1.0, nz));

                float3 viewDir = normalize(_WorldSpaceCameraPos - i.positionWS);
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDir)), _FresnelPower);

                Light mainLight = GetMainLight();
                float3 halfVec = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(normalWS, halfVec)), 96.0) * 0.85;

                // Depth-based shoreline foam
                float foamWave = sin(waterDepth * 6.0 - t * 3.0) * 0.25 + 0.75;
                float foamMask = (1.0 - saturate(waterDepth / max(_FoamDistance, 0.01))) * foamWave;

                half3 col = waterCol.rgb + mainLight.color * (spec + fresnel * 0.28);
                col = lerp(col, _FoamColor.rgb, saturate(foamMask));
                col = MixFog(col, i.fogFactor);

                half alpha = saturate(lerp(waterCol.a, 1.0, foamMask * 0.8 + fresnel * 0.35));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
