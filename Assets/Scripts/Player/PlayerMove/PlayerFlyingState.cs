using UnityEngine;

public class PlayerFlyingState : BasePlayerState
{
    public PlayerFlyingState(PlayerStateMachine stateMachine) : base(stateMachine) { }

    public override void Enter()
    {
        Debug.Log("进入飞行状态（预留接口）");
        // 飞行状态初始化逻辑（后续扩展）
        if (coreData.disableJumpInFly)
            stateMachine.JumpCount = coreData.maxJumpCount; // 禁用跳跃
    }

    public override void Exit()
    {
        Debug.Log("退出飞行状态（预留接口）");
        // 飞行状态退出逻辑（后续扩展）
    }

    public override void OnUpdate()
    {
        HandleLookInput();

        // 退出飞行状态
        if (inputHandler.GetFlyToggleInput())
        {
            // 根据是否接地切换状态
            if (CheckGround(out _, out float slopeAngle) && slopeAngle <= coreData.maxSlopeAngle)
                stateMachine.SwitchState(PlayerStateType.Ground);
            else
                stateMachine.SwitchState(PlayerStateType.AirUnjumped);
        }
    }

    public override void OnFixedUpdate()
    {
        // 飞行移动逻辑（预留接口，后续按鞘翅滑翔实现）
        AlignPlayerToPlanet();
        ApplyPlanetGravity(); // 暂不关闭重力，后续可配置
    }

    #region 飞行状态专属逻辑（预留）
    protected override void HandleLookInput()
    {
        throw new System.NotImplementedException();
    }
    #endregion
}