using UnityEngine;

public class PlayerAirJumpedState : BasePlayerState
{
    public PlayerAirJumpedState(PlayerStateMachine stateMachine) : base(stateMachine) { }

    public override void Enter()
    {
        stateMachine.Rb.drag = 0;
        Debug.Log("进入空中-已跳1次状态");
    }

    public override void Exit()
    {
        Debug.Log("退出空中-已跳1次状态");
    }

    public override void OnUpdate()
    {
        HandleLookInput();

        // 触发第二次跳跃（最后一次）
        if (inputHandler.GetJumpInput() && stateMachine.JumpCount < coreData.maxJumpCount)
        {
            PerformJump();
            // stateMachine.JumpCount++; // 用完所有跳跃次数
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

    #region 空中-已跳1次专属逻辑
    //
    #endregion
}