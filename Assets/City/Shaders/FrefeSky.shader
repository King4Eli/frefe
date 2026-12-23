// Gradient sky with sun disk and glow, plus two layers of drifting clouds projected onto a dome.
Shader "Frefe/Sky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.2, 0.42, 0.78, 1)
        _HorizonColor ("Horizon", Color) = (0.74, 0.82, 0.9, 1)
        _GroundColor ("Below Horizon", Color) = (0.5, 0.52, 0.55, 1)
        _SunColor ("Sun", Color) = (1, 0.92, 0.78, 1)
        _SunSize ("Sun Size", Range(0.0005, 0.05)) = 0.0025
        _SunGlow ("Sun Glow Falloff", Range(1, 64)) = 10
        _CloudTex ("Cloud Noise", 2D) = "black" {}
        _CloudScale ("Cloud Scale", Float) = 0.35
        _CloudSpeed ("Cloud Speed", Float) = 0.004
        _CloudCover ("Cloud Cover", Range(0, 1)) = 0.48
        _CloudColor ("Cloud Lit", Color) = (1, 0.99, 0.97, 1)
        _CloudShade ("Cloud Shade", Color) = (0.62, 0.67, 0.75, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _ZenithColor, _HorizonColor, _GroundColor, _SunColor, _CloudColor, _CloudShade;
            float _SunSize, _SunGlow, _CloudScale, _CloudSpeed, _CloudCover;
            sampler2D _CloudTex;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sunDir = normalize(_WorldSpaceLightPos0.xyz);
                float h = d.y;

                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(saturate(h), 0.45));
                if (h < 0) sky = lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-h * 5));

                float sd = saturate(dot(d, sunDir));
                sky += _SunColor.rgb * (pow(sd, _SunGlow) * 0.35 + pow(sd, 120) * 0.6);
                float disk = smoothstep(1 - _SunSize, 1 - _SunSize * 0.5, sd);

                if (h > 0.005)
                {
                    float2 uv = d.xz / (h + 0.12) * _CloudScale;
                    float t = _Time.y * _CloudSpeed;
                    float n = tex2D(_CloudTex, uv + float2(t, t * 0.35)).r * 0.65
                            + tex2D(_CloudTex, uv * 2.7 - float2(t * 1.6, t * 0.2)).r * 0.35;
                    float c = smoothstep(1 - _CloudCover, 1 - _CloudCover + 0.22, n);
                    c *= smoothstep(0.005, 0.12, h);
                    float3 cloud = lerp(_CloudShade.rgb, _CloudColor.rgb, saturate((n - (1 - _CloudCover)) * 3));
                    cloud += _SunColor.rgb * pow(sd, 6) * 0.6;
                    sky = lerp(sky, cloud, c * 0.92);
                    disk *= 1 - c;
                }
                sky += _SunColor.rgb * disk * 25;
                return float4(sky, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
