// using System.Collections;
// using System.Collections.Generic;
// using UnityEditor;
// using UnityEngine;

// [CustomEditor (typeof (terrainGenTest))]
// public class GenerateTestEditor : Editor
// {
//     private Editor shapeEditor;
//     private UnityEngine.Object lastShapeRuntime;

//     public override void OnInspectorGUI()
//     {
//         using (var check = new EditorGUI.ChangeCheckScope())
//         {
//             DrawDefaultInspector ();
//         }

//         // 显示shapeRuntime的详细信息
//         var test = (terrainGenTest)target;
//         if (test._terrainRuntime != null)
//         {
//             var shapeRuntime = test._terrainRuntime.shapeRuntime;
//             if (shapeRuntime != null)
//             {
//                 // 检查shapeRuntime是否已更改，如果更改则重新创建编辑器
//                 if (shapeRuntime != lastShapeRuntime)
//                 {
//                     if (shapeEditor != null)
//                     {
//                         DestroyImmediate(shapeEditor);
//                     }
//                     shapeEditor = Editor.CreateEditor(shapeRuntime);
//                     lastShapeRuntime = shapeRuntime;
//                 }

//                 EditorGUILayout.Space();
//                 EditorGUILayout.LabelField("Shape Runtime Details", EditorStyles.boldLabel);
                
//                 // 绘制shapeRuntime的Inspector
//                 if (shapeEditor != null)
//                 {
//                     shapeEditor.OnInspectorGUI();
//                 }
//             }
//             else if (shapeEditor != null)
//             {
//                 // 如果shapeRuntime为null，清理编辑器
//                 DestroyImmediate(shapeEditor);
//                 shapeEditor = null;
//                 lastShapeRuntime = null;
//             }
//         }
//         else if (shapeEditor != null)
//         {
//             // 如果_terrainRuntime为null，清理编辑器
//             DestroyImmediate(shapeEditor);
//             shapeEditor = null;
//             lastShapeRuntime = null;
//         }
//     }

//     // 确保在编辑器销毁时释放资源
//     void OnDisable()
//     {
//         if (shapeEditor != null)
//         {
//             DestroyImmediate(shapeEditor);
//         }
//     }
// }

using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor (typeof (CelestialBodyTerrainDataRuntime))]
public class TerrainDataRuntimeEditor : Editor
{
    private Editor shapeEditor;
    private CelestialBodyTerrainDataRuntime dataRuntime;
    private bool shapeFoldout;

    public override void OnInspectorGUI()
    {
        using (var check = new EditorGUI.ChangeCheckScope())
        {
            DrawDefaultInspector ();
        }

  //       if (GUILayout.Button ("Generate")) {
		// 	Regenerate (); 
  //           // EditorApplication.QueuePlayerLoopUpdate();
		// }

        DrawShapeEditor (dataRuntime._shapeRuntime, ref shapeFoldout, ref shapeEditor);

        SaveState();
    }

    // void Regenerate()
    // {
	   //  _genTest.RegenerateHeight = true;
    // }
    
    void DrawShapeEditor (Object shape, ref bool foldout, ref Editor editor) {
		if (shape != null) {
			foldout = EditorGUILayout.InspectorTitlebar (foldout, shape);
			if (foldout) {
				CreateCachedEditor (shape, null, ref editor);
				editor.OnInspectorGUI ();
			}
		}
	}

    void SaveState () {
		EditorPrefs.SetBool (nameof (shapeFoldout), shapeFoldout);
	}

    private void OnEnable () {
		shapeFoldout = EditorPrefs.GetBool (nameof (shapeFoldout), false);
		if (target is CelestialBodyTerrainDataRuntime)
		{
			dataRuntime = (CelestialBodyTerrainDataRuntime) target;
		}
	}

    // 确保在编辑器销毁时释放资源
    // void OnDisable()
    // {
    //     if (shapeEditor != null)
    //     {
    //         DestroyImmediate(shapeEditor);
    //     }
    // }
}
