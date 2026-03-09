Shader "Awaken/Patch_1DBuffer"
{
    Properties
    {
        _BaseColor ("Main Color", Color) = (1,1,1,1)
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
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #include "../Includes/TerrainUtils.cginc"

            //GPU Instancing 和SRP Batcher冲突 根据需要确定是否开启
            //GPU Installing and SRP Batcher conflict, determine whether to enable as needed
            // #pragma instancing_options procedural:setup
             #pragma multi_compile_instancing
             // #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/UnityInstancing.hlsl"

            #define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
            #include "UnityIndirect.cginc"
            
            #define INSTANCING_ON
            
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
                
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

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            
            //---------------材质属性----------------------
            //（1）常量材质属性，类比inspector里的材质的全局属性，不更新
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                
                float _Radius; //这个参数不直接用来控制网格位置，只是用于着色辅助计算
                // uint _TargetIdx_mesh;
                // uint _TargetU_mesh;
                // uint _TargetW_mesh;
                
                uint _N_lod0_map; //lod0时高度图的一个patch的一条边被高度图的采样点分割成几份
                uint _LOD0MeshSize_delta_exp; //三角形mesh的一条边被顶点分割为几份，_N_mesh一定是_N_lod0_map的2^若干次方倍
                uint _MaxLOD; //最大的lod层级，最大的lod层级所对应的N_lod就是高度图的N
                // uint lodMaxCountExpInOneFace;
                uint _xStackCount;
                uint _yStackCount;
            CBUFFER_END
            //（2）所有实例共享，但每帧更新的属性
            CBUFFER_START(UnityPerFrame)
                // float3 _CameraWorldPos;
                float4x4 _ObjectToWorld;
            CBUFFER_END
            //（3）一个lodMax块三角形内共享，但20个面不同的属性
            struct VertexData
            {
                float3 position;
            };
            struct NormalData
            {
                float3 normal;
            };
            StructuredBuffer<VertexData> _VertexBuffer;
            StructuredBuffer<NormalData> _NormalBuffer;
            
            // TEXTURE2D(_PositionTex);
            // SAMPLER(sampler_PositionTex);
            // TEXTURE2D_ARRAY(_PositionTexArray);
            // SAMPLER(sampler_PositionTexArray);
            //（4）每个patch都不同的属性
            struct patch_data_struct
            {
                //--------树内属性
                //定义当前patch所处的lod层级
                uint _LODLayer;
                //定义当前三角形的patch的上顶点是否朝上,1为朝上，0为朝下
                uint _IsTopVertexUp;
                //定义当前patch的位置，用一个(u,w)表示
                uint2 _PatchPos; //三角形在全局高度图坐标系中的位置
                //-------树外属性
                uint _treeId;
            };
            // UNITY_INSTANCING_BUFFER_START(PerInstance)
            //     UNITY_DEFINE_INSTANCED_PROP(float4, _MainColor)
            // UNITY_INSTANCING_BUFFER_END(PerInstance)
            
            StructuredBuffer<patch_data_struct> _patchBuffer;
            //-------------材质属性结束----------------------
            
            Varings vert (Attributes IN, uint svInstanceID : SV_InstanceID)
            {
                InitIndirectDrawArgs(0);
                
                Varings OUT;
                //GPU Instancing
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                //得到instanceID
                uint instanceID;
                instanceID = GetIndirectInstanceID(svInstanceID);
                // #ifdef INSTANCING_ON
                //     patchData=_patchBuffer[IN.instanceID];
                // #else
                //     patchData._LODLayer=_MaxLOD;
                //     patchData._IsTopVertexUp = 1;
                //     patchData._PatchPos = uint2(0,0);
                //     patchData.treeId=0;
                // #endif
                // #ifdef INSTANCING_ON
                //     instanceID = IN.instanceID;
                // #else
                //     instanceID = 30;
                // #endif
                
                //根据instanceId，得到当前实例的patch
                patch_data_struct patchData;
                patchData=_patchBuffer[instanceID];

                //------Debug短路-------
                // OUT.positionWS=float3(3,0,0);
                // OUT.positionWS+= float3(IN.instanceID,0,0); //debug,根据instanceID，输出不同的位置
                // OUT.positionWS+=IN.positionOS.xyz;
                // OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                //
                // if (patchData._PatchPos.y>=2)
                //     OUT.color = float4(1,0,0,1);
                // else
                // {
                //     OUT.color=float4(0,0.1,0.7,1);
                // }
                // // if (patchData._IsTopVertexUp!=0)
                // //     OUT.color = float4(1,0,0,1);
                // // else
                // // {
                // //     OUT.color=float4(0,0.1,0.7,1);
                // // }
                // if (patchData.treeId==0)
                // {
                //     OUT.color = float4(1,0,0,1);
                // }else
                // {
                //     OUT.color=float4(0,0.1,0.7,1);
                // }
                // 根据instanceID,从绿色到蓝色之间插值
                // float t = instanceID / GetIndirectInstanceCount();
                // float t = (float)instanceID / 8;
                // float4 red = float4(1,0,0,1);
                // float4 blue = float4(0,0,1,1);
                // OUT.color = lerp(red,blue,t);
                // float t = float(instanceID);
                // if(t>7.5&&t<8.5){
                //     OUT.color = float4(1,0,0,1);
                // }else{
                //     OUT.color = float4(0,0,1,1);
                // }

                // return OUT;//暂时短路debug
                //---短路结束----------
                
                

 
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

                uint n_maxLOD = (_N_lod0_map << _MaxLOD);
                float2 uw_relative,uw_absolute;
                uw_relative = float2(u_relative,w_relative);
                float scale_lod = 1<<patchData._LODLayer;
                if(patchData._IsTopVertexUp != 0)
                {//朝上，方向和绝对重心坐标一样
                    uw_absolute = uw_relative * scale_lod + float2(patchData._PatchPos.x, patchData._PatchPos.y);
                }
                else{
                    //朝下，方向和绝对重心坐标相反
                    uw_absolute = -uw_relative * scale_lod + float2(patchData._PatchPos.x, patchData._PatchPos.y);
                }
                uw_absolute = max(0, uw_absolute);//防止浮点误差导致floor操作导致这个坐标小于0
                float v_absolute = (float)n_maxLOD - uw_absolute.x - uw_absolute.y; OUT.uvw_absolute = float3(uw_absolute.x,v_absolute, uw_absolute.y);
                // float3 uvw_absolute = float3(uw_absolute.x, (float)n_maxLOD - uw_absolute.x - uw_absolute.y, uw_absolute.y);
                
                

                //---------采样星球位置数据开始，两种方法-------------------
                //（1）新方法，采样三个点，如下图所示，使用中心坐标插值-------
                //   /\----/
                //  /  \  /
                // /----\/
                //当点在左下三角形以内时为第一种情况，在右上三角形以内时为第二种情况
                float2 uw_left_down = floor(uw_absolute);
                float v_left_down = n_maxLOD - uw_left_down.x - uw_left_down.y;
                //判断要采样的网格点在左下还是右上三角形中,v_left_down-1即可得到左下和右上的分界线，用v_left_down-1<0判断边界情况
                float3 posOS,normalOS;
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
                    
                    uint2 temp0 = round(sample0);
                    float3 posV = _VertexBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].position;
                    float3 normalV = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].normal;
                    uint2 temp1 = round(sample1);
                    float3 posU = _VertexBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].position;
                    float3 normalU = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].normal;
                    uint2 temp2 = round(sample2);
                    float3 posW = _VertexBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp2.y*(n_maxLOD+1)+temp2.x].position;
                    float3 normalW = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp2.y*(n_maxLOD+1)+temp2.x].normal;
                    
                    float u_smooth,v_smooth,w_smooth;
                    u_smooth = uw_absolute.x-floor(uw_absolute.x);
                    w_smooth = uw_absolute.y-floor(uw_absolute.y);
                    v_smooth = 1 - u_smooth - w_smooth;
                    posOS = posV * v_smooth + posU * u_smooth + posW * w_smooth;
                    normalOS = normalV * v_smooth + normalU * u_smooth + normalW * w_smooth;
                }
                else
                {//在右上三角形中，采样三个点，分别是uw_left_down+float2(1,0),uw_left_down+float2(0,1),uw_left_down+float2(1,1)
                    float2 sample0 = uw_left_down + float2(1,0);
                    float2 sample1 = uw_left_down + float2(0,1);
                    float2 sample2 = uw_left_down + float2(1,1);
                
                    uint2 temp0 = round(sample0);
                    float3 posW = _VertexBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].position;
                    float3 normalW = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].normal;
                    
                    uint2 temp1 = round(sample1);
                    float3 posU = _VertexBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].position;
                    float3 normalU = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].normal;
                    
                    uint2 temp2 = round(sample2);
                    float3 posV = _VertexBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp2.y*(n_maxLOD+1)+temp2.x].position;
                    float3 normalV = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp2.y*(n_maxLOD+1)+temp2.x].normal;
                    
                    float u_smooth,v_smooth,w_smooth;
                    u_smooth = ceil(uw_absolute.x)-uw_absolute.x;
                    w_smooth = ceil(uw_absolute.y)-uw_absolute.y;
                    v_smooth = 1 - u_smooth - w_smooth;
                    posOS = posW * w_smooth + posU * u_smooth + posV * v_smooth;
                    normalOS = normalW * w_smooth + normalU * u_smooth + normalV * v_smooth;
                }

                // //（2）旧的采样方法，只采样一个点，容易在边界处产生不连续的问题--------
                // //转化为uv坐标
                // float2 uv = (uw_absolute+sampleOffset)/float2((n_maxLOD+1)*_xStackCount,(n_maxLOD+1)*_yStackCount);
                // //对uv进行半像素偏移，数据贴图必须这么做，因为像素和纹素中心对齐，而采样是在纹素中心进行的
                // uv += texel_size*0.5;
                // float3 posOS = SAMPLE_TEXTURE2D_LOD(
                //     _PositionTex,
                //     sampler_PositionTex,
                //     uv,
                //     0
                // ).xyz;
                

                OUT.positionWS = mul(_ObjectToWorld, float4(posOS,1)).xyz;
                OUT.normalWS = normalize((mul(_ObjectToWorld, float4(normalOS, 0)).xyz)); //星球的物体不会有缩放操作，只有旋转和平移，所以可以直接这么勇
                // OUT.positionWS+=IN.positionOS;
                // float offset = (float)instanceID;
                // OUT.positionWS += float3(0,offset*0.2,0);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                //---基础变换操作-----
                // VertexPositionInputs positionInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                // VertexNormalInputs normalInputs = GetVertexNormalInputs(IN.normalOS.xyz);
                //OUT.positionCS = TransformObjectToHClip(IN.positionOS);
                // OUT.positionCS = positionInputs.positionCS;
                // OUT.positionWS = positionInputs.positionWS;
                OUT.viewDirWS = normalize(GetCameraPositionWS() - OUT.positionWS);

                //根据半径算出当前点是高出半径还是低于半径（算出百分比），然后根据百分比做出等高线，等高线的颜色在低于半径时蓝白交错，高于半径时红白交错
                float heightPercent = length(posOS) / _Radius;
                float scale =300;
                // if(heightPercent < 1)
                // {
                //     //低于半径，蓝白交错
                //     float temp0 = abs(heightPercent-1)*scale;
                //     float temp1 = frac(temp0);
                //     float temp2 = step(0.5,temp1);//如果temp1大于0.5，那么temp2为1，否则为0
                //     float temp3 = step(temp1,0.5);//如果temp1小于0.5，那么temp3为1，否则为0
                //     //使用temp2和temp3混合蓝色和白色
                //     OUT.color = temp2*float4(0,0,0.5,1) + temp3*float4(1,1,1,1);
                // }
                // else
                // {
                //     //高于半径，红白交错
                //     float temp0 = abs(heightPercent-1)*scale;
                //     float temp1 = frac(temp0);
                //     float temp2 = step(0.5,temp1);//如果temp1大于0.5，那么temp2为1，否则为0
                //     float temp3 = step(temp1,0.5);//如果temp1小于0.5，那么temp3为1，否则为0
                //     //使用temp2和temp3混合红色和白色
                //     OUT.color = temp2*float4(1,0,0,1) + temp3*float4(1,1,1,1);
                // }
                float temp0 = abs(heightPercent-1)*scale;
                float temp1 = frac(temp0);
                float temp2 = step(0.5,temp1);//如果temp1大于0.5，那么temp2为1，否则为0
                float temp3 = step(temp1,0.5);//如果temp1小于0.5，那么temp3为1，否则为0
                //使用temp2和temp3混合蓝色和白色
                OUT.color = float4(temp2*float3(0,0,0.5) + temp3*float3(1,1,1),1);

                // if(patchData._IsTopVertexUp != 0)
                // {
                //     //朝上，方向和绝对重心坐标一样
                //     OUT.color = float4(0,0,1,1);
                // }
                
                // OUT.color = _BaseColor;
                return OUT;
            }

            half4 frag (Varings IN) : SV_Target
            {
                //debug直接输出白色
                return float4(1,1,1,1);//暂时短路debug
                // return IN.color;
                
                //GPU Instancing
                UNITY_SETUP_INSTANCE_ID(IN);
                // half4 mainColor = UNITY_ACCESS_INSTANCED_PROP(PerInstance, _MainColor);

                
                //------debug显示三角形内平滑权重场---------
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
                //------debug显示结束-----------------
                

                //------------------------计算网格高光相关---------------------------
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
                //-----------------------END计算网格高光END------------------------------

                //Bling-Phong
                //diffuse
                float3 diffuse = (dot(IN.normalWS,GetMainLight().direction) * 0.5 + 0.5)*float3(0.5,0.5,0.5);
                //specular
                float3 specular = pow(max(0,dot(IN.viewDirWS,reflect(-GetMainLight().direction,IN.normalWS))),5) * float3(0,0.5,0.7);
                // float3 specular = pow(max(0,dot(IN.normalWS, (GetMainLight().direction+IN.viewDirWS)*0.5)),10) * float3(0,0.5,0.7);
                // return float4(IN.viewDirWS,1);
                float3 baseColor;
                baseColor=/*IN.color.rgb * 0.1 +*/ diffuse * 1 + specular * 5;
                // return float4(baseColor,1);

                // highlight=0;
                float3 finalColor = lerp(baseColor, float3(1,1,1), highlight);
                // return float4(IN.color.rgb, 1);

                return float4(finalColor, 1);
            }
            ENDHLSL
        }

        //以下是对应的三个官方pass，自定义Shader不需要这么多变体，最好自己找地方再写一次
        //Here are the corresponding three official passes. Custom Shaders do not require so many variations, it is best to find a place to write them again
//        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        // UsePass "Universal Render Pipeline/Lit/depthOnly"
        // UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    //使用官方的Diffuse作为FallBack会增加大量变体，可以考虑自定义
    //FallBack "Diffuse"
}