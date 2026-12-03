// Silhueta de personagem atras de cenario (Dead Route): override do RenderObjects depois da mascara.
// Só pinta onde o personagem está atras de algo (ZTest Greater) e onde a mascara NAO marcou o personagem como
// visivel (stencil != 1): assim partes do proprio corpo (braco na frente do tronco) nao viram silhueta.
Shader "DeadRoute/Silhouette"
{
    Properties
    {
        _BaseColor ("Cor", Color) = (0.35, 0.85, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Name "Silhouette"
            Tags { "LightMode" = "UniversalForward" }
            ZTest Greater
            ZWrite Off
            Cull Back
            Stencil { Ref 1 Comp NotEqual Pass Keep }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings Vert(Attributes input) { Varyings o; o.positionCS = TransformObjectToHClip(input.positionOS.xyz); return o; }
            half4 Frag(Varyings i) : SV_Target { return _BaseColor; }
            ENDHLSL
        }
    }
}
