
using UnityEngine;

/// <summary>
/// First-person player controller for walking on a spherical planet.
/// Attach this to a GameObject that has a Rigidbody and a CapsuleCollider.
/// The main Camera should be a child of this object.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(CapsuleCollider))]
public class PlanetaryPlayerController : MonoBehaviour
{
    // -------------------------------------------------------------------------
    // Inspector Properties
    // -------------------------------------------------------------------------

    [Header("Planet")]
    [Tooltip("The center of the planet. Gravity pulls the player toward this point.")]
    public Transform planetCenter;

    [Tooltip("Gravitational acceleration (m/s²).")]
    public float gravity = 20f;

    // -------------------------------------------------------------------------
    [Header("Movement Forces")]
    [Tooltip("Force applied to the player while on the ground (normal).")]
    public float groundForce = 40f;

    [Tooltip("Force applied to the player while on the ground (Shift held).")]
    public float groundForceShift = 100f;

    [Tooltip("Force applied to the player while airborne (normal).")]
    public float airForce = 20f;

    [Tooltip("Force applied to the player while airborne (Shift held).")]
    public float airForceShift = 50f;

    // -------------------------------------------------------------------------
    [Header("Initial Impulse (Ground Only)")]
    [Tooltip("Instant velocity boost applied when the player starts moving from near-rest.")]
    public float initialImpulse = 5f;

    [Tooltip("If the player's speed is below this threshold the initial impulse can re-trigger.")]
    public float impulseRetriggerThreshold = 1.5f;

    // -------------------------------------------------------------------------
    [Header("Drag")]
    [Tooltip("Linear drag coefficient (ground). Force = -linearDragGround * v")]
    public float linearDragGround = 1f;

    [Tooltip("Quadratic drag coefficient (ground). Force = -quadDragGround * v²")]
    public float quadDragGround = 3f;

    [Tooltip("Linear drag coefficient (air). Force = -linearDragAir * v")]
    public float linearDragAir = 0.2f;

    [Tooltip("Quadratic drag coefficient (air). Force = -quadDragAir * v²")]
    public float quadDragAir = 0.5f;

    // -------------------------------------------------------------------------
    [Header("Turning")]
    [Tooltip("How quickly the velocity vector rotates toward the desired input direction (degrees/sec). " +
             "Lower = more plane-like sluggish turning.")]
    public float turnRate = 120f;

    // -------------------------------------------------------------------------
    [Header("Jumping")]
    [Tooltip("Impulse applied on each jump (first and second).")]
    public float jumpImpulse = 8f;

    [Tooltip("Maximum slope angle (degrees) at which the player is allowed to jump.")]
    public float maxJumpSlopeAngle = 45f;

    // -------------------------------------------------------------------------
    [Header("Ground Detection")]
    [Tooltip("How far below the player's feet to raycast for ground detection.")]
    public float groundCheckDistance = 0.15f;

    [Tooltip("Layer mask for ground detection raycasts.")]
    public LayerMask groundLayerMask = ~0;

    // -------------------------------------------------------------------------
    [Header("Camera / Mouse Look")]
    [Tooltip("Mouse look sensitivity.")]
    public float mouseSensitivity = 2f;

    [Tooltip("Maximum vertical look angle (degrees) from horizontal.")]
    public float maxPitchAngle = 85f;

    // -------------------------------------------------------------------------
    // Private state
    // -------------------------------------------------------------------------

    private Rigidbody rb;
    private Camera playerCamera;
    private CapsuleCollider capsule;

    private bool isGrounded;
    private bool canJump;          // grounded AND slope is gentle enough
    private float slopeAngle;

    private int jumpCount;         // 0 = no jumps used, 1 = first jump used
    private const int maxJumps = 2;

    private bool impulsePrimed;    // whether the next key-press will fire the initial impulse

    private float currentPitch;    // accumulated vertical camera angle (world-relative)
    
    private float _yaw;
    
    // We track horizontal velocity projected onto the planet surface to handle turning.
    // The actual physics velocity lives on the Rigidbody; we manipulate it each FixedUpdate.

    // -------------------------------------------------------------------------
    // Unity lifecycle
    // -------------------------------------------------------------------------

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();

