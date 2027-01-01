// Piezas de una sola malla que llevan dos materiales: se cortan con uno o dos planos locales.
// La proyección triplanar va en espacio del objeto, así la textura no se desliza cuando la pieza se mueve.
Shader "ARTE/DosMateriales"
{
    Properties
    {
        _BaseMap ("Textura 1", 2D) = "white" {}
        _BaseColor ("Color 1", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal 1", 2D) = "bump" {}
        _BaseMap2 ("Textura 2", 2D) = "white" {}
        _BaseColor2 ("Color 2", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap2 ("Normal 2", 2D) = "bump" {}
        _BumpScale ("Intensidad normal", Float) = 0.6
        _Tamano ("Tamaño de la textura (unidades del modelo)", Float) = 8
        _Nitidez ("Nitidez de la mezcla", Range(1, 16)) = 6
        _Smoothness ("Suavidad 1", Range(0, 1)) = 0.3
        _Smoothness2 ("Suavidad 2", Range(0, 1)) = 0.5
        _Metallic2 ("Metálico 2", Range(0, 1)) = 0.7
        _Eje ("Eje local hacia el material 2 (xyz)", Vector) = (0, 0, 1, 0)
        _Corte ("Donde empieza el material 2", Float) = 0
        _Eje2 ("Segundo eje (opcional)", Vector) = (0, 0, 0, 0)
        _Corte2 ("Segundo corte", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "DisableBatching" = "True" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _BaseColor2;
            float4 _Eje;
            float _Corte;
            float4 _Eje2;
            float _Corte2;
            half _BumpScale;
            float _Tamano;
            half _Nitidez;
            half _Smoothness;
            half _Smoothness2;
            half _Metallic2;
        CBUFFER_END

        TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);      SAMPLER(sampler_BumpMap);
        TEXTURE2D(_BaseMap2);     SAMPLER(sampler_BaseMap2);
        TEXTURE2D(_BumpMap2); SAMPLER(sampler_BumpMap2);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                float3 normalOS : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionOS = input.positionOS.xyz;
                o.normalOS = input.normalOS;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // Mezcla "whiteout" de las tres normales (Ben Golus), con la U invertida en las caras negativas
            // para que la textura no salga en espejo.
            void Proyectar(TEXTURE2D_PARAM(colorTex, colorSmp), TEXTURE2D_PARAM(normalTex, normalSmp),
                           float3 pos, float tamano, half3 n, half3 w, out half3 color, out half3 tX, out half3 tY, out half3 tZ)
            {
                half3 s = half3(n.x < 0 ? -1 : 1, n.y < 0 ? -1 : 1, n.z < 0 ? -1 : 1);
                float2 uvX = pos.zy / tamano;
                float2 uvY = pos.xz / tamano;
                float2 uvZ = pos.xy / tamano;
                uvX.x *= s.x;
                uvY.x *= s.y;
                uvZ.x *= -s.z;

                color = SAMPLE_TEXTURE2D(colorTex, colorSmp, uvX).rgb * w.x
                      + SAMPLE_TEXTURE2D(colorTex, colorSmp, uvY).rgb * w.y
                      + SAMPLE_TEXTURE2D(colorTex, colorSmp, uvZ).rgb * w.z;

                tX = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, normalSmp, uvX), _BumpScale);
                tY = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, normalSmp, uvY), _BumpScale);
                tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, normalSmp, uvZ), _BumpScale);
                tX.x *= s.x;
                tY.x *= s.y;
                tZ.x *= -s.z;
                tX = half3(tX.xy + n.zy, abs(tX.z) * n.x);
                tY = half3(tY.xy + n.xz, abs(tY.z) * n.y);
                tZ = half3(tZ.xy + n.xy, abs(tZ.z) * n.z);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                // las mallas vienen de Max con Z hacia arriba: se cambian Y y Z para que la veta siga la altura
                float3 pos = input.positionOS.xzy;
                half3 n = normalize(input.normalOS.xzy);
                half3 w = pow(abs(n), _Nitidez);
                w /= (w.x + w.y + w.z);

                half3 color, tX, tY, tZ, colorM, tXm, tYm, tZm;
                Proyectar(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap),
                          pos, _Tamano, n, w, color, tX, tY, tZ);
                Proyectar(TEXTURE2D_ARGS(_BaseMap2, sampler_BaseMap2), TEXTURE2D_ARGS(_BumpMap2, sampler_BumpMap2),
                          pos, _Tamano, n, w, colorM, tXm, tYm, tZm);
                half dos = (dot(input.positionOS, _Eje.xyz) > _Corte || dot(input.positionOS, _Eje2.xyz) > _Corte2) ? 1 : 0;
                color = lerp(color * _BaseColor.rgb, colorM * _BaseColor2.rgb, dos);
                tX = lerp(tX, tXm, dos);
                tY = lerp(tY, tYm, dos);
                tZ = lerp(tZ, tZm, dos);

                half3 normalOS = normalize(tX.zyx * w.x + tY.xzy * w.y + tZ.xyz * w.z).xzy;
                half3 normalWS = TransformObjectToWorldNormal(normalOS);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = color;
                surface.metallic = _Metallic2 * dos;
                surface.smoothness = lerp(_Smoothness, _Smoothness2, dos);
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;

                half4 c = UniversalFragmentPBR(inputData, surface);
                c.rgb = MixFog(c.rgb, inputData.fogCoord);
                return c;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vertSombra
            #pragma fragment fragVacio
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 vertSombra(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 luz = normalize(_LightPosition - positionWS);
                #else
                    float3 luz = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, luz));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 fragVacio() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vertProf
            #pragma fragment fragProf
            #pragma multi_compile_instancing

            float4 vertProf(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half fragProf() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vertNormales
            #pragma fragment fragNormales
            #pragma multi_compile_instancing

            struct VaryingsN
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            VaryingsN vertNormales(Attributes input)
            {
                VaryingsN o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 fragNormales(VaryingsN input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
