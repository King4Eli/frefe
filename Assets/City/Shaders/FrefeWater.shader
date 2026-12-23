// Ocean surface: two scrolling normal maps, depth-tinted shallows, shore foam, sky/probe reflection
// with Fresnel, and a sharp sun glint. Needs the camera depth texture for the shallows and foam.
Shader "Frefe/Water"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.12, 0.55, 0.58, 0.55)
        _DeepColor ("Deep Color", Color) = (0.02, 0.14, 0.26, 1)
        _DepthRange ("Depth Range (m)", Float) = 14
        [Normal] _NormalMap ("Ripple Normal Map", 2D) = "bump" {}
        _NormalTiling ("Ripple Tiling", Float) = 0.05
        _NormalStrength ("Ripple Strength", Range(0, 2)) = 0.7
        _WaveSpeed ("Ripple Speed", Float) = 0.025
        _FoamColor ("Foam Color", Color) = (0.95, 0.97, 1, 1)
        _FoamDistance ("Foam Width (m)", Float) = 1.6
        _Specular ("Sun Glint", Float) = 2
        _Reflection ("Reflection", Range(0, 1)) = 0.85
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float4 _NormalMap_ST;
                float _DepthRange;
                float _NormalTiling;
                float _NormalStrength;
                float _WaveSpeed;
                float _FoamDistance;
                float _Specular;
                float _Reflection;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.positionWS.xz * _NormalTiling;
                float t = _Time.y * _WaveSpeed;
                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv + float2(t, t * 0.6)), _NormalStrength);
                half3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv * 1.7 - float2(t * 0.8, -t * 1.1)), _NormalStrength);
                half3 nTS = normalize(half3(n1.xy + n2.xy, n1.z * n2.z));
                // Tangent space on a flat plane: x -> world x, y -> world z, z -> world up.
                half3 N = normalize(half3(nTS.x, nTS.z, nTS.y));
                half3 V = normalize(GetWorldSpaceViewDir(i.positionWS));

                // Water depth below the surface along the view ray.
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float waterDepth = max(0, sceneDepth - i.screenPos.w);
                float d01 = saturate(waterDepth / _DepthRange);
                half4 col = lerp(_ShallowColor, _DeepColor, sqrt(d01));

                Light light = GetMainLight();
                half ndl = saturate(dot(N, light.direction));
                half3 diffuse = col.rgb * (light.color * (ndl * 0.45 + 0.2) + SampleSH(N));

                half fresnel = 0.04 + 0.96 * pow(1 - saturate(dot(N, V)), 5);
                half3 refl = GlossyEnvironmentReflection(reflect(-V, N), 0.04, 1);
                half3 H = normalize(light.direction + V);
                half spec = pow(saturate(dot(N, H)), 600) * _Specular;

                half foam = saturate(1 - waterDepth / _FoamDistance);
                foam = smoothstep(0.35, 0.9, foam + (n1.x + n2.y) * 0.35);

                half3 c = lerp(diffuse, refl, fresnel * _Reflection) + light.color * spec;
                c = lerp(c, _FoamColor.rgb * (light.color * 0.6 + SampleSH(half3(0, 1, 0))), foam);
                c = MixFog(c, i.fogFactor);
                half alpha = saturate(max(col.a, fresnel) + foam);
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
