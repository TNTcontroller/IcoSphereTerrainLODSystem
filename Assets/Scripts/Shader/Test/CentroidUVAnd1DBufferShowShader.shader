Shader "Awaken/CentroidUVAnd1DBufferShow"
{
    Properties
    {
        _BaseColor ("Main Color", Color) = (1,1,1,1)
        [Range(0, 10)]_N ("N", Int) = 0
        [Range(0, 1000)]_TargetIdx ("Target Index", Int) = 0
        [Range(0,10)]_TargetU ("Target U", Int) = 0
        [Range(0,10)]_TargetW ("Target W", Int) = 0
    }

    SubShader
    {
        Tags 
        { 
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Opaque"
            "Queue"="Geometry"
        }
        //LOD 100
        Pass
        {
            Tags
			{
				"LightMode"="UniversalForward"
			}

            //Geometry
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            // #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #include "../Includes/TerrainUtils.cginc"

            ////接收阴影关键字
            ////Receive shadow keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT

            
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;

                float2 uv2 : TEXCOORD2;
                uint vertexId : SV_VertexID;
            };

            struct Varings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 viewDirWS : TEXCOORD3;

                float4 color : TEXCOORD4;
            };

            // 材质属性
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                uint _N;
                uint _TargetIdx;
                uint _TargetU;
                uint _TargetW;
            CBUFFER_END

            struct vertex_data
            {
                float3 positionWS;
            };
            StructuredBuffer<vertex_data> _VertexBuffer;


            Varings vert (Attributes IN)
            {
                Varings OUT;
                
                VertexPositionInputs positionInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(IN.normalOS.xyz);
                //OUT.positionCS = TransformObjectToHClip(IN.positionOS);
                // OUT.positionCS = positionInputs.positionCS;
                OUT.positionWS = positionInputs.positionWS;
                OUT.viewDirWS = GetCameraPositionWS() - positionInputs.positionWS;
                OUT.normalWS = normalInputs.normalWS;
                // OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);

                //----------短路-------
                // OUT.color=float4(1,0,0,1);
                // OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                // return OUT;
                //-----------
                
                uint u = (uint)round(IN.uv2.x);
                uint w = (uint)round(IN.uv2.y);
                uint v = _N - u - w;
                //计算idx的几种尝试，三种都不管用，整数计算不可靠（26年3月，后来又发现可以了，之前可能忽略了什么，比如那个target 3.5）
                //(1)
                // uint idx = IntCentroidCoordTo1DIdx(u, v, w, _N);
                //(2)
                int two = 2;
                int three = 3;
                int idx = two * _N + three;
                idx = idx-w;
                idx = idx*w;
                idx = idx/2;
                idx = idx+u;
                //(3)
                // float u_float = u;
                // float w_float = w;
                // float temp = w_float * (2 * _N - w_float +3)/2.0;
                // float idx_float = temp + u_float;
                // uint idx = (uint)round(idx_float);

                // OUT.positionWS += _VertexBuffer[IN.vertexId].positionWS;
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);

                // if(idx_float > _TargetIdx)
                // {
                //     OUT.color = float4(1,0,0,1);
                // }
                // else
                // {
                //     OUT.color = float4(0,1,0,1);
                // }
                
                if(idx == _TargetIdx)
                {
                    OUT.color = float4(0,1,0,1);
                }
                else
                {
                    OUT.color = float4(1,0,0,1);
                }

                // if(IN.vertexId == _TargetIdx)
                // {
                //     OUT.color = float4(0,1,0,1);
                // }
                // else
                // {
                //     OUT.color = float4(1,0,0,1);
                // }

                // if(idx > _TargetIdx)
                // {
                //     OUT.color = float4(1,0,0,1);
                // }
                // else
                // {
                //     OUT.color = float4(0,1,0,1);
                // }

                // if(w == _TargetW)
                // {
                //     OUT.color = float4(0,1,0,1);
                // }else
                // {
                //     OUT.color = float4(0,0,0,1);
                // }

                // if (u == _TargetU)
                // {
                //     OUT.color = float4(0,0,1,1);
                // }
                // else
                // {
                //     OUT.color = float4(0,0,0,1);
                // }

                // OUT.color = float4(
                //     frac(IN.uv2.x),
                //     frac(IN.uv2.y),
                //     0,
                //     1
                // );
                return OUT;
            }

            half4 frag (Varings IN) : SV_Target
            {
                // return float4(1,1,1,1);
                return IN.color;
            }
            ENDHLSL
        }

        //以下是对应的三个官方pass，自定义Shader不需要这么多变体，最好自己找地方再写一次
        //Here are the corresponding three official passes. Custom Shaders do not require so many variations, it is best to find a place to write them again
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/depthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    //使用官方的Diffuse作为FallBack会增加大量变体，可以考虑自定义
    //FallBack "Diffuse"
}