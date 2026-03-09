using UnityEngine;

[System.Serializable]
public class PlayerCoreData
{
    // 星球核心配置
    [Header("星球核心配置")]
    public Transform planetCenter;          // 星球中心Transform
    public float gravityStrength = 9.8f;    // 重力强度（可配）

    // 移动力配置
    [Header("移动力配置")]
    public float groundMoveForce = 50f;     // 地面移动力
    public float airMoveForce = 20f;        // 空中移动力
    public float shiftForceMultiplier = 1.5f; // Shift加速倍数

    // 阻力配置（二次+线性）
    [Header("阻力配置")]
    public float groundLinearDrag = 0.1f;   // 地面线性阻力
    public float groundQuadDrag = 0.05f;    // 地面二次阻力
    public float airLinearDrag = 0.05f;     // 空中线性阻力
    public float airQuadDrag = 0.02f;       // 空中二次阻力

    // 转向配置（飞机式）
    [Header("转向配置")]
    public float turnRate = 180f;           // 转向速率（度/秒）

    // 初始脉冲配置
    [Header("地面初始脉冲")]
    public float impulseForce = 10f;        // 脉冲力度
    public float impulseRetriggerThreshold = 1f; // 脉冲重触发阈值（仅地面）

    // 跳跃配置
    [Header("跳跃配置")]
    public float jumpForce = 8f;            // 跳跃力度
    public int maxJumpCount = 2;            // 最大跳跃次数（二段跳）
    public float maxSlopeAngle = 45f;       // 最大可跳坡度

    // 视角配置
    [Header("视角配置")]
    public float mouseSensitivity = 2f;     // 鼠标灵敏度
    public float maxPitchAngle = 85f;       // 垂直视角最大角度

    // 地面检测配置
    [Header("地面检测")]
    public float groundCheckDistance = 0.2f;// 地面检测距离
    public LayerMask groundLayerMask;       // 地面层掩码
    public float sphereCastRadius = 0.25f;  // 球形检测半径

    // 飞行状态（预留接口，暂不实现）
    [Header("✈飞行状态（预留接口）")]
    public KeyCode flyToggleKey = KeyCode.F;
    public bool disableJumpInFly = true;    // 飞行时禁用跳跃
}