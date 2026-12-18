// Šis kodas buvo sugeneruotas naudojant Codex. 
// Užklausos emė: nuspalvinti planetos paviršių pagal reljefo aukštį.
// Shader'is skirtas planetos vizualinei išvaizdai pagerinti ir yra tik kosmetinis.
Shader "Kursinis/Planet Atmosphere"
{
    Properties
    {
        _AtmosphereColor ("Atmosphere Color", Color) = (0.35, 0.65, 1, 1)
        _Thickness ("Thickness (fraction of radius)", Range(0.001, 0.25)) = 0.06
        _Intensity ("Intensity", Range(0, 3)) = 0.8
        [HideInInspector] _PlanetRadius ("Planet Radius", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "RenderType" = "Transparent" }
        Cull Front
        ZWrite Off
        ZTest Always
        Blend SrcAlpha One, Zero One

        Pass
        {
            Name "Atmosphere"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex AtmosphereVertex
            #pragma fragment AtmosphereFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _AtmosphereColor;
                float _Thickness;
                float _Intensity;
                float _PlanetRadius;
                float4x4 _PlanetWorldToLocal;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings AtmosphereVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                return output;
            }

            half4 AtmosphereFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_PlanetRadius <= 0 || _Intensity <= 0) return 0;

                float depth = SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS));
                #if UNITY_REVERSED_Z
                    if (depth > 0.0) return 0;
                #else
                    if (depth < 1.0) return 0;
                #endif

                float3 directionWS = normalize(-GetWorldSpaceViewDir(input.positionWS));
                float3 originWS = GetCurrentViewPosition();
                if (!IsPerspectiveProjection())
                    originWS = input.positionWS - directionWS * dot(input.positionWS - originWS, directionWS);
                float3 origin = mul(_PlanetWorldToLocal, float4(originWS, 1)).xyz;
                float3 direction = normalize(mul((float3x3)_PlanetWorldToLocal, directionWS));
                float thickness = _PlanetRadius * clamp(_Thickness, 0.001, 0.25);
                float outerRadius = _PlanetRadius + thickness;

                float alongRay = dot(origin, direction);
                float discriminant = alongRay * alongRay - dot(origin, origin) + outerRadius * outerRadius;
                if (discriminant <= 0) return 0;
                float halfChord = sqrt(discriminant);
                float entry = max(0.0, -alongRay - halfChord);
                float exit = -alongRay + halfChord;
                if (exit <= entry) return 0;

                float closest = clamp(-alongRay, entry, exit);
                float altitude = length(origin + direction * closest) - _PlanetRadius;
                float density = saturate(1.0 - max(altitude, 0.0) / thickness);
                float tangentLength = sqrt(max(outerRadius * outerRadius - _PlanetRadius * _PlanetRadius, 0.0001));
                float path = (exit - entry) / tangentLength;
                float glow = 1.0 - exp2(-max(_Intensity, 0.0) * path * path * density * density);
                return half4(_AtmosphereColor.rgb, saturate(glow));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
