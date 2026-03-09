/// <summary>
/// 玩家状态枚举（核心状态标识）
/// </summary>
public enum PlayerStateType
{
    Ground,          // 地面状态（接地+坡度合规）
    AirUnjumped,     // 空中-未触发任何跳跃（被动离地）
    AirJumped,       // 空中-已触发1次跳跃（主动/被动）
    Flying           // 飞行状态（扩展用）
}