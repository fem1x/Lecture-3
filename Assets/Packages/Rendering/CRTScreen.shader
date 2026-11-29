Shader "Hidden/CRTScreen"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "CRT"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragCRT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _ScanlineIntensity;
            float _ScanlineDensity;
            float _RgbShift;
            float _VignetteIntensity;

            half4 FragCRT(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float2 centered = uv * 2.0 - 1.0;
                float edge = dot(centered, centered);
                float2 shift = centered * (_RgbShift * edge);

                half4 centerColor = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                half red = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - shift).r;
                half green = centerColor.g;
                half blue = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + shift).b;
                half3 color = half3(red, green, blue);

                float scanline = 1.0 - _ScanlineIntensity * (0.5 + 0.5 * cos(uv.y * _ScanlineDensity * 6.2831853));
                float vignette = 1.0 - _VignetteIntensity * smoothstep(0.2, 1.5, edge);
                color *= scanline * vignette;

                return half4(color, centerColor.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Copy"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragCopy

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 FragCopy(Varyings input) : SV_Target
            {
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
            }
            ENDHLSL
        }
    }
}
