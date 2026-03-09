/*
 * 文件名：EarthLikeAtmosphere.shader
 * 功能：实现大气效果
 * 
 * 参考来源：
 * 原作者：Sebastian Lague
 * 仓库地址：https://github.com/SebLague/Solar-System/tree/Episode_02
 * 协议类型：MIT License
 * 本地修改：改为URP的HLSL版本
 * 
 * 本文件遵循MIT协议，保留原作者版权声明，特此标注。
 * 作者（TNTcompiler）：15221714108@163.com
 * 日期：2026-03-09
 */

Shader "Awaken/EarthLike/Atmosphere"
{
    Properties
    {
        
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Name "Atmosphere"
            
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "./Includes/Math.cginc"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/core.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct VertexInput
            {
                uint vertexID : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VertexOutput
            {
                float4 positionCS : SV_POSITION;
                float2 uv   : TEXCOORD0;
            	float3 viewVectorWS : TEXCOORD1;
            };
            
            // 后处理输入纹理，URP中Blitter会自动将源纹理绑定到_MainTex
            // TEXTURE2D(_MainTex);
            // SAMPLER(sampler_MainTex);
            TEXTURE2D(_BlitTexture);
            SAMPLER(sampler_BlitTexture);
            TEXTURE2D(_BlueNoise);
            SAMPLER(sampler_BlueNoise);
			TEXTURE2D(_BakedOpticalDepth);
			SAMPLER(sampler_BakedOpticalDepth);
			float4 params;

			float3 dirToSun;

			float3 planetCentre;
			float atmosphereRadius;
			float oceanRadius;
			float planetRadius;

			// Paramaters
			int numInScatteringPoints;
			int numOpticalDepthPoints;
			float intensity;
			float4 scatteringCoefficients;
			float ditherStrength;
			float ditherScale;
			float densityFalloff;
            
            VertexOutput vert (VertexInput input)
            {
                VertexOutput output;
                UNITY_SETUP_INSTANCE_ID(input);

                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
				// float2 ndc = output.uv * 2 - 1;// 步骤 A：UV 转 NDC ([-1, 1] 空间)
    //         	float4 viewVec = mul(UNITY_MATRIX_I_P, float4(ndc, 0.0, 1.0)); // 步骤 B：NDC → 视图空间
    //         	output.viewVectorWS = mul((float3x3)UNITY_MATRIX_I_V, viewVec.xyz);
				float3 viewVector = mul(unity_CameraInvProjection, float4(output.uv.xy * 2 - 1, 0, -1));
				output.viewVectorWS = mul(unity_CameraToWorld, float4(viewVector,0));
            	
                return output;
            }
            float2 squareUV(float2 uv) {
				float width = _ScreenParams.x;
				float height =_ScreenParams.y;
				//float minDim = min(width, height);
				float scale = 1000;
				float x = uv.x * width;
				float y = uv.y * height;
				return float2 (x/scale, y/scale);
			}

			float densityAtPoint(float3 densitySamplePoint) { //计算某一点的大气密度
				float heightAboveSurface = length(densitySamplePoint - planetCentre) - planetRadius;
				float height01 = heightAboveSurface / (atmosphereRadius - planetRadius);
				float localDensity = exp(-height01 * densityFalloff) * (1 - height01);
				return localDensity;
			}
			
			float opticalDepth(float3 rayOrigin, float3 rayDir, float rayLength) {
				float3 densitySamplePoint = rayOrigin;
				float stepSize = rayLength / (numOpticalDepthPoints - 1);
				float opticalDepth = 0;

				for (int i = 0; i < numOpticalDepthPoints; i ++) {
					float localDensity = densityAtPoint(densitySamplePoint);
					opticalDepth += localDensity * stepSize;
					densitySamplePoint += rayDir * stepSize;
				}
				return opticalDepth;
			}
            
            float opticalDepthBaked(float3 rayOrigin, float3 rayDir) {
				float height = length(rayOrigin - planetCentre) - planetRadius;
				float height01 = saturate(height / (atmosphereRadius - planetRadius));

				float uvX = 1 - (dot(normalize(rayOrigin - planetCentre), rayDir) * .5 + .5); //uv的U代表大气入射角度，V代表高度。raydir与"球心到光起点向量"的夹角为pi时，光线方向相当于到达单位圆的(0,-1)位置,光线垂直指向地面
				// return tex2Dlod(_BakedOpticalDepth, float4(uvX, height01,0,0));
				return SAMPLE_TEXTURE2D(_BakedOpticalDepth, sampler_BakedOpticalDepth, float2(uvX,height01));
            }

			float opticalDepthBaked2(float3 rayOrigin, float3 rayDir, float rayLength) {
				float3 endPoint = rayOrigin + rayDir * rayLength;
				float d = dot(rayDir, normalize(rayOrigin-planetCentre));
				float opticalDepth = 0;

				const float blendStrength = 1.5;
				float w = saturate(d * blendStrength + .5);
				
				float d1 = opticalDepthBaked(rayOrigin, rayDir) - opticalDepthBaked(endPoint, rayDir);
				float d2 = opticalDepthBaked(endPoint, -rayDir) - opticalDepthBaked(rayOrigin, -rayDir);

				opticalDepth = lerp(d2, d1, w);
				return opticalDepth;
			}

            float3 calculateLight(float3 rayOrigin, float3 rayDir, float rayLength, float3 originalCol, float2 uv)
            {//rayOrigin是光线进入大气的起点
            	// 1. 蓝噪声抖动：避免采样产生的条纹artifacts
				// float blueNoise = tex2Dlod(_BlueNoise, float4(squareUV(uv) * ditherScale,0,0));
            	float blueNoise = SAMPLE_TEXTURE2D(_BlueNoise, sampler_BlueNoise, squareUV(uv) * ditherScale);
				blueNoise = (blueNoise - 0.5) * ditherStrength;

            	// 2. 初始化采样变量
				float3 inScatterPoint = rayOrigin;
				float stepSize = rayLength / (numInScatteringPoints - 1);
				float3 inScatteredLight = 0;
				float viewRayOpticalDepth = 0;

            	// 3. 遍历所有散射采样点
            	[loop]
				for (int i = 0; i < numInScatteringPoints; i ++) {
					float sunRayLength = raySphere(planetCentre, atmosphereRadius, inScatterPoint, dirToSun).y;
					float sunRayOpticalDepth = opticalDepthBaked(inScatterPoint + dirToSun * ditherStrength, dirToSun);
					float localDensity = densityAtPoint(inScatterPoint);
					viewRayOpticalDepth = opticalDepthBaked2(rayOrigin, rayDir, stepSize * i);
					float3 transmittance = exp(-(sunRayOpticalDepth + viewRayOpticalDepth) * scatteringCoefficients);
					
					inScatteredLight += localDensity * transmittance;//当前大气密度越大，光越强；但同时，光线在大气层里走的距离越长，光越弱。两者互相牵制
					inScatterPoint += rayDir * stepSize;
				}
            	// 4. 散射光强度缩放
				inScatteredLight *= scatteringCoefficients * intensity * stepSize / planetRadius;
            	// 5. 加入蓝噪声，消除带状伪影
				inScatteredLight += blueNoise * 0.01;

				// Attenuate brightness of original col (i.e light reflected from planet surfaces)
				// This is a hacky mess, TODO: figure out a proper way to do this
				const float brightnessAdaptionStrength = 0.15;
				const float reflectedLightOutScatterStrength = 3;
            	// 6. 处理场景反射光的衰减（原场景颜色的大气吸收）
				float brightnessAdaption = dot (inScatteredLight,1) * brightnessAdaptionStrength;
				float brightnessSum = viewRayOpticalDepth * intensity * reflectedLightOutScatterStrength + brightnessAdaption; 
				float reflectedLightStrength = exp(-brightnessSum); //之前积累的大气越强，反射就越弱
            	// HDR适配：避免过亮区域被过度衰减
				float hdrStrength = saturate(dot(originalCol,1)/3-1);
				reflectedLightStrength = lerp(reflectedLightStrength, 1, hdrStrength);
				float3 reflectedLight = originalCol * reflectedLightStrength;
            	// reflectedLight = 0;
            	// inScatteredLight =0;

            	// 7. 最终颜色 = 场景反射光 + 大气散射光
				float3 finalCol = reflectedLight + inScatteredLight;
				return finalCol;
			}
            
            float4 frag (VertexOutput i) : SV_Target
            {
				//重建世界坐标
    //         	// 1. 采样场景深度 (URP 标准方法)
				float rawDepth = SampleSceneDepth(i.uv);
				// // return rawDepth;
       //      	// 2. 关键：用 URP 内置函数直接重建世界坐标
			    float3 worldPos = ComputeWorldSpacePosition(i.uv, rawDepth, UNITY_MATRIX_I_VP);
		       	// return worldPos.y % 1;

            	//计算世界空间光线方向
            	// return dot(i.viewVector,float3(0,0,1));
            	
                // return float4(0,1,1,1);
                // 1. 采样原场景颜色和深度
                float4 originalCol = SAMPLE_TEXTURE2D(_BlitTexture, sampler_BlitTexture, i.uv);
                // originalCol *= 0.5;
                // return originalCol;
				float sceneDepthNonLinear = SampleSceneDepth(i.uv);
            	float3 viewDirWS = normalize(i.viewVectorWS); // 归一化方向
            	float3 viewDirWS_Z = viewDirWS.z;// 关键：获取 viewVector 在视图空间中的 z 分量（负数）
            	// float sceneDepth = LinearEyeDepth(sceneDepthNonLinear, _ZBufferParams) / abs(viewDirWS_Z); //只需要深度，不需要具体世界坐标
            	// float sceneDepth = LinearEyeDepth(sceneDepthNonLinear, _ZBufferParams) * length(i.viewVectorWS); //只需要深度，不需要具体世界坐标
            	float sceneDepth = distance(GetCameraPositionWS(), worldPos);
            	// return sceneDepth;

            	// 2. 射线参数：相机位置=射线起点，视线方向=射线方向
            	float3 rayOrigin = GetCameraPositionWS();
				float3 rayDir = viewDirWS;
            	// return rayDir.y;
				// 3. 射线与行星海洋/地表的交点（最近交点）
            	float dstToOcean = raySphere(planetCentre, oceanRadius, rayOrigin, rayDir);
            	// float dstToOcean = raySphere(float3(0,0,0), 10, rayOrigin, rayDir);
            	// return dstToOcean;
				float dstToSurface = min(sceneDepth, dstToOcean);
            	// return dstToSurface;

            	// 4. 射线与大气层的交点（计算射线在大气内的长度）
            	float2 hitInfo = raySphere(planetCentre, atmosphereRadius, rayOrigin, rayDir);
				float dstToAtmosphere = hitInfo.x;
            	// return dstToAtmosphere;
				float dstThroughAtmosphere = min(hitInfo.y, dstToSurface - dstToAtmosphere);//考虑光线透过大气进入入太空和击中大地两种情况

            	// 5. 如果射线穿过大气，计算散射光
            	if (dstThroughAtmosphere > 0) {
					const float epsilon = 0.0001;
					float3 pointInAtmosphere = rayOrigin + rayDir * (dstToAtmosphere + epsilon);//光线进入大气层的位置（也有可能就在大气层里面）
					float3 light = calculateLight(pointInAtmosphere, rayDir, dstThroughAtmosphere - epsilon * 2, originalCol, i.uv);
					return float4(light, 1);
				}
				return originalCol;
            }
            ENDHLSL
        }
    }
}