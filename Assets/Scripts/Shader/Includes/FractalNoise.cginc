#include "./SimplexNoise.cginc"

float simpleNoise(float3 pos, float4 params[3]) {
    // Extract parameters for readability
    float3 offset = params[0].xyz;// 噪声偏移（避免重复、支持动画）
    int numLayers = int(params[0].w);//分形噪声总共有多少个八度
    float persistence = params[1].x; // 振幅衰减系数（控制高频层的贡献大小）
    float lacunarity = params[1].y; // 频率增长系数（控制高频层的细节密度）
    float scale = params[1].z;      // 初始频率缩放（控制噪声整体粒度）
    float multiplier = params[1].w; // 最终结果的整体缩放
    float verticalShift = params[2].x;// 结果垂直偏移（调整基线，比如把负数抬到正数）

    // Sum up noise layers
    float noiseSum = 0;
    float amplitude = 1;
    float frequency = scale;
    for (int i = 0; i < numLayers; i ++) {
        //snoise输出为[-1, 1]
        noiseSum += snoise(pos * frequency + offset) * amplitude;
        amplitude *= persistence;
        frequency *= lacunarity;
    }
    return noiseSum * multiplier + verticalShift;
}


float ridgidNoise(float3 pos, float4 params[3]) {
	// Extract parameters for readability
	float3 offset = params[0].xyz;
	int numLayers = int(params[0].w);
	float persistence = params[1].x; // 振幅衰减系数（控制高频层的贡献大小）
	float lacunarity = params[1].y; // 频率增长系数（控制高频层的细节密度）
	float scale = params[1].z;      // 初始频率缩放（控制噪声整体粒度）
	float multiplier = params[1].w; // 最终结果的整体缩放
	float power = params[2].x;  // 脊线尖锐度：值越大，脊线越尖（如 2~4）
    float gain = params[2].y; //脊权重增益：值越大，脊线越连续（如 1.0~2.0）
    float verticalShift = params[2].z;

	// Sum up noise layers
	float noiseSum = 0;
    float amplitude = 1;
    float frequency = scale;
    float ridgeWeight = 1;

    for (int i = 0; i < numLayers; i ++) {
        float noiseVal = 1 - abs(snoise(pos * frequency + offset));
        noiseVal = pow(abs(noiseVal), power);// 核心步骤2：幂次强化脊线（让脊更尖锐）
        // 核心步骤3：动态脊权重（保证脊线的连续性）
        noiseVal *= ridgeWeight;
        ridgeWeight = saturate(noiseVal * gain);//每层根据当前噪声值动态调整下一层的权重

        noiseSum += noiseVal * amplitude;
        amplitude *= persistence;
        frequency *= lacunarity;
    }
	return noiseSum * multiplier + verticalShift;
}

// Sample the noise several times at small offsets from the centre and average the result
// This reduces some of the harsh jaggedness that can occur
float smoothedRidgidNoise(float3 pos, float4 params[3]) {
    // 步骤1：构建球形切线平面的正交轴（保证各向同性采样）
    float3 sphereNormal = normalize(pos);
    float3 axisA = cross(sphereNormal, float3(0,1,0));
    float3 axisB = cross(sphereNormal, axisA);

    // 步骤2：计算采样偏移距离（参数化控制平滑程度）
    float offsetDst = params[2].w * 0.01;
    // 步骤3：5点采样（中心+两个正交轴的正负偏移）
    float sample0 = ridgidNoise(pos, params); // 中心采样
    float sample1 = ridgidNoise(pos - axisA * offsetDst, params);// axisA负偏移
    float sample2 = ridgidNoise(pos + axisA * offsetDst, params);// axisA正偏移
    float sample3 = ridgidNoise(pos - axisB * offsetDst, params);// axisB负偏移
    float sample4 = ridgidNoise(pos + axisB * offsetDst, params);// axisB正偏移
    return (sample0 + sample1 + sample2 + sample3 + sample4) / 5;
}