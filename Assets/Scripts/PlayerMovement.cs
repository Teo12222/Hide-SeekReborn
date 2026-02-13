
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(NetworkObject))]
public class PlayerMovement : NetworkBehaviour
{
    [Header("References")]
    public Transform cameraPivot; 

    [Header("Movement")]
    public float walkSpeed = 4f;
    public float sprintSpeed = 7f;
    public float jumpHeight = 1.2f;
    public float gravity = -9.81f;

    [Header("Look")]
    public float lookSensitivity = 1.0f;
    public float lookClamp = 85f;
    public bool invertY = false;

    InputSystem_Actions input;

    // Local (owner) input buffers
    private Vector2 moveInputLocal;
    private Vector2 lookInputLocal;
    private bool sprintHeldLocal;
    private bool jumpPressedLocal;

    // Local-only camera pitch (owner visual)
    private float localPitch;

    // Server-side state
    private CharacterController cc;
    private Animator anim;
    private Vector3 serverVelocity; // gravity/jump
    private float serverYaw;        // yaw in degrees
    private float serverPitch;

    private Camera _cam;
    private AudioListener _listener;

    private void Awake()
    {
        anim = GetComponent<Animator>();
        cc = GetComponent<CharacterController>();

        if (cameraPivot == null)
        {
            var cam = GetComponentInChildren<Camera>();
            if (cam) cameraPivot = cam.transform;
        }
        _cam = cameraPivot ? cameraPivot.GetComponentInChildren<Camera>() : GetComponentInChildren<Camera>();
        _listener = _cam ? _cam.GetComponent<AudioListener>() : null;

        // Setup generated inputs
        input = new InputSystem_Actions();
        input.Player.Move.performed += ctx => moveInputLocal = ctx.ReadValue<Vector2>();
        input.Player.Move.canceled += ctx => moveInputLocal = Vector2.zero;

        input.Player.Look.performed += ctx => lookInputLocal = ctx.ReadValue<Vector2>();
        input.Player.Look.canceled += ctx => lookInputLocal = Vector2.zero;

        input.Player.Sprint.started += _ => sprintHeldLocal = true;
        input.Player.Sprint.canceled += _ => sprintHeldLocal = false;

        input.Player.Jump.performed += _ => jumpPressedLocal = true;
    }

    public override void OnNetworkSpawn()
    {
        // Server chooses spawn position/rotation (multiple supported via SpawnUtil)
        if (IsServer)
        {
            GameObject[] spawnPoint = GameObject.FindGameObjectsWithTag("Spawn");
            Transform spawn = spawnPoint[0].transform;
            foreach (var pont in spawnPoint)
            {
                Debug.Log("B");
                Collider[] rays = Physics.OverlapSphere(pont.transform.position, 1f);
                bool next = false;
                foreach (var hit in rays)
                {
                    Debug.Log("C");
                    if (hit.tag == "Player")
                    {
                        next = true;
                        break;
                    }
                }
                if (next) continue;

                Debug.Log("D");
                spawn = pont.transform;
                break;
            }

            Debug.Log("E");
            if (spawn != null)
            {
                cc.enabled = false;
                transform.SetPositionAndRotation(spawn.position, spawn.rotation);
                serverYaw = transform.eulerAngles.y;
                cc.enabled = true;
            }
        }

        // Enable/disable local control bits
        ConfigureLocalPresentation(IsOwner);
        // CharacterController should only be active on server in server-authoritative setup
        cc.enabled = IsServer;
    }

    private void ConfigureLocalPresentation(bool enableOwnerView)
    {
        if (enableOwnerView)
        {
            input.Player.Enable();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            input.Player.Disable();
        }

        if (_cam) _cam.enabled = enableOwnerView;
        if (_listener)
        {
            _listener.enabled = enableOwnerView;
        }
        else if (enableOwnerView && _cam && _cam.GetComponent<AudioListener>() == null)
        {
            _cam.gameObject.AddComponent<AudioListener>();
        }
    }

