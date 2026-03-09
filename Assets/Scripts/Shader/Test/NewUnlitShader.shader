//Shader "Custom/MyCustomURPShader1"
//{
//    Properties
//    {
//        _MainColor("Main Color", Color) = (1,1,1,1)
//    }
//
//    SubShader
//    {
//        Tags 
//        { 
//            "RenderPipeline"="UniversalPipeline"
//            "RenderType"="Opaque"
//
//            "Queue"="Geometry"
//        }
//        //LOD 100
//        Pass
//        {
//            Tags
//			{
//				"LightMode"="UniversalForward"
//			}
//            //Geometry
//            ZWrite On
//            ZTest LEqual
//            Cull Back
//            
//            HLSLPROGRAM
//            // #pragma target 3.5 //版本大于等于3.5，物体显示不出来，不写这句，则默认值是2.5
//            #pragma target 3.0
//            #pragma vertex vert
//            #pragma fragment frag
//
//            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
//
//            
//            struct Attributes
//            {
//                float4 positionOS : POSITION;
//                float3 normalOS : NORMAL;
//                float2 uv : TEXCOORD0;
//            };
//
//            struct Varings
//            {
//                float4 positionCS : SV_POSITION;
//            };
//            float4 _MainColor;
//
//            Varings vert (Attributes IN)
//            {
//                Varings OUT;
//                
//                VertexPositionInputs positionInputs = GetVertexPositionInputs(IN.positionOS.xyz);
//                VertexNormalInputs normalInputs = GetVertexNormalInputs(IN.normalOS.xyz);
//                // OUT.positionCS = TransformObjectToHClip(IN.positionOS);
//                OUT.positionCS = positionInputs.positionCS;
//                return OUT;
//            }
//
//            float4 frag (Varings IN) : SV_Target
//            {
//
//                return _MainColor;
//            }
//            ENDHLSL
//        }
//
//        //以下是对应的三个官方pass，自定义Shader不需要这么多变体，最好自己找地方再写一次
//        //Here are the corresponding three official passes. Custom Shaders do not require so many variations, it is best to find a place to write them again
////        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
////        UsePass "Universal Render Pipeline/Lit/depthOnly"
////        UsePass "Universal Render Pipeline/Lit/DepthNormals"
//
//
//    }
//}


// 该 Shader 使用代码中预定义的颜色填充网格形状。
Shader "Example/URPUnlitShaderBasic"
{
    // Unity Shader 的 Properties 块。在本示例中，该块为空，
    // 因为输出颜色已在 fragment shader 代码中预定义。
    Properties
    { }

    // 包含 Shader 代码的 SubShader 块。
    SubShader
    {
        // SubShader Tags 定义何时以及在何种条件下执行 SubShader 块或 Pass。
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            // HLSL 代码块。Unity SRP 使用 HLSL 语言。
            HLSLPROGRAM
            #pragma target 3.0
            // 这行代码定义了顶点着色器（vertex shader）的名称。
            #pragma vertex vert
            // 这行代码定义了片元着色器（fragment shader）的名称。
            #pragma fragment frag

            // Core.hlsl 文件包含常用 HLSL 宏和函数的定义，
            // 并且还包含对其他 HLSL 文件的 #include 引用（例如 Common.hlsl、SpaceTransforms.hlsl 等）。
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // 结构体定义，指定 Shader 变量。
            // 本示例使用 Attributes 结构体作为顶点着色器的输入结构体。
            struct Attributes
            {
                // positionOS 变量包含物体空间（Object Space）中的顶点位置。
                float4 positionOS   : POSITION;
            };

            struct Varyings
            {
                // 该结构体中的 positionHCS 变量必须使用 SV_POSITION 语义。
                float4 positionHCS  : SV_POSITION;
            };

            // 顶点着色器（Vertex Shader）定义，返回 Varyings 结构体。
            Varyings vert(Attributes IN)
            {
                // // 声明 Varyings 结构体类型的输出对象（OUT）。
                // Varyings OUT;
                // // TransformObjectToHClip 函数将物体空间的顶点位置转换为齐次裁剪空间（HCS）。
                // OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                // // 返回输出对象。
                // return OUT;

                Varyings OUT;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                // VertexNormalInputs normalInputs = GetVertexNormalInputs(IN.normalOS.xyz);
                // OUT.positionCS = TransformObjectToHClip(IN.positionOS);
                OUT.positionHCS = positionInputs.positionCS;
                return OUT;
            }

            // 片元着色器（Fragment Shader）定义。
            half4 frag() : SV_Target
            {
                // 定义颜色变量，并返回它。
                half4 customColor = half4(0.5, 0.5, 0, 1);
                return customColor;
            }
            ENDHLSL
        }
    }
}