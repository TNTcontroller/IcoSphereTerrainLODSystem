using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public abstract class CelestialBodyShapeRuntime : ScriptableObject
{
    //保存各种星球参数，用来计算星球高度
    public bool randomize;
	public int seed;
	// public ShapeType shapeType;
    protected ComputeShader heightMapCompute;

	// public bool perturbVertices;
	// public ComputeShader perturbCompute;
	// [Range (0, 1)]
	// public float perturbStrength = 0.7f;
	// public event System.Action OnSettingChanged;

	ComputeBuffer heightBuffer;

	// protected CelestialBodyShapeRuntime(ShapeSaveData data)
	// {
	// 	seed = data.seed;
	// 	shaderType = data.type;
	// }
	public void Init(ShapeSaveData data)
	{//通过存档初始化
		seed = data.seed;
		heightMapCompute = GlobalResources.GetShapeComputeShader(data.type);
	}
    public void Init(ShapeType type)
    {
	    heightMapCompute = GlobalResources.GetShapeComputeShader(type);
    }
	
    public virtual float[] CalculateHeights(ComputeBuffer vertexBuffer)
    {
	    // var shaderDefine = Resources.Load<ComputeShaderDefine>("Compute Shader Define");
	    // var heightMapCompute = shaderDefine.GetComputeShader(this.shaderType);

	    if (heightMapCompute == null)
	    {
		    throw new System.Exception("Compute Shader not found");
	    }
	    
        //Debug.Log (System.Environment.StackTrace);
		// Set data
		SetShapeData ();
        heightMapCompute.SetInt ("numVertices", vertexBuffer.count);
		heightMapCompute.SetBuffer (0, "vertices", vertexBuffer);
        ComputeShaderUtil.CreateAndSetBuffer<float> (ref heightBuffer, vertexBuffer.count, heightMapCompute, "heights");

        // Run
		ComputeShaderUtil.Run(heightMapCompute, vertexBuffer.count);
        
        // Get heights
		var heights = new float[vertexBuffer.count];
		heightBuffer.GetData (heights);
		return heights;
    }

    public virtual void ReleaseBuffers ()
    {
		ComputeShaderUtil.Release (heightBuffer);
	}

    protected virtual void SetShapeData ()
    {

	}

	// protected virtual void OnValidate () {
	// 	if (OnSettingChanged != null) {
	// 		OnSettingChanged ();
	// 	}
	// }
}
