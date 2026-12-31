Shader "HeartAttack/HeartImpact"
{
    Properties
    {
        [PerRendererData] _MainTex ("Heart", 2D) = "white" {}
        _Pulse ("White pulse", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Pulse;
            CBUFFER_END

            struct PixelInput
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            PixelInput Vert(float3 pos : POSITION, float2 uv : TEXCOORD0)
            {
                PixelInput o;
                o.position = TransformObjectToHClip(pos);
                o.uv = uv;
                return o;
            }

            half4 Frag(PixelInput i) : SV_Target
            {
                half4 heart = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                heart.rgb = lerp(heart.rgb, half3(1,1,1), _Pulse);
                return heart;
            }
            ENDHLSL
        }
    }
}