/*
 * 文件名：Patch.shader
 * 功能：计算类似地球的行星表面着色
 * 
 * 参考来源：
 * 原作者：Sebastian Lague
 * 仓库地址：https://github.com/SebLague/Solar-System/tree/Episode_02
 * 协议类型：MIT License
 * 本地修改：复用着色逻辑，增加读取法线、position的适配LOD地形、GPU Instancing相关代码
 * 
 * 本文件遵循MIT协议，保留原作者版权声明，特此标注。
 * 作者（TNTcompiler）：15221714108@163.com
 * 日期：2026-03-09
 */

Shader "Awaken/Patch"
{
    Properties
    {
        _BaseColor ("Main Color", Color) = (1,1,1,1)
        
        [Header(Flat Terrain)]
		_ShoreLow("Shore Low", Color) = (0,0,0,1)
		_ShoreHigh("Shore High", Color) = (0,0,0,1)
		_FlatLowA("Flat Low A", Color) = (0,0,0,1)
		_FlatHighA("Flat High A", Color) = (0,0,0,1)

		_FlatLowB("Flat Low B", Color) = (0,0,0,1)
		_FlatHighB("Flat High B", Color) = (0,0,0,1)

		_FlatColBlend("Colour Blend", Range(0,3)) = 1.5
		_FlatColBlendNoise("Blend Noise", Range(0,1)) = 0.3
		_ShoreHeight("Shore Height", Range(0,0.2)) = 0.05
		_ShoreBlend("Shore Blend", Range(0,0.2)) = 0.03
		_MaxFlatHeight("Max Flat Height", Range(0,1)) = 0.5

		[Header(Steep Terrain)]
		_SteepLow("Steep Colour Low", Color) = (0,0,0,1)
		_SteepHigh("Steep Colour High", Color) = (0,0,0,1)
		_SteepBands("Steep Bands", Range(1, 20)) = 8
		_SteepBandStrength("Band Strength", Range(-1,1)) = 0.5

		[Header(Flat to Steep Transition)]
		_SteepnessThreshold("Steep Threshold", Range(0,1)) = 0.5
		_FlatToSteepBlend("Flat to Steep Blend", Range(0,0.3)) = 0.1
		_FlatToSteepNoise("Flat to Steep Noise", Range(0,0.2)) = 0.1

		[Header(Snowy Poles)]
		[Toggle()]
      _UseSnowyPoles("Use Poles", float) = 0
		_SnowCol("Snow Colour", Color) = (1,1,1,1)
		_SnowLongitude("Snow Longitude", Range(0,1)) = 0.8
		_SnowBlend("Snow Blend", Range(0, 0.2)) = 0.1
		_SnowSpecular("Snow Specular", Range(0,1)) = 1
		_SnowHighlight("Snow Highlight", Range(1,2)) = 1.2
		_SnowNoiseA("Snow Noise A", Range(0,10)) = 5
		_SnowNoiseB("Snow Noise B", Range(0,10)) = 4

		[Header(Noise)]
		[NoScaleOffset] _NoiseTex ("Noise Texture", 2D) = "white" {}
		_NoiseScale("Noise Scale", Float) = 1
		_NoiseScale2("Noise Scale2", Float) = 1

		[Header(Other)]
		_FresnelCol("Fresnel Colour", Color) = (1,1,1,1)
		_FresnelStrengthNear("Fresnel Strength Min", float) = 2
		_FresnelStrengthFar("Fresnel Strength Max", float) = 5
		_FresnelPow("Fresnel Power", float) = 2
		_Glossiness ("Smoothness", Range(0,1)) = 0.5
		_Metallic ("Metallic", Range(0,1)) = 0.0

	

		_TestParams ("Test Params", Vector) = (0,0,0,0)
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

            #include "./Includes/TerrainUtils.cginc"
            #include "./Includes/Triplanar.cginc"
            #include  "./Includes/Math.hlsl"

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

            struct FragInput
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalOS : TEXCOORD2;
                float3 viewDirOS : TEXCOORD3;
                float3 fresnel : TEXCOORD4;
                

                float3 uvw_mesh : TEXCOORD5;
                float4 color : TEXCOORD6;
                // float3 uvw_absolute : TEXCOORD6; //调试用

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            
            //---------------材质属性----------------------
            //（1）常量材质属性，类比inspector里的材质的全局属性，不更新
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                
                float _Radius; //这个参数不直接用来控制网格位置，只是用于着色辅助计算
                
                uint _N_lod0_map; //lod0时高度图的一个patch的一条边被高度图的采样点分割成几份
                uint _LOD0MeshSize_delta_exp; //三角形mesh的一条边被顶点分割为几份，_N_mesh一定是_N_lod0_map的2^若干次方倍
                uint _MaxLOD; //最大的lod层级，最大的lod层级所对应的N_lod就是高度图的N
                // uint lodMaxCountExpInOneFace;
            CBUFFER_END
            //（2）所有实例共享，但每帧更新的属性
            CBUFFER_START(UnityPerFrame)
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
            StructuredBuffer<VertexData> _PositionBuffer;
            StructuredBuffer<NormalData> _NormalBuffer;
            
            //（4）每个patch都不同的属性
            struct patch_data_struct
            {
                //--------树内属性
                uint _LODLayer;//定义当前patch所处的lod层级
                uint _IsTopVertexUp;//定义当前三角形的patch的上顶点是否朝上,1为朝上，0为朝下
                uint2 _PatchPos; //定义当前patch的位置，用一个(u,w)表示,三角形在全局高度图坐标系中的位置
                //-------树外属性
                uint _treeId;
            };
            // UNITY_INSTANCING_BUFFER_START(PerInstance)
            //     UNITY_DEFINE_INSTANCED_PROP(float4, _MainColor)
            // UNITY_INSTANCING_BUFFER_END(PerInstance)
            StructuredBuffer<patch_data_struct> _patchBuffer;

            //（5）行星着色参数--------------
            float4 _TestParams;
		    float4 _FresnelCol;
		    float _FresnelStrengthNear;
		    float _FresnelStrengthFar;
		    float _FresnelPow;
            //-------------材质属性结束----------------------

            //-------------test function---------------
            float4 heightDebugColor(float3 posOS)
            {
                float heightPercent = length(posOS) / _Radius;
                float scale = 300;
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
                return float4(temp2*float3(0,0,0.5) + temp3*float3(1,1,1),1);
            }

            void getOSPositionAndNormal(float2 uv2, patch_data_struct patchData, out float3 posOS,out float3 normalOS)
            {
                uint u_mesh = (uint)round(uv2.x);
                uint w_mesh = (uint)round(uv2.y);
                uint n_mesh = _N_lod0_map * (1 << _LOD0MeshSize_delta_exp);
                uint v_mesh = n_mesh - u_mesh - w_mesh;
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
                float v_absolute = (float)n_maxLOD - uw_absolute.x - uw_absolute.y;

                //---------采样星球位置数据开始，两种方法-------------------
                //（1）新方法，采样三个点，如下图所示，使用中心坐标插值-------
                //   /\----/
                //  /  \  /
                // /----\/
                //当点在左下三角形以内时为第一种情况，在右上三角形以内时为第二种情况
                float2 uw_left_down = floor(uw_absolute);
                float v_left_down = n_maxLOD - uw_left_down.x - uw_left_down.y;
                //判断要采样的网格点在左下还是右上三角形中,v_left_down-1即可得到左下和右上的分界线，用v_left_down-1<0判断边界情况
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
                    float3 posV = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].position;
                    float3 normalV = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].normal;
                    uint2 temp1 = round(sample1);
                    float3 posU = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].position;
                    float3 normalU = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].normal;
                    uint2 temp2 = round(sample2);
                    float3 posW = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp2.y*(n_maxLOD+1)+temp2.x].position;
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
                    float3 posW = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].position;
                    float3 normalW = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].normal;
                    
                    uint2 temp1 = round(sample1);
                    float3 posU = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].position;
                    float3 normalU = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].normal;
                    
                    uint2 temp2 = round(sample2);
                    float3 posV = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp2.y*(n_maxLOD+1)+temp2.x].position;
                    float3 normalV = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp2.y*(n_maxLOD+1)+temp2.x].normal;
                    
                    float u_smooth,v_smooth,w_smooth;
                    u_smooth = ceil(uw_absolute.x)-uw_absolute.x;
                    w_smooth = ceil(uw_absolute.y)-uw_absolute.y;
                    v_smooth = 1 - u_smooth - w_smooth;
                    posOS = posW * w_smooth + posU * u_smooth + posV * v_smooth;
                    normalOS = normalW * w_smooth + normalU * u_smooth + normalV * v_smooth;
                }
            }
            
            FragInput vert (Attributes IN, uint svInstanceID : SV_InstanceID)
            {
                InitIndirectDrawArgs(0);
                
                FragInput OUT;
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
                //---短路结束----------

                //------------------------------------------
                uint u_mesh = (uint)round(IN.uv2.x);
                uint w_mesh = (uint)round(IN.uv2.y);
                uint n_mesh = _N_lod0_map * (1 << _LOD0MeshSize_delta_exp);
                uint v_mesh = n_mesh - u_mesh - w_mesh;

                float3 posOS,normalOS;
                getOSPositionAndNormal(IN.uv2, patchData, posOS, normalOS);

                OUT.uvw_mesh = float3(u_mesh,v_mesh,w_mesh);
                // OUT.positionWS = mul(_ObjectToWorld, float4(posOS,1)).xyz;
                float3 positionWS = mul(_ObjectToWorld, float4(posOS,1)).xyz;
                OUT.positionOS = posOS;
                // OUT.normalWS = normalize((mul(_ObjectToWorld, float4(normalOS, 0)).xyz)); //星球的物体不会有缩放操作，只有旋转和平移，所以可以直接这么勇
                OUT.normalOS = normalOS;
                OUT.positionCS = TransformWorldToHClip(positionWS);
                //---基础变换操作-----
                // VertexPositionInputs positionInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                // VertexNormalInputs normalInputs = GetVertexNormalInputs(IN.normalOS.xyz);
                //OUT.positionCS = TransformObjectToHClip(IN.positionOS);
                // OUT.positionCS = positionInputs.positionCS;
                // OUT.positionWS = positionInputs.positionWS;
                

                //----------------计算颜色---------------
                //根据半径算出当前点是高出半径还是低于半径（算出百分比），然后根据百分比做出等高线，等高线的颜色在低于半径时蓝白交错，高于半径时红白交错
                OUT.color = heightDebugColor(posOS);
                // if(patchData._LODLayer==0)
                // {
                //     OUT.color = float4(1,1,1,1);
                // }
                // if (patchData._LODLayer==1)
                // {
                //     OUT.color = float4(1,0,0,1);
                // }
                // if (patchData._LODLayer==2)
                // {
                //     OUT.color = float4(0,1,0,1);
                // }
                // if (patchData._LODLayer==3)
                // {
                //     OUT.color = float4(0,0,1,1);
                // }
                
                // OUT.color = _BaseColor;

                //-------------------正式行星着色------------------------
                float3 worldPos = mul(_ObjectToWorld, float4(posOS, 1)).xyz;
                float3 bodyWorldCentre = mul(_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
			    float camRadiiFromSurface = (length(bodyWorldCentre - _WorldSpaceCameraPos.xyz) - _Radius) / _Radius;
			    float fresnelT = smoothstep(0,1,camRadiiFromSurface);
			    float3 viewDirWS = normalize(worldPos - _WorldSpaceCameraPos.xyz);
			    float3 normWorld = normalize(mul(_ObjectToWorld, float4(normalOS,0)));
			    float fresStrength = lerp(_FresnelStrengthNear, _FresnelStrengthFar, fresnelT);
			    OUT.fresnel = saturate(fresStrength * pow(1 + dot(viewDirWS, normWorld), _FresnelPow));
// float3 mainLightOS = mul(transpose((float3x3)_ObjectToWorld), GetMainLight().direction);
                OUT.viewDirOS = mul(transpose((float3x3)_ObjectToWorld), normalize(GetCameraPositionWS() - worldPos));
                
                return OUT;
            }

            float calculateMeshLineHighLight(float3 uvw)
            {
                //根据uv离整数的远近判断是否是整数点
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
                // return highlight_point;
                float highlight = max(highlight_point,highlight_line);
                return highlight;
            }

            // Flat terrain:
		    float4 _ShoreLow;
		    float4 _ShoreHigh;

		    float4 _FlatLowA;
		    float4 _FlatHighA;
		    float4 _FlatLowB;
		    float4 _FlatHighB;

		    float _FlatColBlend;
		    float _FlatColBlendNoise;
		    float _ShoreHeight;
		    float _ShoreBlend;
		    float _MaxFlatHeight;

		    // Steep terrain
		    float4 _SteepLow;
		    float4 _SteepHigh;
		    float _SteepBands;
		    float _SteepBandStrength;

		    // Flat to steep transition
		    float _SteepnessThreshold;
		    float _FlatToSteepBlend;
		    float _FlatToSteepNoise;

		    // Snowy poles
		    float _UseSnowyPoles;
		    float3 _SnowCol;
		    float _SnowLongitude;
		    float _SnowBlend;
		    float _SnowSpecular;
		    float _SnowHighlight;
		    float _SnowNoiseA;
		    float _SnowNoiseB;

		    // Other:
		    float _Glossiness;
		    float _Metallic;

		    // sampler2D _NoiseTex;
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);
		    // sampler2D _SnowNormal;
		    float _NoiseScale;
		    float _NoiseScale2;
	    

		    // Height data:
		    float2 heightMinMax;
		    float oceanLevel;
            
            half4 frag (FragInput IN) : SV_Target
            {                
                //GPU Instancing
                UNITY_SETUP_INSTANCE_ID(IN);
                // half4 mainColor = UNITY_ACCESS_INSTANCED_PROP(PerInstance, _MainColor);
                
                //------debug显示三角形内平滑权重场---------
                // //(1)左下三角形
                // float u = IN.uvw_absolute.x-floor(IN.uvw_absolute.x);
                // float w = IN.uvw_absolute.z-floor(IN.uvw_absolute.z);
                // float v = 1 - u - w;
                // // return u;
                // // return w;
                // // return v;
                // //(2)右上三角形
                // float u_ = ceil(IN.uvw_absolute.x)-IN.uvw_absolute.x;
                // float w_ = ceil(IN.uvw_absolute.z)-IN.uvw_absolute.z;
                // float v_ = 1 - u_ - w_;
                // // return u;
                // // return w;
                // // return v_;
                //------debug显示结束-----------------

                //------------------------计算网格高光相关---------------------------
                //根据uv离整数的远近判断是否是整数点
                float highlight = calculateMeshLineHighLight(IN.uvw_mesh);
                //-----------------------END计算网格高光END------------------------------

                //------------------------Bling-Phong----------------------
                //diffuse
                float3 mainLightOS = mul(transpose((float3x3)_ObjectToWorld), GetMainLight().direction);
                float3 diffuse = (dot(IN.normalOS, mainLightOS) * 0.5 + 0.5) * float3(0.5,0.5,0.5);
                //specular
                float3 specular = pow(max(0,dot(IN.viewDirOS,reflect(-mainLightOS,IN.normalOS))),5) * float3(0,0.5,0.7);
                // float3 specular = pow(max(0,dot(IN.normalWS, (GetMainLight().direction+IN.viewDirWS)*0.5)),10) * float3(0,0.5,0.7);
                // return float4(IN.viewDirWS,1);
                float3 baseColor;
                baseColor=/*IN.color.rgb * 0.1 +*/ diffuse * 0.7 + specular * 0.3;
                // return float4(baseColor,1);

                // highlight=0;
                float3 finalColor = lerp(baseColor, float3(1,1,1), highlight);
                // return float4(IN.color.rgb, 1);
                // finalColor = lerp(IN.color, float3(1,1,1), highlight);
				// return float4(finalColor,1);
                //--------------------------星球PBR-------------------------
            	float4 terrainData = float4(0.5,0.3,0.1,0.5);
                // 1. 计算陡峭度: 0 where totally flat, 1 at max steepness
				float3 sphereNormal = normalize(IN.positionOS);
				float steepness = 1 - dot (sphereNormal, IN.normalOS);
				steepness = remap01(steepness, 0, 0.65);

				// 2. 计算高度
				float terrainHeight = length(IN.positionOS)/_Radius;
				float shoreHeight = lerp(heightMinMax.x, 1, oceanLevel);
				float aboveShoreHeight01 = remap01(terrainHeight, shoreHeight, heightMinMax.y);
				float flatHeight01 = remap01(aboveShoreHeight01, 0, _MaxFlatHeight);

				// 3. 采样噪声texture at two different scales
				float4 texNoise = triplanar(IN.positionOS, IN.normalOS, _NoiseScale, _NoiseTex, sampler_NoiseTex);
				float4 texNoise2 = triplanar(IN.positionOS, IN.normalOS, _NoiseScale2, _NoiseTex, sampler_NoiseTex);

				// Flat terrain colour A and B
				float flatColBlendWeight = Blend(0, _FlatColBlend, (flatHeight01-.5) + (texNoise.b - 0.5) * _FlatColBlendNoise);
				float3 flatTerrainColA = lerp(_FlatLowA, _FlatHighA, flatColBlendWeight);
				flatTerrainColA = lerp(flatTerrainColA, (_FlatLowA + _FlatHighA) / 2, texNoise.a);
				float3 flatTerrainColB = lerp(_FlatLowB, _FlatHighB, flatColBlendWeight);
				flatTerrainColB = lerp(flatTerrainColB, (_FlatLowB + _FlatHighB) / 2, texNoise.a);

				// Biome
				float biomeWeight = Blend(_TestParams.x, _TestParams.y,terrainData.x);
				biomeWeight = Blend(0, _TestParams.z, IN.positionOS.x + terrainData.x * _TestParams.x + terrainData.y * _TestParams.y);
				float3 flatTerrainCol = lerp(flatTerrainColA, flatTerrainColB, biomeWeight);

				// Shore
				float shoreBlendWeight = 1-Blend(_ShoreHeight, _ShoreBlend, flatHeight01);
				float4 shoreCol = lerp(_ShoreLow, _ShoreHigh, remap01(aboveShoreHeight01, 0, _ShoreHeight));
				shoreCol = lerp(shoreCol, (_ShoreLow + _ShoreHigh) / 2, texNoise.g);
				flatTerrainCol = lerp(flatTerrainCol, shoreCol, shoreBlendWeight);

				// Steep terrain colour
				float3 sphereTangent = normalize(float3(-sphereNormal.z, 0, sphereNormal.x));
				float3 normalTangent = normalize(IN.normalOS - sphereNormal * dot(IN.normalOS, sphereNormal));
				float banding = dot(sphereTangent, normalTangent) * .5 + .5;
				banding = (int)(banding * (_SteepBands + 1)) / _SteepBands;
				banding = (abs(banding - 0.5) * 2 - 0.5) * _SteepBandStrength;
				float3 steepTerrainCol = lerp(_SteepLow, _SteepHigh, aboveShoreHeight01 + banding);
				
				// Flat to steep colour transition
				float flatBlendNoise = (texNoise2.r - 0.5) * _FlatToSteepNoise;
				float flatStrength = 1 - Blend(_SteepnessThreshold + flatBlendNoise, _FlatToSteepBlend, steepness);
				float flatHeightFalloff = 1 - Blend(_MaxFlatHeight + flatBlendNoise, _FlatToSteepBlend, aboveShoreHeight01);
				flatStrength *= flatHeightFalloff;
				
				// Snowy poles
				float3 snowCol = 0;
				float snowWeight = 0;
				float snowLineNoise = terrainData.y * _SnowNoiseA * 0.01 + (texNoise.b-0.5) * _SnowNoiseB * 0.01;
				snowWeight = Blend(_SnowLongitude, _SnowBlend, abs(IN.positionOS.y + snowLineNoise)) * _UseSnowyPoles;
				float snowSpeckle = 1 - texNoise2.g * 0.5 * 0.1;
				snowCol = _SnowCol * lerp (1, _SnowHighlight, aboveShoreHeight01 + banding) * snowSpeckle;

				// Set surface colour
				float3 compositeCol = lerp(steepTerrainCol, flatTerrainCol, flatStrength);
				compositeCol = lerp(compositeCol, snowCol, snowWeight);
				compositeCol = lerp(compositeCol, _FresnelCol, IN.fresnel);
				// o.Albedo = compositeCol;

				// Glossiness
				float glossiness = dot(compositeCol, 1) / 3 * _Glossiness;
				glossiness = max(glossiness, snowWeight * _SnowSpecular);
				// o.Smoothness = glossiness;
				// o.Metallic = _Metallic;

            	//构建PBR结构体------------------
            	float3 normalWS = normalize((mul(_ObjectToWorld, float4(IN.normalOS, 0)).xyz));
            	float3 positionWS = mul(_ObjectToWorld, float4(IN.positionOS,1)).xyz;
            	float3 viewDirWS = normalize(positionWS - _WorldSpaceCameraPos.xyz);
            	SurfaceData surfaceData=(SurfaceData)0;
                surfaceData.albedo = compositeCol/*float4(1,0,0,1)*/;
                // surfaceData.normalTS = normalWS; //这里有问题
            	surfaceData.normalTS = float3(0,0,1);
                surfaceData.metallic = _Metallic;
                surfaceData.smoothness = glossiness;
                surfaceData.occlusion = 1.0;
                surfaceData.emission = 0;
                surfaceData.alpha = 1.0;
            	
				surfaceData.specular= float3(1,1,1);

                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);

                // 计算最终光照
                half4 PBRColor = UniversalFragmentPBR(inputData, surfaceData);
            	// PBRColor *=4;
            	return PBRColor;
                //-----------------星球PBR结束---------------------------------
            }
            ENDHLSL
        }

        //以下是对应的三个官方pass，自定义Shader不需要这么多变体，最好自己找地方再写一次
        //Here are the corresponding three official passes. Custom Shaders do not require so many variations, it is best to find a place to write them again
        //

