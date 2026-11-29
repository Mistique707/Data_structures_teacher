Shader "Pivot/Skybox Day"
{
    Properties
    {
        [HDR] _TopColour      ("Zenith",  Color) = (0.25, 0.50, 0.88, 1)
        [HDR] _HorizonColour  ("Horizon", Color) = (0.80, 0.88, 0.96, 1)
        [HDR] _GroundColour   ("Ground",  Color) = (0.80, 0.88, 0.96, 1)

        _HorizonWidth ("Horizon Width", Range(0.02, 1.5)) = 0.42
        _TopFalloff   ("Top Falloff",   Range(0.2, 4.0))  = 0.65
        _GroundFalloff("Ground Falloff",Range(0.2, 4.0))  = 1.2

        [Header(Sun)]
        _SunDirection ("Direction To Sun (world)", Vector) = (-0.29, 0.72, -0.63, 0)
        [HDR] _SunColour ("Sun", Color) = (1.6, 1.45, 1.2, 1)
        _SunSize  ("Disk Size",  Range(0.0005, 0.02)) = 0.0025
        _SunGlow  ("Glow",       Range(0.0, 1.5)) = 0.45

        [Header(Clouds)]
        [NoScaleOffset] _CloudNoise ("Noise (tileable)", 2D) = "black" {}
        _CloudColour ("Lit",    Color) = (1.0, 1.0, 1.0, 1)
        _CloudShade  ("Shade",  Color) = (0.80, 0.84, 0.92, 1)
        _CloudCover  ("Cover",  Range(0.0, 1.0)) = 0.42
        _CloudScale  ("Scale",  Range(0.1, 4.0)) = 1.1
        _CloudSoftness ("Softness", Range(0.02, 0.6)) = 0.22
        _CloudOpacity  ("Opacity",  Range(0.0, 1.0)) = 0.85

        _Exposure ("Exposure", Range(0.0, 2.0)) = 1.0
        _Dither   ("Dither",   Range(0.0, 0.02)) = 0.004
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "DaySky"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 directionOS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_CloudNoise);
            SAMPLER(sampler_CloudNoise);

            CBUFFER_START(UnityPerMaterial)
                half4  _TopColour;
                half4  _HorizonColour;
                half4  _GroundColour;
                half   _HorizonWidth;
                half   _TopFalloff;
                half   _GroundFalloff;
                float4 _SunDirection;
                half4  _SunColour;
                half   _SunSize;
                half   _SunGlow;
                half4  _CloudColour;
                half4  _CloudShade;
                half   _CloudCover;
                half   _CloudScale;
                half   _CloudSoftness;
                half   _CloudOpacity;
                half   _Exposure;
                half   _Dither;
            CBUFFER_END

            Varyings vert (Attributes input)
            {
                Varyings output = (Varyings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // The skybox mesh is centred on the camera, so the object-space position is
                // the view ray, and each eye rasterises it to its own screen positions under
                // single pass instanced.
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.directionOS = input.positionOS.xyz;
                return output;
            }

            // Two samples of one baked, tileable noise texture rather than noise computed per
            // pixel: cheaper on a mobile GPU, filtered by its mip chain near the horizon, and
            // free of the precision seams a hash shows when it is evaluated across the sky.
            float Clouds (float2 p)
            {
                float n = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, p * 0.25).r * 0.65;
                n += SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, p * 0.61 + 0.37).r * 0.35;
                return n;
            }

            half DitherOffset (float4 positionCS)
            {
                float value = frac(dot(positionCS.xy, float2(0.06711056, 0.00583715)));
                return (frac(52.9829189 * value) - 0.5);
            }

            half4 frag (Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 direction = normalize(input.directionOS);
                float height = direction.y;

                half up = pow(saturate(height / max(_HorizonWidth, 0.001)), _TopFalloff);
                half down = pow(saturate(-height / max(_HorizonWidth, 0.001)), _GroundFalloff);

                half3 colour = _HorizonColour.rgb;
                colour = lerp(colour, _TopColour.rgb, up);
                colour = lerp(colour, _GroundColour.rgb, down);

                // Clouds on a flat ceiling above the viewer, thinning towards the horizon so
                // they never pile up into a band there.
                if (height > 0.0)
                {
                    float2 ceiling = direction.xz / (height + 0.12) * _CloudScale;
                    float density = Clouds(ceiling);
                    half cover = smoothstep(1.0 - _CloudCover, 1.0 - _CloudCover + _CloudSoftness, density);
                    cover *= saturate(height * 5.0);

                    half3 cloud = lerp(_CloudShade.rgb, _CloudColour.rgb, saturate((density - 0.4) * 2.0));
                    colour = lerp(colour, cloud, cover * _CloudOpacity);
                }

                // The sun sits where the key light comes from, so shadows agree with the sky.
                float facing = dot(direction, normalize(_SunDirection.xyz));
                half disk = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.5, facing);
                half glow = pow(saturate(facing), 48.0) * _SunGlow + pow(saturate(facing), 6.0) * _SunGlow * 0.18;
                colour += _SunColour.rgb * (disk + glow);

                colour *= _Exposure;
                colour += DitherOffset(input.positionCS) * _Dither;

                return half4(max(colour, 0.0), 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
