using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HizMap{
    public class HizMapRenderFeature : ScriptableRendererFeature
    {   
        [SerializeField]
        private ComputeShader _computeShader;

        private HizMapPass _pass;
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var cameraData = renderingData.cameraData;
             if(cameraData.isSceneViewCamera || cameraData.isPreviewCamera){
                 return;
             }
             if(cameraData.camera.name == "Preview Camera"){
                 return;
             }
            if(_pass == null){
                if(!_computeShader){
                    Debug.LogError("missing Hiz compute shader");
                    return;
                }
                _pass = new HizMapPass(this._computeShader);
            }
            
            
            if(_pass != null){
                renderer.EnqueuePass(_pass);
            }
        }

        public override void Create()
        {
            // if(_pass == null){
            //     if(!_computeShader){
            //         Debug.LogError("missing Hiz compute shader");
            //         return;
            //     }
            //     _pass = new HizMapPass(this._computeShader);
            // }
        }
    }


    public class HizMapPass : ScriptableRenderPass
    {
        private HizMap _hizMap;
        private RTHandle _depthTextureHandle;
        public HizMapPass(ComputeShader computeShader){
            this.renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            _hizMap = new HizMap(computeShader);
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
        {
            _depthTextureHandle = renderingData.cameraData.renderer.cameraDepthTargetHandle;
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            _hizMap.Update(context,renderingData.cameraData.camera, _depthTextureHandle);// 获取深度图
            
        }
    }
}