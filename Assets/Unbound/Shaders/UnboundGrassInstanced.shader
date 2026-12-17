Shader "Unbound/GrassInstanced"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.18, 0.36, 0.14, 1)
        _TipColor ("Tip Color", Color) = (0.42, 0.68, 0.24, 1)
        _WindSpeed ("Wind Speed", Float) = 1.8
        _WindStrength ("Wind Strength", Float) = 0.22
        _BendStrength ("Interactor Bend Strength", Float) = 0.85
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ UNBOUND_INDIRECT_INSTANCING

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                uint   instanceID : SV_InstanceID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float2 uv          : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TipColor;
                float _WindSpeed;
                float _WindStrength;
                float _BendStrength;
            CBUFFER_END

            #if defined(UNBOUND_INDIRECT_INSTANCING)
                StructuredBuffer<float4> _UnboundGrassInstances;
            #endif

            int _UnboundGrassInteractorCount;
            float4 _UnboundGrassInteractors[16];
            float4 _UnboundVegFlashlightOrigin; // xyz: pos, w: range
            float4 _UnboundVegFlashlightDir;    // xyz: dir, w: strength

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                #if defined(UNBOUND_INDIRECT_INSTANCING)
                    float4 inst = _UnboundGrassInstances[input.instanceID];
                    float angle = frac(sin(dot(inst.xz, float2(12.9898, 78.233))) * 43758.5453) * 6.283185;
                    float ca = cos(angle);
                    float sa = sin(angle);
                    float3 localPos = input.positionOS.xyz * inst.w;
                    float3 rotPos = float3(localPos.x * ca - localPos.z * sa, localPos.y, localPos.x * sa + localPos.z * ca);
                    float3 posWS = inst.xyz + rotPos;
                #else
                    float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                #endif
                float tipMask = saturate(input.uv.y);

                // Procedural wind sway
                float phase = _Time.y * _WindSpeed + posWS.x * 0.35 + posWS.z * 0.27;
                posWS.x += sin(phase) * _WindStrength * tipMask;
                posWS.z += cos(phase * 0.85) * _WindStrength * 0.6 * tipMask;

                // GrassInteractor real-time bending
                int count = min(_UnboundGrassInteractorCount, 16);
                for (int i = 0; i < count; i++)
                {
                    float4 interactor = _UnboundGrassInteractors[i];
                    float3 diff = posWS - interactor.xyz;
                    float dist = length(diff);
                    float radius = max(interactor.w, 0.01);
                    if (dist < radius)
                    {
                        float push = (1.0 - dist / radius) * _BendStrength * tipMask;
                        float2 dirXZ = normalize(diff.xz + float2(0.0001, 0.0001));
                        posWS.xz += dirXZ * push;
                        posWS.y -= push * 0.45;
                    }
                }

                // VegetationFlashlight clearing
                if (_UnboundVegFlashlightDir.w > 0.01)
                {
                    float3 toBlade = posWS - _UnboundVegFlashlightOrigin.xyz;
                    float d = length(toBlade);
                    float range = max(_UnboundVegFlashlightOrigin.w, 0.01);
                    float cone = saturate(dot(normalize(toBlade + 0.0001), _UnboundVegFlashlightDir.xyz));
                    float clearMask = (1.0 - saturate(d / range)) * smoothstep(0.65, 0.92, cone) * _UnboundVegFlashlightDir.w;
                    posWS.y -= clearMask * 0.8 * tipMask;
                }

                output.positionHCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                Light mainLight = GetMainLight();
                half ndl = saturate(dot(normalize(input.normalWS), mainLight.direction)) * 0.65 + 0.35;
                half3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, saturate(input.uv.y));
                return half4(albedo * mainLight.color * ndl, 1.0);
            }
            ENDHLSL
        }
    }
}
