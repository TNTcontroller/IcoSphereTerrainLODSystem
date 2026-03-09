using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

public static class ComputeShaderUtil
{

    // Convenience method for dispatching a compute shader.
	// It calculates the number of thread groups based on the number of iterations needed.
	public static void Run (ComputeShader cs, int numIterationsX, int numIterationsY = 1, int numIterationsZ = 1, int kernelIndex = 0) {
		Vector3Int threadGroupSizes = GetThreadGroupSizes (cs, kernelIndex);
		int numGroupsX = Mathf.CeilToInt (numIterationsX / (float) threadGroupSizes.x);
		int numGroupsY = Mathf.CeilToInt (numIterationsY / (float) threadGroupSizes.y);
		int numGroupsZ = Mathf.CeilToInt (numIterationsZ / (float) threadGroupSizes.y);
		cs.Dispatch (kernelIndex, numGroupsX, numGroupsY, numGroupsZ);
	}

    public static void CreateStructuredBuffer<T> (ref ComputeBuffer buffer, int count) {
		int stride = System.Runtime.InteropServices.Marshal.SizeOf (typeof (T));
		bool createNewBuffer = buffer == null || !buffer.IsValid () || buffer.count != count || buffer.stride != stride;
		if (createNewBuffer) {
			Release (buffer);
			buffer = new ComputeBuffer (count, stride);
		}
	}

    public static void CreateStructuredBuffer<T> (ref ComputeBuffer buffer, T[] data) {
		CreateStructuredBuffer<T> (ref buffer, data.Length);
		buffer.SetData (data);
	}

    public static ComputeBuffer CreateAndSetBuffer<T> (T[] data, ComputeShader cs, string nameID, int kernelIndex = 0) {
		ComputeBuffer buffer = null;
		CreateAndSetBuffer<T> (ref buffer, data, cs, nameID, kernelIndex);
		return buffer;
	}

	public static void CreateAndSetBuffer<T> (ref ComputeBuffer buffer, T[] data, ComputeShader cs, string nameID, int kernelIndex = 0) {
		int stride = System.Runtime.InteropServices.Marshal.SizeOf (typeof (T));
		CreateStructuredBuffer<T> (ref buffer, data.Length);
		buffer.SetData (data);
		cs.SetBuffer (kernelIndex, nameID, buffer);
	}

	public static ComputeBuffer CreateAndSetBuffer<T> (int length, ComputeShader cs, string nameID, int kernelIndex = 0) {
		ComputeBuffer buffer = null;
		CreateAndSetBuffer<T> (ref buffer, length, cs, nameID, kernelIndex);
		return buffer;
	}

    /// <summary>
    /// 创建并设置一个结构化缓冲区
    /// </summary>
    /// <typeparam name="T">缓冲区元素类型</typeparam>
    /// <param name="buffer">缓冲区引用</param>
    /// <param name="length">缓冲区元素数量</param>
    /// <param name="cs">计算着色器</param>
    /// <param name="nameID">缓冲区名称ID</param>
    /// <param name="kernelIndex">计算着色器kernel索引</param>
    public static void CreateAndSetBuffer<T> (ref ComputeBuffer buffer, int length, ComputeShader cs, string nameID, int kernelIndex = 0) {
		CreateStructuredBuffer<T> (ref buffer, length);
		cs.SetBuffer (kernelIndex, nameID, buffer);
	}

    


    // 释放所有computeBuffer
	public static void Release (params ComputeBuffer[] buffers) {
		for (int i = 0; i < buffers.Length; i++) {
			if (buffers[i] != null) {
				buffers[i].Release ();
			}
		}
	}

    public static Vector3Int GetThreadGroupSizes (ComputeShader compute, int kernelIndex = 0) {
		uint x, y, z;
		compute.GetKernelThreadGroupSizes (kernelIndex, out x, out y, out z);
		return new Vector3Int ((int) x, (int) y, (int) z);
	}

	public static void CreateRenderTexture (ref RenderTexture texture, int size, FilterMode filterMode = FilterMode.Bilinear, GraphicsFormat format = GraphicsFormat.R16G16B16A16_SFloat) {
		CreateRenderTexture (ref texture, size, size, filterMode, format);
	}

	public static void CreateRenderTexture (ref RenderTexture texture, int width, int height, FilterMode filterMode = FilterMode.Bilinear, GraphicsFormat format = GraphicsFormat.R16G16B16A16_SFloat) {
		if (texture == null || !texture.IsCreated () || texture.width != width || texture.height != height || texture.graphicsFormat != format) {
			if (texture != null) {
				texture.Release ();
			}
			texture = new RenderTexture (width, height, 0);
			texture.graphicsFormat = format;
			texture.enableRandomWrite = true;

			texture.autoGenerateMips = false;
			texture.Create ();
		}
		texture.wrapMode = TextureWrapMode.Clamp;
		texture.filterMode = filterMode;
	}
    
}
