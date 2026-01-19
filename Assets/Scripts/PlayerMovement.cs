
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    public Transform cameraPivot;
    public float walkSpeed = 4f;
    public float sprintSpeed = 7f;
    public float jumpHeight = 1.2f;
    public float gravity = -9.81f;
    public float lookSensitivity = 1.0f;
    public float lookVerticalClamp = 85f;

    private CharacterController controller;
    private InputSystem_Actions inputs;
    private Vector2 moveInput;
    private Vector2 lookInput;
    private bool sprintHeld;
    private bool jumpQueued;
    private float xRotation;
    private Vector3 velocity;
    private bool isGrounded;
    private Animator anim;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        inputs = new InputSystem_Actions();

        inputs.Player.Move.performed += ctx => moveInput = ctx.ReadValue<Vector2>();
        inputs.Player.Move.canceled += ctx => moveInput = Vector2.zero;

        inputs.Player.Look.performed += ctx => lookInput = ctx.ReadValue<Vector2>();
        inputs.Player.Look.canceled += ctx => lookInput = Vector2.zero;

        inputs.Player.Sprint.started += ctx => sprintHeld = true;
        inputs.Player.Sprint.canceled += ctx => sprintHeld = false;

        inputs.Player.Jump.performed += ctx => jumpQueued = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        anim = GetComponent<Animator>();    
    }

    private void OnEnable() => inputs.Player.Enable();
    private void OnDisable() => inputs.Player.Disable();

    private void Update()
    {
        HandleLook();
        HandleMovement();
    }

    private void HandleLook()
    {
        Vector2 delta = lookInput * lookSensitivity;
        float mouseX = delta.x * Time.deltaTime * 100f;
        float mouseY = delta.y * Time.deltaTime * 100f;

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -lookVerticalClamp, lookVerticalClamp);
        if (cameraPivot != null)
            cameraPivot.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        transform.Rotate(Vector3.up * mouseX);
    }

    private void HandleMovement()
    {
        isGrounded = controller.isGrounded;
        if (isGrounded && velocity.y < 0f) velocity.y = -2f;

        Vector3 input = new Vector3(moveInput.x, 0f, moveInput.y);
        Vector3 move = (transform.right * input.x + transform.forward * input.z);
        float speed = sprintHeld ? sprintSpeed : walkSpeed;
        controller.Move(move.normalized * speed * Time.deltaTime);
        anim.SetFloat("speed", (move.normalized * speed).magnitude);
        if (jumpQueued && isGrounded)
        {
            velocity.y = Mathf.Sqrt(2f * jumpHeight * -gravity);
            anim.SetBool("jump", true);
        }
        else if (isGrounded)
            anim.SetBool("jump", false);
        jumpQueued = false;

        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }
}

