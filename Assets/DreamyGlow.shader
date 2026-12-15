// Dreamy neon glow look for the Heart Attack scene (pink and purple, soft and sparkly).
//  - soft GLOW around everything bright (stars, wand, sticks, beams, the heart)
//  - tiny colour fringe toward the screen edges (lens feel)
//  - colour grading: richer colours, purple shadows, pink highlights
//  - soft purple vignette, very light scanlines, fine film grain (also hides banding)
//  - optional pixelation: set "Pixel rows" to 180 for the retro look (0 = off)
// Use with a "Full Screen Pass Renderer Feature" in the Universal Render Pipeline (2D Renderer).
Shader "Custom/DreamyGlow"
{
    Properties
    {
        [Header(Pixelate)]
        _PixelHeight    ("Pixel rows (0 = off, 180 = retro)", Float) = 0

        [Header(Glow)]
        _BloomIntensity ("Glow strength", Range(0, 2)) = 0.75
        _BloomThreshold ("Glow starts at brightness", Range(0, 1)) = 0.55
        _BloomRadius    ("Glow size", Range(0, 0.1)) = 0.035

        [Header(Lens)]
        _Aberration     ("Colour fringe", Range(0, 0.02)) = 0.004

        [Header(Colour)]
        _Contrast       ("Contrast", Range(0.5, 1.5)) = 1.08
        _Saturation     ("Saturation", Range(0, 2)) = 1.15
        _ShadowTint     ("Shadow tint", Color) = (0.80, 0.68, 1.0, 1)
        _HighlightTint  ("Highlight tint", Color) = (1.0, 0.92, 1.02, 1)
        _TintStrength   ("Tint strength", Range(0, 1)) = 0.35

        [Header(Screen)]
        _Vignette       ("Corner darkness", Range(0, 1)) = 0.55
        _VignetteInner  ("Vignette starts (screen heights)", Float) = 0.35
        _VignetteOuter  ("Vignette full (screen heights)", Float) = 1.1
        _VignetteColor  ("Vignette colour", Color) = (0.07, 0.01, 0.14, 1)
        _Grain          ("Film grain", Range(0, 0.15)) = 0.035
        _Scanlines      ("Scanlines", Range(0, 0.5)) = 0.035
        _ScanlineRows   ("Scanline count", Float) = 220
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "DreamyGlow"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _PixelHeight;
            float _BloomIntensity, _BloomThreshold, _BloomRadius;
            float _Aberration;
            float _Contrast, _Saturation, _TintStrength;
            float4 _ShadowTint, _HighlightTint;
            float _Vignette, _VignetteInner, _VignetteOuter;
            float4 _VignetteColor;
            float _Grain, _Scanlines, _ScanlineRows;

            // Only the bright parts of the picture feed the glow
            float3 Bright(float2 uv)
            {
                float3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                float l = max(c.r, max(c.g, c.b));
                float k = saturate((l - _BloomThreshold) / max(0.0001, 1.0 - _BloomThreshold));
                return c * k;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                float aspect = _ScreenParams.x / _ScreenParams.y;

                // Optional pixelation (square pixels)
                if (_PixelHeight > 0.5)
                {
                    float2 res = float2(_PixelHeight * aspect, _PixelHeight);
                    uv = (floor(uv * res) + 0.5) / res;
                }

                // Lens colour fringe: red and blue slip apart toward the edges
                float2 dir = uv - 0.5;
                float3 col;
                col.r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + dir * _Aberration).r;
                col.g = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).g;
                col.b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - dir * _Aberration).b;

                // Soft glow: two rings of samples (wide halo + tight halo), turned a random
                // amount per pixel so the pattern melts into the grain
                float rot = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715)))) * 6.2831853;
                float2 squash = float2(1.0 / aspect, 1.0);
                float3 glow = 0;
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 2.39996323 + rot;
                    float r = sqrt((i + 0.5) / 12.0);
                    float2 o = float2(cos(a), sin(a)) * r * squash;
                    glow += Bright(uv + o * _BloomRadius);
                    glow += Bright(uv + o * _BloomRadius * 0.35) * 1.5;
                }
                glow /= 30.0;
                col += glow * _BloomIntensity;

                // Colour grading
                col = (col - 0.5) * _Contrast + 0.5;
                float lum = dot(col, float3(0.299, 0.587, 0.114));
                col = lerp(lum.xxx, col, _Saturation);
                float3 tint = lerp(_ShadowTint.rgb, _HighlightTint.rgb, saturate(lum * 1.5));
                col = lerp(col, col * tint, _TintStrength);

                // Soft scanlines
                float sl = 0.5 + 0.5 * cos(uv.y * _ScanlineRows * 6.2831853);
                col *= 1.0 - _Scanlines * sl;

                // Purple vignette
                float2 p = dir * float2(aspect, 1.0);
                float v = saturate((length(p) - _VignetteInner) / max(0.0001, _VignetteOuter - _VignetteInner));
                col = lerp(col, _VignetteColor.rgb, v * _Vignette);

                // Film grain (changes 24 times a second)
                float n = frac(sin(dot(input.positionCS.xy + floor(_Time.y * 24.0) * 17.3, float2(12.9898, 78.233))) * 43758.5453);
                col += (n - 0.5) * _Grain;

                return half4(saturate(col), 1.0);
            }
            ENDHLSL
        }
    }
}
