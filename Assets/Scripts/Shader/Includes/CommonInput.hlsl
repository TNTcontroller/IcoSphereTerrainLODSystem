#define MAX_LOD_LIMIT 10
// #define FACET_PATCH_COUNT_SIZE 1024 //是2^MAX_LOD_LIMIT
#define FACET_PATCH_COUNT_SIZE_DIFFERENT_LOD 11264 //2^10*(10+1)

struct PatchPreprocess
{
    uint _LODLayer;
    uint _IsTopVertexUp;
    uint2 _PatchPos;
    uint _treeId;
};

struct RenderPatch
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

struct Bounds{
    float3 minPosition;
    float3 maxPosition;
};

struct BoundSphere
{
    float3 center;
    float radius;
};