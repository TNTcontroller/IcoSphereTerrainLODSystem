using System.Collections.Generic;
using UnityEngine;

public class PlayerStateMachine : MonoBehaviour
{
    // 外部配置
    [SerializeField] private PlayerCoreData coreData;
    [SerializeField] private PlayerInputHandler inputHandler;
    [SerializeField] private Transform cameraTransform;

    // 组件引用
    [HideInInspector] public Rigidbody Rb;
    [HideInInspector] public CapsuleCollider Capsule;
    [HideInInspector] public Transform Transform;

    // 状态共享数据
    [HideInInspector] public int JumpCount;
    [HideInInspector] public bool IsGrounded;
    [HideInInspector] public float SlopeAngle;
    [HideInInspector] public float currentPitch;

    // 状态字典（管理所有状态）
    private Dictionary<PlayerStateType, BasePlayerState> states;
    private BasePlayerState currentState;
    public PlayerStateType currentStateType;

    #region 外部访问属性
    public PlayerCoreData CoreData => coreData;
    public PlayerInputHandler InputHandler => inputHandler;
    public Transform CameraTransform => cameraTransform;
    #endregion

    private void Awake()
    {
        // 初始化组件引用
        Transform = transform;
        Rb = GetComponent<Rigidbody>();
        if (Rb == null) Rb = gameObject.AddComponent<Rigidbody>();
        if (inputHandler == null) inputHandler = GetComponent<PlayerInputHandler>();
        if (Capsule == null) Capsule = GetComponent<CapsuleCollider>();
        
        // 初始化刚体设置
        Rb.useGravity = false;
        Rb.interpolation = RigidbodyInterpolation.Interpolate;
        Rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        Rb.freezeRotation = true;   // We rotate the object ourselves.
        
        // 初始化状态字典
        InitializeStates();

        // 默认进入地面状态
        SwitchState(PlayerStateType.Ground);
    }

    private void Update()
    {
        currentState?.OnUpdate();
    }

    private void FixedUpdate()
    {
        currentState?.OnFixedUpdate();
    }

    #region 状态管理核心逻辑
    /// <summary>
    /// 初始化所有状态
    /// </summary>
    private void InitializeStates()
    {
        states = new Dictionary<PlayerStateType, BasePlayerState>()
        {
            { PlayerStateType.Ground, new PlayerGroundState(this) },
            { PlayerStateType.AirUnjumped, new PlayerAirUnjumpedState(this) },
            { PlayerStateType.AirJumped, new PlayerAirJumpedState(this) },
            { PlayerStateType.Flying, new PlayerFlyingState(this) }
        };
    }

    /// <summary>
    /// 切换状态（核心方法）
    /// </summary>
    public void SwitchState(PlayerStateType stateType)
    {
        // 退出当前状态
        currentState?.Exit();

        // 进入新状态
        currentState = states[stateType];
        currentState.Enter();
        currentStateType =  stateType;
    }
    #endregion

    #region Inspector校验
    private void OnValidate()
    {
        if (cameraTransform == null)
        {
            // 自动查找子物体中的相机
            Camera cam = GetComponentInChildren<Camera>();
            if (cam != null) cameraTransform = cam.transform;
        }
    }
    #endregion
}