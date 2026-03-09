using UnityEngine;

public class PlayerGroundState : BasePlayerState
{
    private bool impulsePrimed; // 脉冲就绪标记
    private float currentPitch = 0f;

    public PlayerGroundState(PlayerStateMachine stateMachine) : base(stateMachine) { }

    public override void Enter()
    {
        // 初始化状态
        impulsePrimed = GetHorizontalSpeed() < coreData.impulseRetriggerThreshold;
        stateMachine.JumpCount = 0;
        stateMachine.Rb.drag = 0; // 禁用刚体自带drag，脚本手动处理

        // 调试信息
        Debug.Log("进入地面状态");
    }

    public override void Exit()
    {
        impulsePrimed = false;
        Debug.Log("退出地面状态");
    }

    public override void OnUpdate()
    {
        // 处理视角控制
        HandleLookInput();

        // 处理跳跃输入
        if (inputHandler.GetJumpInput() && stateMachine.SlopeAngle <= coreData.maxSlopeAngle)
        {
            PerformJump();
            stateMachine.SwitchState(PlayerStateType.AirJumped);
            return;
        }

        // 飞行切换（预留接口）
        if (inputHandler.GetFlyToggleInput())
        {
            stateMachine.SwitchState(PlayerStateType.Flying);
        }
    }

    public override void OnFixedUpdate()
    {
        // 检测地面
        bool isGrounded = CheckGround(out RaycastHit hit, out float slopeAngle);
        stateMachine.IsGrounded = isGrounded;
        stateMachine.SlopeAngle = slopeAngle;

        // 地面状态退出条件
        if (!isGrounded || slopeAngle > coreData.maxSlopeAngle)
        {
            stateMachine.SwitchState(PlayerStateType.AirUnjumped);
            return;
        }

        // 对齐玩家朝向
        AlignPlayerToPlanet();

        // 处理移动
        HandleMovement();

        // 应用阻力
        ApplyDrag(coreData.groundLinearDrag, coreData.groundQuadDrag);

        // 应用重力
        ApplyPlanetGravity();
    }

    #region 地面状态专属逻辑
    /// <summary>
    /// 处理地面移动（含初始脉冲）
    /// </summary>
    private void HandleMovement()
    {
        // 获取移动输入
        Vector2 moveInput = inputHandler.GetMoveInput();
        if (moveInput.magnitude < 0.1f) return;

        // 转换为世界空间移动方向
        Vector3 moveDir = stateMachine.transform.forward * moveInput.y + stateMachine.transform.right * moveInput.x;
        moveDir = moveDir.normalized;

        // 初始脉冲：速度低于阈值时瞬间施加一次力
        if (impulsePrimed)
        {
            stateMachine.Rb.AddForce(moveDir * coreData.impulseForce, ForceMode.VelocityChange);
            impulsePrimed = false; // 触发后取消就绪
        }

        // 飞机式转向
        stateMachine.Rb.velocity = RotateVelocityTowardsInput(moveDir);

        // 应用移动力（Shift加速）
        float currentMoveForce = coreData.groundMoveForce * (inputHandler.GetSprintInput() ? coreData.shiftForceMultiplier : 1f);
        stateMachine.Rb.AddForce(moveDir * currentMoveForce, ForceMode.Force);
    }
    #endregion
}