using UnityEngine;

public class FreeFlightCamera6DOF : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 20f;
    public float boostMultiplier = 4f;

    [Header("Rotation")]
    public float mouseSensitivity = 2.0f;
    public float rollSpeed = 90f;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        HandleCursor();
        HandleRotation();
        HandleMovement();
        
        
    }

    void HandleRotation()
    {
        if (!isControlling)
        {
            return;
        }
        float mouseX = Input.GetAxis("Mouse X");
        float mouseY = Input.GetAxis("Mouse Y");

        float pitch = -mouseY * mouseSensitivity;
        float yaw   =  mouseX * mouseSensitivity;

        float roll = 0f;
        if (Input.GetKey(KeyCode.Q))
            roll += rollSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.E))
            roll -= rollSpeed * Time.deltaTime;

        Quaternion deltaRotation =
            Quaternion.AngleAxis(pitch, transform.right) *
            Quaternion.AngleAxis(yaw,   transform.up) *
            Quaternion.AngleAxis(roll,  transform.forward);

        transform.rotation = deltaRotation * transform.rotation;
    }

    void HandleMovement()
    {
        if (!isControlling)
        {
            return;
        }
        float speed = moveSpeed;
        if (Input.GetKey(KeyCode.LeftShift))
            speed *= boostMultiplier;

        Vector3 input = new Vector3(
            Input.GetAxisRaw("Horizontal"),
            0f,
            Input.GetAxisRaw("Vertical")
        );

        if (Input.GetKey(KeyCode.Space))
            input.y += 1f;
        if (Input.GetKey(KeyCode.LeftControl))
            input.y -= 1f;

        Vector3 movement =
            transform.right * input.x +
            transform.up * input.y +
            transform.forward * input.z;

        transform.position += movement * speed * Time.deltaTime;
    }

    private bool isControlling=true;
    void HandleCursor()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (isControlling)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                isControlling = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                isControlling = true;
            }
        }
    }
}