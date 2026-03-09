Shader "Awaken/CentroidUVAnd2DBufferShow"
{
    Properties
    {
        _BaseColor ("Main Color", Color) = (1,1,1,1)
//        [Range(0, 10)]_N ("N", Int) = 0
//        [Range(0, 1000)]_TargetIdx ("Target Index", Int) = 0
//        [Range(0,10)]_TargetU ("Target U", Int) = 0
//        [Range(0,10)]_TargetW ("Target W", Int) = 0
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

                float3 uvw_mesh : TEXCOORD5;

                float3 uvw_absolute : TEXCOORD6; //调试用
            };

            // 材质属性
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                
                uint _TargetIdx_mesh;
                uint _TargetU_mesh;
                uint _TargetW_mesh;
                // uint _N_lod0_map; //三角形mesh的一条边被顶点分割为几份
            CBUFFER_END
            

            struct vertex_data
            {
                float3 positionWS;
            };
            // StructuredBuffer<VertexData> _VertexBuffer;
            TEXTURE2D(_PositionTex);
            SAMPLER(sampler_PositionTex);

            //-------用来表示当前patch的位置和lod相关信息的数据结构-----，
            //定义当前patch所处的lod层级
            uint _LODLayer;
            //定义LOD0的patch宽度，其他层级可以推断出宽度，比如lod0宽度为4，则lod1为8，lod2为16，以此类推
            uint _N_lod0_map; //lod0时高度图的一个patch的一条边被高度图的采样点分割成几份
            uint _LOD0MeshSize_delta_exp; //三角形mesh的一条边被顶点分割为几份，_N_mesh一定是_N_lod0_map的2^若干次方倍
            uint _MaxLOD; //最大的lod层级，最大的lod层级所对应的N_lod就是高度图的N
            //定义当前patch的位置，用一个(u,w)表示
            uint2 _PatchPos; //三角形在全局高度图坐标系中的位置
            //定义当前三角形的patch的上顶点是否朝上,1为朝上，0为朝下
            int _IsTopVertexUp;
            
            

            Varings vert (Attributes IN)
            {
                Varings OUT;
                
                //---基础变换操作-----
                VertexPositionInputs positionInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(IN.normalOS.xyz);
                //OUT.positionCS = TransformObjectToHClip(IN.positionOS);
                // OUT.positionCS = positionInputs.positionCS;
                OUT.positionWS = positionInputs.positionWS;
                OUT.viewDirWS = GetCameraPositionWS() - positionInputs.positionWS;
                OUT.normalWS = normalInputs.normalWS;

 
                uint u_mesh = (uint)round(IN.uv2.x);
                uint w_mesh = (uint)round(IN.uv2.y);
                uint n_mesh = _N_lod0_map * (1 << _LOD0MeshSize_delta_exp);
                uint v_mesh = n_mesh - u_mesh - w_mesh;
                OUT.uvw_mesh = float3(u_mesh,v_mesh,w_mesh);
                //从这里开始relative坐标比mesh坐标要更细，所以会出现小数，得换成float类型
                float scale_mesh = (float)(1<<_LOD0MeshSize_delta_exp);
                float u_relative = u_mesh /scale_mesh;
                float v_relative = v_mesh /scale_mesh;
                float w_relative = w_mesh /scale_mesh;
                

                //计算idx的几种尝试，三种都不管用，整数计算不可靠
                // //(1)
                // uint idx = IntCentroidCoordTo1DIdx(u_relative, v_relative, w_relative, _N_lod0_map);
                // //(2)
                // int two = 2;
                // int three = 3;
                // int idx = two * _N_lod0_map + three;
                // idx = idx-w_relative;
                // idx = idx*w_relative;
                // idx = idx/2;
                // idx = idx+u_relative;
                // //(3)
                // float u_float = u_relative;
                // float w_float = w_relative;
                // float temp = w_float * (2 * _N_lod0_map - w_float +3)/2.0;
                // float idx_float = temp + u_float;
                // uint idx = (uint)round(idx_float);

                // if(idx_float > _TargetIdx_mesh)
                // {
                //     OUT.color = float4(1,0,0,1);
                // }
                // else
                // {
                //     OUT.color = float4(0,1,0,1);
                // }
                
                // if(idx == _TargetIdx_mesh)
                // {
                //     OUT.color = float4(0,1,0,1);
                // }
                // else
                // {
                //     OUT.color = float4(1,0,0,1);
                // }

                if(IN.vertexId == _TargetIdx_mesh)//顶点的自己的vertexId绝对可靠
                {
                    OUT.color = float4(0,1,0,1);
                }
                else
                {
                    OUT.color = float4(1,0,0,1);
                }

                // if(idx > _TargetIdx_mesh)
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

                uint n_maxLOD = (_N_lod0_map << _MaxLOD);
                float2 uw_relative,uw_absolute;
                uw_relative = float2(u_relative,w_relative);
                float scale_lod = 1<<_LODLayer;
                if(_IsTopVertexUp != 0)
                {//朝上，方向和绝对重心坐标一样
                    uw_absolute = uw_relative * scale_lod + float2(_PatchPos.x, _PatchPos.y);
                }
                else{
                    //朝下，方向和绝对重心坐标相反
                    uw_absolute = -uw_relative * scale_lod + float2(_PatchPos.x, _PatchPos.y);
                }
                uw_absolute = max(0, uw_absolute);//防止浮点误差导致floor操作导致这个坐标小于0
                float v_absolute = (float)n_maxLOD - uw_absolute.x - uw_absolute.y; OUT.uvw_absolute = float3(uw_absolute.x,v_absolute, uw_absolute.y);
                // float3 uvw_absolute = float3(uw_absolute.x, (float)n_maxLOD - uw_absolute.x - uw_absolute.y, uw_absolute.y);
                float2 uw_left_down = floor(uw_absolute);
                float v_left_down = n_maxLOD - uw_left_down.x - uw_left_down.y;
                //判断要采样的网格点在左下还是右上三角形中,v_left_down-1即可得到左下和右上的分界线，用v_left_down-1<0判断边界情况
                

                //---------采样三个点，如下图所示-----------------
                //   /\----/
                //  /  \  /
                // /----\/
                //当点在左下三角形以内时为第一种情况，在右上三角形以内时为第二种情况
                float3 posWS;
                if(v_absolute >= v_left_down-1) //在左下三角形中，
                {//采样三个点，分别是uw_left_down,uw_left_down+float2(1,0),uw_left_down+float2(0,1)
                    float2 sample0, sample1, sample2;
                    sample0= uw_left_down;
                    if(uw_left_down.x + uw_left_down.y >= n_maxLOD)
                    {//这种情况正好在右边界的网格点上，如果加上float2(1,0)和float2(0,1)会导致采样点出界，因此令三个采样点都相同
                        sample1=sample0;
                        sample2=sample0;
                    }else
                    {
                        sample1 = uw_left_down + float2(1,0);
                        sample2 = uw_left_down + float2(0,1);
                    }
                    
                    float3 posV = SAMPLE_TEXTURE2D_LOD(
                        _PositionTex,
                        sampler_PositionTex,
                        sample0 / (float)(n_maxLOD),
                        0
                    ).xyz;
                    float3 posU = SAMPLE_TEXTURE2D_LOD(
                        _PositionTex,
                        sampler_PositionTex,
                        sample1 / (float)(n_maxLOD),
                        0
                    ).xyz;
                    float3 posW = SAMPLE_TEXTURE2D_LOD(
                        _PositionTex,
                        sampler_PositionTex,
                        sample2 / (float)(n_maxLOD),
                        0
                    ).xyz;
                    float u_smooth,v_smooth,w_smooth;
                    u_smooth = uw_absolute.x-floor(uw_absolute.x);
                    w_smooth = uw_absolute.y-floor(uw_absolute.y);
                    v_smooth = 1 - u_smooth - w_smooth;
                    posWS = posV * v_smooth + posU * u_smooth + posW * w_smooth;
                }
                else
                {//在右上三角形中，采样三个点，分别是uw_left_down+float2(1,0),uw_left_down+float2(0,1),uw_left_down+float2(1,1)
                    float2 sample0 = uw_left_down + float2(1,0);
                    float2 sample1 = uw_left_down + float2(0,1);
                    float2 sample2 = uw_left_down + float2(1,1);
                    float3 posW = SAMPLE_TEXTURE2D_LOD(
                        _PositionTex,
                        sampler_PositionTex,
                        sample0 / (float)(n_maxLOD),
                        0
                    ).xyz;
                    float3 posU = SAMPLE_TEXTURE2D_LOD(
                        _PositionTex,
                        sampler_PositionTex,
                        sample1 / (float)(n_maxLOD),
                        0
                    ).xyz;
                    float3 posV = SAMPLE_TEXTURE2D_LOD(
                        _PositionTex,
                        sampler_PositionTex,
                        sample2 / (float)(n_maxLOD),
                        0
                    ).xyz;
                    float u_smooth,v_smooth,w_smooth;
                    u_smooth = ceil(uw_absolute.x)-uw_absolute.x;
                    w_smooth = ceil(uw_absolute.y)-uw_absolute.y;
                    v_smooth = 1 - u_smooth - w_smooth;
                    posWS = posW * w_smooth + posU * u_smooth + posV * v_smooth;
                }

                //旧的采样方法，只采样一个点，容易在边界处产生不连续的问题
                // uw_absolute /= (float)(n_maxLOD);
                // float3 posWS = SAMPLE_TEXTURE2D_LOD(
                //     _PositionTex,
                //     sampler_PositionTex,
                //     uw_absolute,
                //     0
                // ).xyz;
                

                OUT.positionWS += posWS;
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);

                // if(_IsTopVertexUp != 0)
                // {
                //     //朝上，方向和绝对重心坐标一样
                //     OUT.color = float4(0,0,1,1);
                // }
                    
                return OUT;
            }

            half4 frag (Varings IN) : SV_Target
            {
                // return 1;
                //------显示三角形内平滑权重场---------
                //(1)左下三角形
                float u = IN.uvw_absolute.x-floor(IN.uvw_absolute.x);
                float w = IN.uvw_absolute.z-floor(IN.uvw_absolute.z);
                float v = 1 - u - w;
                // return u;
                // return w;
                // return v;
                //(2)右上三角形
                float u_ = ceil(IN.uvw_absolute.x)-IN.uvw_absolute.x;
                float w_ = ceil(IN.uvw_absolute.z)-IN.uvw_absolute.z;
                float v_ = 1 - u_ - w_;
                // return u;
                // return w;
                // return v_;
                //------显示结束-----------------
                
                
                //根据uv离整数的远近判断是否是整数点
                float3 uvw = IN.uvw_mesh;
                float3 similarity = abs(frac(uvw)-0.5);//到整数线的近似度 [0,0.5]
                // return similarity;
                float3 d = 1 - similarity * 2.0;//转换成[0,1]的距离
                // return d.x;

                //---------显示顶点高光-------------
                float dist_point = sqrt(d.x*d.x + d.z*d.z);//距离最近顶点距离，距离越小，越接近整数，采用欧氏距离
                // return dist_point;
                //阈值
                float threshold_point = 0.2;
                float highlight_point = smoothstep(threshold_point, 0.0, dist_point);
                // return highlight_point;
                
                //--------显示网格线高光-----------
                float dist_line = min(d.y,min(d.x, d.z));//距离最近网格线距离，距离越小，越接近整数，采用曼哈顿距离
                // return dist_line;
                //阈值
                float threshold_line = 0.02;
                float highlight_line = smoothstep(threshold_line, 0.0, dist_line);
                // return highlight_line;


                float highlight = max(highlight_point,highlight_line);
                float3 finalColor = lerp(IN.color.rgb, float3(1,1,1), highlight);
                // return float4(IN.color.rgb, 1);

                return float4(finalColor, 1);
            }
            ENDHLSL
        }

        //以下是对应的三个官方pass，自定义Shader不需要这么多变体，最好自己找地方再写一次
        //Here are the corresponding three official passes. Custom Shaders do not require so many variations, it is best to find a place to write them again
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        // UsePass "Universal Render Pipeline/Lit/depthOnly"
        // UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    //使用官方的Diffuse作为FallBack会增加大量变体，可以考虑自定义
    //FallBack "Diffuse"
}