        // Disable Unity's built-in gravity; we apply our own.
        rb.useGravity = false;
        rb.freezeRotation = true;   // We rotate the object ourselves.

        // Find the first Camera in children.
        playerCamera = GetComponentInChildren<Camera>();
        if (playerCamera == null)
            Debug.LogError("PlanetaryPlayerController: No Camera found as a child of this GameObject.");

        impulsePrimed = true;
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        HandleMouseLook();

        if (Input.GetButtonDown("Jump"))
            TryJump();
    }

    private void FixedUpdate()
    {
        if (planetCenter == null) return;

        AlignToPlanet();
        CheckGround();
        ApplyGravity();
        ApplyMovement();
        ApplyDrag();
    }

    // -------------------------------------------------------------------------
    // Planet orientation
    // -------------------------------------------------------------------------

    /// <summary>
    /// Rotates the player GameObject so that its local "up" always points away
    /// from the planet center. This is what keeps the first-person view natural
    /// with no strange roll, regardless of where on the planet the player stands.
    /// </summary>
    private void AlignToPlanet()
    {
        Vector3 up = (transform.position - planetCenter.position).normalized;
        Quaternion targetRotation = Quaternion.FromToRotation(transform.up, up) * transform.rotation;
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.fixedDeltaTime * 20f);
    }

    // -------------------------------------------------------------------------
    // Ground check
    // -------------------------------------------------------------------------

    private void CheckGround()
    {
        Vector3 up = (transform.position - planetCenter.position).normalized;

        // Raycast from just inside the capsule bottom toward the planet center.
        Vector3 rayOrigin = transform.position + up * 0.05f;
        float rayLength = capsule.height * 0.5f + groundCheckDistance;

        if (Physics.Raycast(rayOrigin, -up, out RaycastHit hit, rayLength, groundLayerMask,
                            QueryTriggerInteraction.Ignore))
        {
            isGrounded = true;
            slopeAngle = Vector3.Angle(hit.normal, up);
            Debug.Log("Slope angle: " + slopeAngle);
            canJump = slopeAngle <= maxJumpSlopeAngle;

            // Reset jump count when landing.
            jumpCount = 0;

            // Re-arm the impulse if speed is low enough.
            if (HorizontalSpeed() < impulseRetriggerThreshold)
                impulsePrimed = true;
        }
        else
        {
            isGrounded = false;
            canJump = jumpCount < maxJumps;
        }
    }

    // -------------------------------------------------------------------------
    // Gravity
    // -------------------------------------------------------------------------

    private void ApplyGravity()
    {
        Vector3 gravityDir = (planetCenter.position - transform.position).normalized;
        rb.AddForce(gravityDir * gravity, ForceMode.Acceleration);
    }

    // -------------------------------------------------------------------------
    // Movement & turning
    // -------------------------------------------------------------------------

    private void ApplyMovement()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        bool hasInput = (Mathf.Abs(h) > 0.01f || Mathf.Abs(v) > 0.01f);

        if (!hasInput) return;

        // Build the desired movement direction in world space.
        // We use the camera's forward and right projected onto the planet surface.
        Vector3 up = transform.up;
        Vector3 camForward = Vector3.ProjectOnPlane(playerCamera.transform.forward, up).normalized;
        Vector3 camRight   = Vector3.ProjectOnPlane(playerCamera.transform.right,   up).normalized;
        Vector3 desiredDir = (camForward * v + camRight * h).normalized;

        // --- Airplane-style turning ---
        // Rotate the horizontal velocity vector toward desiredDir at turnRate,
        // preserving speed. The small residual of the old direction is implicit
        // because we only rotate by (turnRate * dt) degrees per frame.
        Vector3 horizontalVel = Vector3.ProjectOnPlane(rb.velocity, up);
        float speed = horizontalVel.magnitude;

        Vector3 newHorizDir;
        if (speed > 0.01f)
        {
            float maxDegrees = turnRate * Time.fixedDeltaTime;
            newHorizDir = Vector3.RotateTowards(horizontalVel.normalized, desiredDir, maxDegrees * Mathf.Deg2Rad, 0f);
        }
        else
        {
            newHorizDir = desiredDir;
        }

        // --- Initial impulse ---
        if (isGrounded && impulsePrimed)
        {
            // Fire the impulse in the desired direction and discard the old horizontal velocity.
            Vector3 verticalVel = Vector3.Project(rb.velocity, up);
            rb.velocity = verticalVel + newHorizDir * initialImpulse;
            impulsePrimed = false;
        }

        // --- Applied force ---
        bool shifted = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        float force;
        if (isGrounded)
            force = shifted ? groundForceShift : groundForce;
        else
            force = shifted ? airForceShift : airForce;

        rb.AddForce(newHorizDir * force, ForceMode.Acceleration);
    }

    // -------------------------------------------------------------------------
    // Drag  (quadratic + linear, applied to horizontal velocity only)
    // -------------------------------------------------------------------------

    private void ApplyDrag()
    {
        Vector3 up = transform.up;
        Vector3 horizontalVel = Vector3.ProjectOnPlane(rb.velocity, up);
        float speed = horizontalVel.magnitude;

        if (speed < 0.001f) return;

        float linearCoef = isGrounded ? linearDragGround : linearDragAir;
        float quadCoef   = isGrounded ? quadDragGround   : quadDragAir;

        // Total drag magnitude: F_drag = linearCoef*v + quadCoef*v²
        float dragMagnitude = linearCoef * speed + quadCoef * speed * speed;

        // Apply as a force opposing horizontal motion.
        Vector3 dragForce = -horizontalVel.normalized * dragMagnitude;
        rb.AddForce(dragForce, ForceMode.Acceleration);
    }

    // -------------------------------------------------------------------------
    // Jumping
    // -------------------------------------------------------------------------

    private void TryJump()
    {
        bool allowedBySlope = canJump;   // canJump already encodes isGrounded + slope check
        bool allowedByCount = jumpCount < maxJumps;

        // First jump: must be grounded and slope OK.
        // Second jump: must have already used first jump (not grounded).
        if (!isGrounded && jumpCount < maxJumps)
        {
            Debug.Log("Jump in the air");
        }else if(jumpCount == 0 && !allowedBySlope)
        {
            Debug.Log("can not jump,"+"jumpCount="+jumpCount+", allowedBySlope="+allowedBySlope);
            return;
        }else if (!allowedByCount)
        {
            Debug.Log("Not allowed,"+"jumpCount = "+jumpCount);
            return;
        }

        // Remove existing vertical velocity (downward) so jumps feel consistent.
        // Vector3 up = (transform.position - planetCenter.position).normalized;
        Vector3 up = transform.up;
        Vector3 verticalVel = Vector3.Project(rb.velocity, up);
        if (Vector3.Dot(verticalVel, up) < 0)
            rb.velocity -= verticalVel;   // strip downward component

        rb.AddForce(up * jumpImpulse, ForceMode.VelocityChange);
        jumpCount++;
        impulsePrimed = false;   // don't fire ground impulse right after a jump
    }

    // -------------------------------------------------------------------------
    // Mouse look  (first-person, planet-relative)
    // -------------------------------------------------------------------------

    /// <summary>
    /// Handles mouse look entirely in the player's local coordinate frame.
    /// Horizontal mouse → yaw the player GameObject around its local up axis.
    /// Vertical mouse   → pitch the camera child around its local right axis.
    /// This guarantees no roll regardless of planet position.
    /// </summary>
    private void HandleMouseLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;
    
        // Yaw: rotate the entire player around its own up axis.
        transform.Rotate(Vector3.up, mouseX, Space.Self);
    
        // Pitch: accumulate and clamp, then set camera local rotation.
        currentPitch -= mouseY;
        currentPitch = Mathf.Clamp(currentPitch, -maxPitchAngle, maxPitchAngle);
    
        // Apply pitch only to the camera (child), not the player body.
        playerCamera.transform.localRotation = Quaternion.Euler(currentPitch, 0f, 0f);
    }

    // -------------------------------------------------------------------------
    // Utilities
    // -------------------------------------------------------------------------

    private float HorizontalSpeed()
    {
        Vector3 up = transform.up;
        return Vector3.ProjectOnPlane(rb.velocity, up).magnitude;
    }
}