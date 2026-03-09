/*
 * 文件名：EarthLikeOcean.shader
 * 功能：计算类似地球表面的地形起伏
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

Shader "Awaken/EarthLike/Ocean"
{
    Properties
    {
        
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Name "Ocean"
            
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/core.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
			// #include "UnityCG.cginc"
			#include "./Includes/Math.hlsl"
			#include "./Includes/Triplanar.cginc"
            
            struct VertexInput
            {
                uint vertexID : SV_VertexID;
            	float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VertexOutput
            {
                float4 positionCS : SV_POSITION;
                float2 uv   : TEXCOORD0;
            	float3 viewVectorWS : TEXCOORD1;
            };
            
            VertexOutput vert (VertexInput input)
            {
                VertexOutput output;
                UNITY_SETUP_INSTANCE_ID(input);

				output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
				output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
				// Camera space matches OpenGL convention where cam forward is -z. In unity forward is positive z.
				// (https://docs.unity3d.com/ScriptReference/Camera-cameraToWorldMatrix.html)
            	// float2 ndc = output.uv * 2 - 1;// 步骤 A：UV 转 NDC ([-1, 1] 空间)
    //         	float4 viewVec = mul(UNITY_MATRIX_I_P, float4(ndc, 0.0, 1.0)); // 步骤 B：NDC → 视图空间
    //         	output.viewVectorWS = mul((float3x3)UNITY_MATRIX_I_V, viewVec.xyz);
				float3 viewVector = mul(unity_CameraInvProjection, float4(output.uv.xy * 2 - 1, 0, -1));
				output.viewVectorWS = mul(unity_CameraToWorld, float4(viewVector,0));
            	
				return output;
            }

            float4 colA;
			float4 colB;
			float4 specularCol;
			float depthMultiplier;
			float alphaMultiplier;
			float smoothness;


			TEXTURE2D(_waveNormalA);
            SAMPLER(sampler_waveNormalA);
			TEXTURE2D(_waveNormalB);
            SAMPLER(sampler_waveNormalB);
			float waveStrength;
			float waveNormalScale;
			float waveSpeed;
            
            TEXTURE2D(_BlitTexture);
            SAMPLER(sampler_BlitTexture);
			float4 params;

			float planetScale;
			float3 oceanCentre;
			float oceanRadius;
			float3 dirToSun;
            
            float4 frag (VertexOutput i) : SV_Target
            {
				//重建世界坐标
             	// 1. 采样场景深度 (URP 标准方法)
				float rawDepth = SampleSceneDepth(i.uv);
				// return rawDepth;
             	// 2. 关键：用 URP 内置函数直接重建世界坐标
			    float3 worldPos = ComputeWorldSpacePosition(i.uv, rawDepth, UNITY_MATRIX_I_VP);
		       	// return worldPos.y % 1;

            	//计算世界空间光线方向
            	// return dot(i.viewVector,float3(0,0,1));
            	
                // return float4(0,1,1,1);
                // 1. 采样原场景颜色和深度
                float4 originalCol = SAMPLE_TEXTURE2D(_BlitTexture, sampler_BlitTexture, i.uv);
                // originalCol *= 0.5;
                // return originalCol;

            	
				float3 rayPos = GetCameraPositionWS();
				float viewLength = length(i.viewVectorWS);
				float3 rayDir = i.viewVectorWS / viewLength;

            	float sceneDepthNonLinear = SampleSceneDepth(i.uv);
            	float3 viewDirWS = normalize(i.viewVectorWS); // 归一化方向
            	float3 viewDirWS_Z = viewDirWS.z;// 关键：获取 viewVector 在视图空间中的 z 分量（负数）
            	// float sceneDepth = LinearEyeDepth(sceneDepthNonLinear, _ZBufferParams) / abs(viewDirWS_Z); //只需要深度，不需要具体世界坐标
            	float sceneDepth = LinearEyeDepth(sceneDepthNonLinear, _ZBufferParams) * viewLength; //只需要深度，不需要具体世界坐标
            	// float sceneDepth = distance(GetCameraPositionWS(), worldPos);
            	// return sceneDepth;
            	
				float2 hitInfo = raySphere(oceanCentre, oceanRadius, rayPos, rayDir);
				float dstToOcean = hitInfo.x;
				float dstThroughOcean = hitInfo.y;
				float3 rayOceanIntersectPos = rayPos + rayDir * dstToOcean - oceanCentre;
				// return float4(oceanCentre,1);

            	
				// dst that view ray travels through ocean (before hitting terrain / exiting ocean)
				float oceanViewDepth = min(dstThroughOcean, sceneDepth - dstToOcean);
				// return oceanViewDepth;

				if (oceanViewDepth > 0) {
					// return 1;
					float3 clipPlanePos = rayPos + i.viewVectorWS * _ProjectionParams.y;

					float dstAboveWater = length(clipPlanePos - oceanCentre) - oceanRadius;
//
					float t = 1 - exp(-oceanViewDepth / planetScale * depthMultiplier);
					float alpha =  1-exp(-oceanViewDepth / planetScale * alphaMultiplier);
					float4 oceanCol = lerp(colA, colB, t);

					float3 oceanSphereNormal = normalize(rayOceanIntersectPos);

					float2 waveOffsetA = float2(_Time.x * waveSpeed, _Time.x * waveSpeed * 0.8);
					float2 waveOffsetB = float2(_Time.x * waveSpeed * - 0.8, _Time.x * waveSpeed * -0.3);
					float3 waveNormal = triplanarNormal(rayOceanIntersectPos, oceanSphereNormal, waveNormalScale / planetScale, waveOffsetA, _waveNormalA, sampler_waveNormalA);
					waveNormal = triplanarNormal(rayOceanIntersectPos, waveNormal, waveNormalScale / planetScale, waveOffsetB, _waveNormalB, sampler_waveNormalB);
					waveNormal = normalize(lerp(oceanSphereNormal, waveNormal, waveStrength));
					//return float4(oceanNormal * .5 + .5,1);
					float diffuseLighting = saturate(dot(oceanSphereNormal, dirToSun));
					float specularAngle = acos(dot(normalize(dirToSun - rayDir), waveNormal));
					float specularExponent = specularAngle / (1 - smoothness);
					float specularHighlight = exp(-specularExponent * specularExponent);
				
					oceanCol *= diffuseLighting;
					oceanCol += specularHighlight * (dstAboveWater > 0) * specularCol;
					
					//return float4(oceanSphereNormal,1);
					float4 finalCol =  originalCol * (1-alpha) + oceanCol * alpha;
					return float4(finalCol.xyz, params.x);
				}

				
				return originalCol;
            }
            ENDHLSL
        }
    }
}