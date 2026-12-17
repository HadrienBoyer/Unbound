Shader "Unbound/VolumetricFog"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "UnboundVolumetricFogPass"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _UnboundFogColor;
            float4 _UnboundSunScatterColor;
            float4 _UnboundFogParams;     // x: density, y: baseHeight, z: heightFalloff, w: startDistance
            float4 _UnboundScatterParams; // x: maxOpacity, y: sunPower, z: sunIntensity

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 sceneColor = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 0.00001;
                #else
                    bool isSky = rawDepth >= 0.99999;
                #endif

                if (isSky)
                {
                    return sceneColor;
                }

                float3 worldPos = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                float3 viewVec = worldPos - _WorldSpaceCameraPos;
                float dist = length(viewVec);
                float3 viewDir = viewVec / max(dist, 0.0001);

                float effectiveDist = max(0.0, dist - _UnboundFogParams.w);
                float heightDelta = max(0.0, worldPos.y - _UnboundFogParams.y);
                float heightFactor = exp(-heightDelta * _UnboundFogParams.z);

                float fogFactor = 1.0 - exp(-effectiveDist * _UnboundFogParams.x * heightFactor);
                fogFactor = min(fogFactor, _UnboundScatterParams.x);

                Light mainLight = GetMainLight();
                float sunDot = saturate(dot(viewDir, mainLight.direction));
                float sunScatter = pow(sunDot, _UnboundScatterParams.y) * _UnboundScatterParams.z;

                half3 fogCol = _UnboundFogColor.rgb + _UnboundSunScatterColor.rgb * sunScatter;
                half3 finalCol = lerp(sceneColor.rgb, fogCol, fogFactor);
                return half4(finalCol, sceneColor.a);
            }
            ENDHLSL
        }
    }
}
