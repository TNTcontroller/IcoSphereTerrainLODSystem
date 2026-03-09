Shader "Custom/MinimumURPInstancingShader"
{
    SubShader
    {
        Tags 
        { 
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Opaque"

            "Queue"="Geometry"
            "LightMode"="UniversalForward"
        }
        //LOD 100
        Pass
        {
            //Geometry
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            
            ////GPU Instancing 和SRP Batcher冲突 根据需要确定是否开启
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/UnityInstancing.hlsl"

            #define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
            #include "UnityIndirect.cginc"

            #define INSTANCING_ON
            
            // UNITY_INSTANCING_BUFFER_START(PerInstance)
            // //UNITY_DEFINE_INSTANCED_PROP(float4, _MainColor)
            // UNITY_INSTANCING_BUFFER_END(PerInstance)
            uniform float4x4 _ObjectToWorld;

            
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varings
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR0;
                // UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varings vert (Attributes IN, uint svInstanceID : SV_InstanceID)
            {
                InitIndirectDrawArgs(0);
                Varings OUT;
                //GPU Instancing
                // UNITY_SETUP_INSTANCE_ID(IN);
                // UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                uint cmdID = GetCommandID(0);
                uint instanceID;
                instanceID = GetIndirectInstanceID(svInstanceID);

                // #ifdef INSTANCING_ON
                //     instanceID = IN.instanceID;
                // #else
                //     instanceID = 30;
                // #endif
                
                
                VertexPositionInputs positionInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(IN.normalOS.xyz);
                //OUT.positionCS = TransformObjectToHClip(IN.positionOS);

                
                
                float4 wpos = mul(_ObjectToWorld, IN.positionOS + float4(instanceID, cmdID, 0, 0));
                OUT.pos = mul(UNITY_MATRIX_VP, wpos);
                OUT.color = float4(cmdID & 1 ? 0.0f : 1.0f, cmdID & 1 ? 1.0f : 0.0f, instanceID / float(GetIndirectInstanceCount()), 0.0f);
                // OUT.color = float4(1,1,1,1);
                
                return OUT;
            }

            half4 frag (Varings IN) : SV_Target
            {
                ////GPU Instancing
                //UNITY_SETUP_INSTANCE_ID(IN);

                return float4(IN.color.xyz,1);
            }
            ENDHLSL
        }
        //使用官方的Diffuse作为FallBack会增加大量变体，可以考虑自定义
        //FallBack "Diffuse"
//        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
//        UsePass "Universal Render Pipeline/Lit/depthOnly"
    }
    
}