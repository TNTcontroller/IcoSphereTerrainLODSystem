# 一个基于正二十面体球面网格的三角形四叉树星球 LOD 地形系统

**unity版本：2022.3.55 f1c1**



![image-20260309092712265](.\README_Pictures\image-20260309092712265.png)



近处也就是lod0层级的mesh使用gameObject的meshRenderer，远处使用GPU Instancing。

![image-20260309092940075](.\README_Pictures\image-20260309092940075.png)

包含视锥裁剪与Hi-z遮挡裁剪

![Awaken_Mono_ECS_Minimum - SolarSystemGenerateTestScene - Windows, Mac, Linux - Unity 2022.3.55f1c1_ _DX11_ 2026-03-08 08-52-52](./README_Pictures/Awaken_Mono_ECS_Minimum - SolarSystemGenerateTestScene - Windows, Mac, Linux - Unity 2022.3.55f1c1_ _DX11_ 2026-03-08 08-52-52.gif)

# 百度网盘视频展示

https://pan.baidu.com/s/1h4aobDtJ8l0Y8Sk0-5XEoQ?pwd=eis1

# 专栏文章

https://juejin.cn/column/7614331029457944611



## 致谢

本项目四叉树LOD地形的相关逻辑参考了以下开源仓库：

https://github.com/wlgys8/GPUDrivenTerrainLearn

本项目星球高度生成、星球着色、后处理效果的相关逻辑参考了

https://github.com/SebLague/Solar-System/tree/Episode_02（MIT协议)