//        UsePass "Universal Render Pipeline/Lit/ShadowCaster"

        // UsePass "Universal Render Pipeline/Lit/DepthNormals"
        Pass
        {
            Name "DepthOnly"
            Tags
            {
                "LightMode" = "DepthOnly"
            }

            // -------------------------------------
            // Render State Commands
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5

            // -------------------------------------
            // #pragma vertex vert
            // #pragma fragment frag
            // // -------------------------------------
            // #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"

            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            // -------------------------------------
            // Includes
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitDepthNormalsPass.hlsl"
            
            #pragma multi_compile_instancing
            #define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
            #include "UnityIndirect.cginc"
            
            #define INSTANCING_ON
            
            struct VertInput
            {
                float4 positionOS : POSITION;
                float2 uv2 : TEXCOORD2;
                uint vertexId : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct FragInput
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            //---------------材质属性----------------------
            //（1）常量材质属性，类比inspector里的材质的全局属性，不更新
            CBUFFER_START(UnityPerMaterial)
                float _Radius; //这个参数不直接用来控制网格位置，只是用于着色辅助计算
                
                uint _N_lod0_map; //lod0时高度图的一个patch的一条边被高度图的采样点分割成几份
                uint _LOD0MeshSize_delta_exp; //三角形mesh的一条边被顶点分割为几份，_N_mesh一定是_N_lod0_map的2^若干次方倍
                uint _MaxLOD; //最大的lod层级，最大的lod层级所对应的N_lod就是高度图的N
                // uint lodMaxCountExpInOneFace;
            CBUFFER_END
            //（2）所有实例共享，但每帧更新的属性
            CBUFFER_START(UnityPerFrame)
                float4x4 _ObjectToWorld;
            CBUFFER_END
            //（3）一个lodMax块三角形内共享，但20个面不同的属性
            struct VertexData
            {
                float3 position;
            };
            StructuredBuffer<VertexData> _PositionBuffer;
            
            //（4）每个patch都不同的属性
            struct patch_data_struct
            {
                //--------树内属性
                uint _LODLayer;//定义当前patch所处的lod层级
                uint _IsTopVertexUp;//定义当前三角形的patch的上顶点是否朝上,1为朝上，0为朝下
                uint2 _PatchPos; //定义当前patch的位置，用一个(u,w)表示,三角形在全局高度图坐标系中的位置
                //-------树外属性
                uint _treeId;
            };
            // UNITY_INSTANCING_BUFFER_START(PerInstance)
            //     UNITY_DEFINE_INSTANCED_PROP(float4, _MainColor)
            // UNITY_INSTANCING_BUFFER_END(PerInstance)
            
            StructuredBuffer<patch_data_struct> _patchBuffer;
            //-------------材质属性结束----------------------

            void getOSPosition(float2 uv2, patch_data_struct patchData, out float3 posOS)
            {
                uint u_mesh = (uint)round(uv2.x);
                uint w_mesh = (uint)round(uv2.y);
                uint n_mesh = _N_lod0_map * (1 << _LOD0MeshSize_delta_exp);
                uint v_mesh = n_mesh - u_mesh - w_mesh;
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
                float v_absolute = (float)n_maxLOD - uw_absolute.x - uw_absolute.y;

                //---------采样星球位置数据开始，两种方法-------------------
                //（1）新方法，采样三个点，如下图所示，使用中心坐标插值-------
                //   /\----/
                //  /  \  /
                // /----\/
                //当点在左下三角形以内时为第一种情况，在右上三角形以内时为第二种情况
                float2 uw_left_down = floor(uw_absolute);
                float v_left_down = n_maxLOD - uw_left_down.x - uw_left_down.y;
                //判断要采样的网格点在左下还是右上三角形中,v_left_down-1即可得到左下和右上的分界线，用v_left_down-1<0判断边界情况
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
                    float3 posV = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].position;
                    uint2 temp1 = round(sample1);
                    float3 posU = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].position;
                    uint2 temp2 = round(sample2);
                    float3 posW = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp2.y*(n_maxLOD+1)+temp2.x].position;
                    
                    float u_smooth,v_smooth,w_smooth;
                    u_smooth = uw_absolute.x-floor(uw_absolute.x);
                    w_smooth = uw_absolute.y-floor(uw_absolute.y);
                    v_smooth = 1 - u_smooth - w_smooth;
                    posOS = posV * v_smooth + posU * u_smooth + posW * w_smooth;
                }
                else
                {//在右上三角形中，采样三个点，分别是uw_left_down+float2(1,0),uw_left_down+float2(0,1),uw_left_down+float2(1,1)
                    float2 sample0 = uw_left_down + float2(1,0);
                    float2 sample1 = uw_left_down + float2(0,1);
                    float2 sample2 = uw_left_down + float2(1,1);
                
                    uint2 temp0 = round(sample0);
                    float3 posW = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].position;
                    
                    uint2 temp1 = round(sample1);
                    float3 posU = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].position;
                    
                    uint2 temp2 = round(sample2);
                    float3 posV = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp2.y*(n_maxLOD+1)+temp2.x].position;
                    
                    float u_smooth,v_smooth,w_smooth;
                    u_smooth = ceil(uw_absolute.x)-uw_absolute.x;
                    w_smooth = ceil(uw_absolute.y)-uw_absolute.y;
                    v_smooth = 1 - u_smooth - w_smooth;
                    posOS = posW * w_smooth + posU * u_smooth + posV * v_smooth;
                }
            }
            
            FragInput vert(VertInput IN, uint svInstanceID : SV_InstanceID)
            {
                InitIndirectDrawArgs(0);
                
                FragInput OUT = (FragInput)0;
                //GPU Instancing
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                //得到instanceID
                uint instanceID;
                instanceID = GetIndirectInstanceID(svInstanceID);
                
                //根据instanceId，得到当前实例的patch
                patch_data_struct patchData;
                patchData=_patchBuffer[instanceID];
                
                float3 posOS;
                getOSPosition(IN.uv2, patchData, posOS);
                
                float3 positionWS = mul(_ObjectToWorld, float4(posOS,1)).xyz;
                OUT.positionCS = TransformWorldToHClip(positionWS);
                
                return OUT;
            }
            
            half frag(FragInput input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
            
                return input.positionCS.z;
            }
            
            ENDHLSL
        }        


        // UsePass "Universal Render Pipeline/Lit/depthOnly"
        Pass
        {
            Name "DepthNormal"
            Tags
            {
                "LightMode" = "DepthNormals"
            }

            // -------------------------------------
            // Render State Commands
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5

            // -------------------------------------
            // #pragma vertex vert
            // #pragma fragment frag
            // // -------------------------------------
            #pragma vertex vertDepthNormal
            #pragma fragment fragDepthNormal
            // -------------------------------------
            // Includes
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"
            // #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitDepthNormalsPass.hlsl"
            
            #pragma multi_compile_instancing
            #define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
            #include "UnityIndirect.cginc"
            
            #define INSTANCING_ON
            
            struct VertInput
            {
                float4 positionOS : POSITION;
                float2 uv2 : TEXCOORD2;
                uint vertexId : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct FragInput
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            //---------------材质属性----------------------
            //（1）常量材质属性，类比inspector里的材质的全局属性，不更新
            CBUFFER_START(UnityPerMaterial)
                float _Radius; //这个参数不直接用来控制网格位置，只是用于着色辅助计算
                
                uint _N_lod0_map; //lod0时高度图的一个patch的一条边被高度图的采样点分割成几份
                uint _LOD0MeshSize_delta_exp; //三角形mesh的一条边被顶点分割为几份，_N_mesh一定是_N_lod0_map的2^若干次方倍
                uint _MaxLOD; //最大的lod层级，最大的lod层级所对应的N_lod就是高度图的N
                // uint lodMaxCountExpInOneFace;
            CBUFFER_END
            //（2）所有实例共享，但每帧更新的属性
            CBUFFER_START(UnityPerFrame)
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
            StructuredBuffer<VertexData> _PositionBuffer;
            StructuredBuffer<NormalData> _NormalBuffer;
            
            //（4）每个patch都不同的属性
            struct patch_data_struct
            {
                //--------树内属性
                uint _LODLayer;//定义当前patch所处的lod层级
                uint _IsTopVertexUp;//定义当前三角形的patch的上顶点是否朝上,1为朝上，0为朝下
                uint2 _PatchPos; //定义当前patch的位置，用一个(u,w)表示,三角形在全局高度图坐标系中的位置
                //-------树外属性
                uint _treeId;
            };
            // UNITY_INSTANCING_BUFFER_START(PerInstance)
            //     UNITY_DEFINE_INSTANCED_PROP(float4, _MainColor)
            // UNITY_INSTANCING_BUFFER_END(PerInstance)
            
            StructuredBuffer<patch_data_struct> _patchBuffer;
            //-------------材质属性结束----------------------

            void getOSPositionAndNormal(float2 uv2, patch_data_struct patchData, out float3 posOS,out float3 normalOS)
            {
                uint u_mesh = (uint)round(uv2.x);
                uint w_mesh = (uint)round(uv2.y);
                uint n_mesh = _N_lod0_map * (1 << _LOD0MeshSize_delta_exp);
                uint v_mesh = n_mesh - u_mesh - w_mesh;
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
                float v_absolute = (float)n_maxLOD - uw_absolute.x - uw_absolute.y;

                //---------采样星球位置数据开始，两种方法-------------------
                //（1）新方法，采样三个点，如下图所示，使用中心坐标插值-------
                //   /\----/
                //  /  \  /
                // /----\/
                //当点在左下三角形以内时为第一种情况，在右上三角形以内时为第二种情况
                float2 uw_left_down = floor(uw_absolute);
                float v_left_down = n_maxLOD - uw_left_down.x - uw_left_down.y;
                //判断要采样的网格点在左下还是右上三角形中,v_left_down-1即可得到左下和右上的分界线，用v_left_down-1<0判断边界情况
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
                    float3 posV = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].position;
                    float3 normalV = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].normal;
                    uint2 temp1 = round(sample1);
                    float3 posU = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].position;
                    float3 normalU = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].normal;
                    uint2 temp2 = round(sample2);
                    float3 posW = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp2.y*(n_maxLOD+1)+temp2.x].position;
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
                    float3 posW = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].position;
                    float3 normalW = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp0.y*(n_maxLOD+1)+temp0.x].normal;
                    
                    uint2 temp1 = round(sample1);
                    float3 posU = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].position;
                    float3 normalU = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp1.y*(n_maxLOD+1)+temp1.x].normal;
                    
                    uint2 temp2 = round(sample2);
                    float3 posV = _PositionBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp2.y*(n_maxLOD+1)+temp2.x].position;
                    float3 normalV = _NormalBuffer[patchData._treeId * (n_maxLOD+1) * (n_maxLOD+1) + temp2.y*(n_maxLOD+1)+temp2.x].normal;
                    
                    float u_smooth,v_smooth,w_smooth;
                    u_smooth = ceil(uw_absolute.x)-uw_absolute.x;
                    w_smooth = ceil(uw_absolute.y)-uw_absolute.y;
                    v_smooth = 1 - u_smooth - w_smooth;
                    posOS = posW * w_smooth + posU * u_smooth + posV * v_smooth;
                    normalOS = normalW * w_smooth + normalU * u_smooth + normalV * v_smooth;
                }
            }
            
            FragInput vertDepthNormal(VertInput IN, uint svInstanceID : SV_InstanceID)
            {
                InitIndirectDrawArgs(0);
                
                FragInput OUT = (FragInput)0;
                //GPU Instancing
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                //得到instanceID
                uint instanceID;
                instanceID = GetIndirectInstanceID(svInstanceID);
                
                //根据instanceId，得到当前实例的patch
                patch_data_struct patchData;
                patchData=_patchBuffer[instanceID];

                float3 posOS,normalOS;
                getOSPositionAndNormal(IN.uv2, patchData, posOS, normalOS);
                
                float3 positionWS = mul(_ObjectToWorld, float4(posOS,1)).xyz;
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = mul(_ObjectToWorld, float4(normalOS,0)).xyz;
                
                return OUT;
            }
            
            void fragDepthNormal(FragInput input, out half4 outNormalWS : SV_Target0)
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                outNormalWS = half4(normalWS, 0.0);
                // outNormalWS = half4(0,0,1,0);
            }
            
            ENDHLSL
        }

    }
    //使用官方的Diffuse作为FallBack会增加大量变体，可以考虑自定义
    //FallBack "Diffuse"
}