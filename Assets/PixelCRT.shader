// Pixel + CRT look, the same as the web prototype:
//  1) the whole screen is snapped to big square pixels (320 x 180 in the prototype)
//  2) every second pixel row is a little darker (scanlines)
//  3) the corners of the screen are darker (vignette)
// Works with the Universal Render Pipeline (2D Renderer) using a "Full Screen Pass Renderer Feature".
Shader "Custom/PixelCRT"
{
    Properties
    {
        _PixelHeight    ("Pixel rows on screen (180 = same as prototype)", Float) = 180
        _Scanlines      ("Scanline darkness", Range(0, 1)) = 0.13
        _Vignette       ("Corner darkness", Range(0, 1)) = 0.45
        _VignetteInner  ("Vignette starts at (screen heights)", Float) = 0.39
        _VignetteOuter  ("Vignette full at (screen heights)", Float) = 1.11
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
            Name "PixelCRT"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _PixelHeight;
            float _Scanlines;
            float _Vignette;
            float _VignetteInner;
            float _VignetteOuter;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;

                // Square pixels: the width follows the screen shape, the height is fixed.
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 res = float2(_PixelHeight * aspect, _PixelHeight);

                // 1) Snap to the middle of the big pixel this point is inside of
                float2 cell = floor(uv * res);
                float2 puv = (cell + 0.5) / res;
                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, puv);

                // 2) Scanlines: every second row, counted from the TOP like the prototype
                float rowFromTop = _PixelHeight - 1.0 - cell.y;
                if (fmod(rowFromTop, 2.0) < 1.0)
                    col.rgb *= 1.0 - _Scanlines;

                // 3) Vignette: dark corners
                float2 p = (puv - 0.5) * float2(aspect, 1.0);
                float v = saturate((length(p) - _VignetteInner) / max(0.0001, _VignetteOuter - _VignetteInner));
                col.rgb *= 1.0 - v * _Vignette;

                return col;
            }
            ENDHLSL
        }
    }
}
