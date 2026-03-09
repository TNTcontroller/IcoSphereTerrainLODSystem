using UnityEngine;

public class PlayerAirUnjumpedState : BasePlayerState
{
    public PlayerAirUnjumpedState(PlayerStateMachine stateMachine) : base(stateMachine) { }

    public override void Enter()
    {
        stateMachine.Rb.drag = 0;
        Debug.Log("进入空中-未跳状态");
    }

    public override void Exit()
    {
        Debug.Log("退出空中-未跳状态");
    }

    public override void OnUpdate()
    {
        HandleLookInput();

        // 触发第一次跳跃
        if (inputHandler.GetJumpInput() && stateMachine.JumpCount < coreData.maxJumpCount)
        {
            PerformJump();
            stateMachine.JumpCount += 1; //由于第一次没跳，多使用一次跳跃次数
            stateMachine.SwitchState(PlayerStateType.AirJumped);
            return;
        }

        // 飞行切换
        if (inputHandler.GetFlyToggleInput())
        {
            stateMachine.SwitchState(PlayerStateType.Flying);
        }
    }

    public override void OnFixedUpdate()
    {
        // 检测落地
        bool isGrounded = CheckGround(out RaycastHit hit, out float slopeAngle);
        if (isGrounded && slopeAngle <= coreData.maxSlopeAngle)
        {
            stateMachine.SwitchState(PlayerStateType.Ground);
            return;
        }

        // 对齐朝向+处理移动+应用阻力+重力
        AlignPlayerToPlanet();
        HandleMovementInAir();
        ApplyDrag(coreData.airLinearDrag, coreData.airQuadDrag);
        ApplyPlanetGravity();
    }

    #region 空中-未跳专属逻辑
    //
    #endregion
}
