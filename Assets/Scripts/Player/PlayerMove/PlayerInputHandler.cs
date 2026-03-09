using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputHandler : MonoBehaviour
{
    [SerializeField] private InputActions inputActions;

    // 输入缓存
    private Vector2 moveInput;
    private Vector2 lookInput;
    private bool jumpInput;
    private bool sprintInput;
    private bool flyToggleInput;
    private bool jumpInputConsumed; // 防止跳跃输入重复触发

    private void Awake()
    {
        if (inputActions == null)
            inputActions = new InputActions();

        // 绑定输入回调
        inputActions.Player.Move.performed += ctx => moveInput = ctx.ReadValue<Vector2>();
        inputActions.Player.Move.canceled += ctx => moveInput = Vector2.zero;

        inputActions.Player.Look.performed += ctx => lookInput = ctx.ReadValue<Vector2>();
        inputActions.Player.Look.canceled += ctx => lookInput = Vector2.zero;

        inputActions.Player.Jump.performed += ctx =>
        {
            jumpInput = true;
            jumpInputConsumed = false;
        };
        inputActions.Player.Jump.canceled += ctx => jumpInput = false;

        inputActions.Player.Sprint.performed += ctx => sprintInput = true;
        inputActions.Player.Sprint.canceled += ctx => sprintInput = false;

        inputActions.Player.FlyToggle.performed += ctx => flyToggleInput = true;
        inputActions.Player.FlyToggle.canceled += ctx => flyToggleInput = false;
    }

    // 获取移动输入（归一化）
    public Vector2 GetMoveInput() => moveInput.normalized;

    // 获取视角输入
    public Vector2 GetLookInput() => lookInput;

    // 获取跳跃输入（单次触发，防止长按重复）
    public bool GetJumpInput()
    {
        if (jumpInput && !jumpInputConsumed)
        {
            jumpInputConsumed = true;
            return true;
        }
        return false;
    }

    // 获取冲刺输入
    public bool GetSprintInput() => sprintInput;

    // 获取飞行切换输入（单次触发）
    public bool GetFlyToggleInput()
    {
        if (flyToggleInput)
        {
            flyToggleInput = false;
            return true;
        }
        return false;
    }

    private void OnEnable() => inputActions.Enable();
    private void OnDisable() => inputActions.Disable();
}