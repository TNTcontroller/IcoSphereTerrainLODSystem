using UnityEngine;

public abstract class BasePlayerState
{
    protected PlayerStateMachine stateMachine;
    protected PlayerCoreData coreData;
    protected PlayerInputHandler inputHandler;

    public BasePlayerState(PlayerStateMachine stateMachine)
    {
        this.stateMachine = stateMachine;
        this.coreData = stateMachine.CoreData;
        this.inputHandler = stateMachine.InputHandler;
    }

    #region 状态生命周期
    public abstract void Enter();
    public abstract void Exit();
    public abstract void OnUpdate();
    public abstract void OnFixedUpdate();
    #endregion

    #region 通用工具方法
    /// <summary>
    /// 获取玩家本地向上方向（背离星球中心）
    /// </summary>
    protected Vector3 GetLocalUp()
    {
        if (coreData.planetCenter == null) return stateMachine.transform.up;
        return (stateMachine.transform.position - coreData.planetCenter.position).normalized;
    }

    /// <summary>
    /// 计算水平速度（剔除垂直分量）
    /// </summary>
    protected float GetHorizontalSpeed()
    {
        Vector3 up = GetLocalUp();
        return Vector3.ProjectOnPlane(stateMachine.Rb.velocity, up).magnitude;
    }

    /// <summary>
    /// 飞机式转向：速度矢量向输入方向渐变旋转
    /// </summary>
    protected Vector3 RotateVelocityTowardsInput(Vector3 inputDir)
    {
        Vector3 currentVelocity = stateMachine.Rb.velocity;
        Vector3 localUp = GetLocalUp();

        // 提取水平分量
        Vector3 horizontalVelocity = currentVelocity - Vector3.Project(currentVelocity, localUp);
        Vector3 horizontalInputDir = inputDir - Vector3.Project(inputDir, localUp);

        if (horizontalInputDir.magnitude < 0.1f || horizontalVelocity.magnitude < 0.1f)
            return currentVelocity;

        // 渐变旋转速度方向
        float turnStep = coreData.turnRate * Time.fixedDeltaTime;
        Vector3 newHorizontalVel = Vector3.RotateTowards(
            horizontalVelocity.normalized,
            horizontalInputDir.normalized,
            Mathf.Deg2Rad * turnStep,
            0f
        ) * horizontalVelocity.magnitude;

        // 合并垂直分量
        return newHorizontalVel + Vector3.Project(currentVelocity, localUp);
    }

    /// <summary>
    /// 对齐玩家朝向（消除侧翻，保持本地Up指向星球外侧）
    /// </summary>
    protected void AlignPlayerToPlanet()
    {
        Vector3 localUp = GetLocalUp();
        Quaternion targetRotation = Quaternion.FromToRotation(stateMachine.transform.up, localUp) * stateMachine.transform.rotation;
        stateMachine.transform.rotation = Quaternion.Slerp(stateMachine.transform.rotation, targetRotation, Time.fixedDeltaTime * 20f);
    }

    /// <summary>
    /// 球形检测地面（排除自身碰撞体）
    /// </summary>
    protected bool CheckGround(out RaycastHit hit, out float slopeAngle)
    {
        slopeAngle = 0f;
        Vector3 localUp = GetLocalUp();
        
        // 球形检测（排除自身碰撞体）
        // Vector3 sphereOrigin = stateMachine.transform.position - localUp * coreData.sphereCastRadius;
        // if (Physics.SphereCast(
        //     sphereOrigin,
        //     coreData.sphereCastRadius,
        //     -localUp,
        //     out hit,
        //     coreData.groundCheckDistance + coreData.sphereCastRadius,
        //     coreData.groundLayerMask,
        //     QueryTriggerInteraction.Ignore))
        // {
        //     // 计算坡度
        //     slopeAngle = Vector3.Angle(hit.normal, localUp);
        //     return true;
        // }
        
        // 射线检测
        // Raycast from just inside the capsule bottom toward the planet center.
        Vector3 rayOrigin = stateMachine.transform.position + localUp * 0.05f;
        float rayLength = stateMachine.Capsule.height * 0.5f + coreData.groundCheckDistance;
        
        if (Physics.Raycast(rayOrigin, -localUp, out hit, rayLength, coreData.groundLayerMask,
                QueryTriggerInteraction.Ignore))
        {
            slopeAngle = Vector3.Angle(hit.normal, localUp);
            Debug.Log("Slope angle: " + slopeAngle);
            return true;
        }

        return false;
    }
    