    private void OnDisable()
    {
        input.Player.Disable();
    }

    private void OnEnable()
    {
        input.Player.Enable();

    }

    private void Update()
    {
        if (IsOwner)
        {
            // Owner updates local camera pitch for instant feedback (no root movement here)
            ApplyLocalCameraPitch(lookInputLocal);
            // Send input to server
            SendInputToServer(moveInputLocal, lookInputLocal, sprintHeldLocal, jumpPressedLocal);
            jumpPressedLocal = false; // consume
        }

        if (!IsServer) return;

        // Server sim: apply movement based on last received input
        ServerSimulate();
    }

    private void ApplyLocalCameraPitch(Vector2 look)
    {
        if (!cameraPivot) return;

        float pitchDelta = look.y * lookSensitivity * 100f * Time.deltaTime;
        if (!invertY) pitchDelta = -pitchDelta;

        localPitch = Mathf.Clamp(localPitch + pitchDelta, -lookClamp, lookClamp);
        cameraPivot.localRotation = Quaternion.Euler(localPitch, 0f, 0f);
        // Do NOT rotate root yaw locally in server-authoritative flow.
    }

    private void ServerSimulate()
    {
        // Move
        bool grounded = cc.isGrounded;
        if (grounded && serverVelocity.y < 0f)
            serverVelocity.y = -2f;

        // Movement vector from last applied input (set by RPC)
        Vector3 forward = Quaternion.Euler(0f, serverYaw, 0f) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0f, serverYaw, 0f) * Vector3.right;

        Vector3 planar = (serverMove.x * right + serverMove.y * forward);
        float speed = serverSprint ? sprintSpeed : walkSpeed;

        anim.SetFloat("speed", (planar.normalized * speed).magnitude);
        cc.Move(planar.normalized * speed * Time.deltaTime);

        if (serverJump && grounded)
        {
            anim.SetBool("jump", true);
            serverVelocity.y = Mathf.Sqrt(2f * jumpHeight * -gravity);
        }
        else if (!grounded)
            anim.SetBool("jump", false);
        serverJump = false;

        serverVelocity.y += gravity * Time.deltaTime;
        cc.Move(serverVelocity * Time.deltaTime);

        // Apply yaw from look input accumulated this frame
        transform.rotation = Quaternion.Euler(0f, serverYaw, 0f);

        // Optional: also store pitch if you have a networked head/weapon to tilt remotely.
        if (cameraPivot != null && IsServer)
        {
            // For server visual (head/arms), clamp similarly:
            serverPitch = Mathf.Clamp(serverPitch, -lookClamp, lookClamp);
            cameraPivot.localRotation = Quaternion.Euler(serverPitch, 0f, 0f);
        }
    }

    // ---- Input state on server ----
    private Vector2 serverMove;
    private bool serverSprint;
    private bool serverJump;

    // Owner sends inputs to server
    private void SendInputToServer(Vector2 move, Vector2 look, bool sprint, bool jump)
    {
        // Host shortcut: apply directly
        if (IsServer)
        {
            ApplyInputOnServer(move, look, sprint, jump);
        }
        else
        {
            SubmitInputServerRpc(move, look, sprint, jump);
        }
    }

    private void ApplyInputOnServer(Vector2 move, Vector2 look, bool sprint, bool jump)
    {
        serverMove = move;
        serverSprint = sprint;
        serverJump |= jump; // keep one-shot jump

        // Accumulate yaw/pitch from look
        float yawDelta = look.x * lookSensitivity * 100f * Time.deltaTime;
        serverYaw += yawDelta;

        float pitchDelta = look.y * lookSensitivity * 100f * Time.deltaTime;
        if (!invertY) pitchDelta = -pitchDelta;
        serverPitch = Mathf.Clamp(serverPitch + pitchDelta, -lookClamp, lookClamp);
    }

    [ServerRpc]
    private void SubmitInputServerRpc(Vector2 move, Vector2 look, bool sprint, bool jump)
    {
        ApplyInputOnServer(move, look, sprint, jump);
    }
}