    /// <summary>
    /// 应用阻力（线性+二次）
    /// </summary>
    protected void ApplyDrag(float linearDrag, float quadDrag)
    {
        Vector3 horizontalVelocity = stateMachine.Rb.velocity - Vector3.Project(stateMachine.Rb.velocity, GetLocalUp());
        float speed = horizontalVelocity.magnitude;

        if (speed < 0.1f) return;

        // 线性阻力 + 二次阻力
        Vector3 dragForce = -(linearDrag * horizontalVelocity + quadDrag * speed * horizontalVelocity);
        stateMachine.Rb.AddForce(dragForce, ForceMode.Force);
    }

    /// <summary>
    /// 应用星球重力
    /// </summary>
    protected void ApplyPlanetGravity()
    {
        if (coreData.planetCenter == null) return;
        Vector3 gravityDir = (coreData.planetCenter.position - stateMachine.transform.position).normalized;
        stateMachine.Rb.AddForce(gravityDir * coreData.gravityStrength * stateMachine.Rb.mass, ForceMode.Force);
    }
    #endregion

    #region 虚函数可复用
    /// <summary>
    /// 处理大部分地面以及地面状态的延伸状态的鼠标视角输入
    /// </summary>
    protected virtual void HandleLookInput()
    {
        Vector2 lookInput = inputHandler.GetLookInput() * coreData.mouseSensitivity * Time.deltaTime;

        // 水平旋转（无限制）
        stateMachine.transform.Rotate(Vector3.up, lookInput.x, Space.Self);
        
        // 垂直旋转（限制±85°）
        // Pitch: accumulate and clamp, then set camera local rotation.
        stateMachine.currentPitch -= lookInput.y;
        stateMachine.currentPitch = Mathf.Clamp(stateMachine.currentPitch, -coreData.maxPitchAngle, coreData.maxPitchAngle);
        // Apply pitch only to the camera (child), not the player body.
        stateMachine.CameraTransform.transform.localRotation = Quaternion.Euler(stateMachine.currentPitch, 0f, 0f);
    }

    /// <summary>
    /// 执行跳跃（清空垂直速度）
    /// </summary>
    protected virtual void PerformJump()
    {
        Vector3 localUp = GetLocalUp();
        stateMachine.Rb.velocity -= Vector3.Project(stateMachine.Rb.velocity, localUp);
        stateMachine.Rb.AddForce(localUp * coreData.jumpForce, ForceMode.VelocityChange);
        stateMachine.JumpCount++;
    }
    
    protected virtual void HandleMovementInAir()
    {
        Vector2 moveInput = inputHandler.GetMoveInput();
        if (moveInput.magnitude < 0.1f) return;

        Vector3 moveDir = stateMachine.transform.forward * moveInput.y + stateMachine.transform.right * moveInput.x;
        moveDir = moveDir.normalized;

        // 飞机式转向
        // stateMachine.Rb.velocity = RotateVelocityTowardsInput(moveDir);

        // 应用空中移动力（Shift加速）
        float currentMoveForce = coreData.airMoveForce * (inputHandler.GetSprintInput() ? coreData.shiftForceMultiplier : 1f);
        stateMachine.Rb.AddForce(moveDir * currentMoveForce, ForceMode.Force);
    }
    #endregion
}