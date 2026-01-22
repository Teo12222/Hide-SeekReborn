using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class Shapeshift : NetworkBehaviour
{
    private InputAction fire;
    private InputAction shoot;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private Transform castPoint;
    [SerializeField] private float shapeshiftRange = 3f;
    [SerializeField] private float blindRange = 10f;
    [SerializeField] GameObject austronat;
    [SerializeField] GameObject genericItem;
    [SerializeField] GameObject gun;

    MeshFilter filter;
    MeshRenderer meshRenderer;
    MeshCollider meshCollider;
    ObjectPointScan pointScan;

    private string ownerActionMapName = "Player"; // set to your map name


    private void Awake()
    {
        filter = genericItem.GetComponent<MeshFilter>();
        meshRenderer = genericItem.GetComponent<MeshRenderer>();
        meshCollider = genericItem.GetComponent<MeshCollider>();
        pointScan = genericItem.GetComponent<ObjectPointScan>();
        // Make sure we actually have a PlayerInput reference at runtime
        if (!playerInput) playerInput = GetComponent<PlayerInput>();
    }

    public override void OnNetworkSpawn()
    {
        // Enable input only for the local owner on this client
        if (IsClient)
        {
            if (IsOwner)
                EnableOwnerInput();
            else
                DisableNonOwnerInput();
        }
    }

    private void EnableOwnerInput()
    {
        if (!playerInput)
        {
            Debug.LogError("[Shapeshit] No PlayerInput found on owner.");
            return;
        }

        // Prevent PlayerInput from auto-switching devices/schemes mid-session
        playerInput.neverAutoSwitchControlSchemes = true;

        // Make sure the correct action map is active
        if (!string.IsNullOrEmpty(ownerActionMapName) &&
            playerInput.currentActionMap?.name != ownerActionMapName)
        {
            playerInput.SwitchCurrentActionMap(ownerActionMapName);
        }

        // Get and enable the Attack action explicitly
        fire = playerInput.actions?["Attack"];
        shoot = playerInput.actions?["Shoot"];
        if (fire == null)
        {
            Debug.LogError("[Shapeshit] 'Attack' action not found in the current action map.");
            return;
        }

        // Enable either the whole map or the single action
        if (!fire.actionMap.enabled) fire.actionMap.Enable();
        if (!fire.enabled) fire.Enable();
        // Enable either the whole map or the single action
        if (!shoot.actionMap.enabled) shoot.actionMap.Enable();
        if (!shoot.enabled) shoot.Enable();

        // Recommended: use events so you don't have to poll every frame
        fire.performed += OnFirePerformed;

        shoot.performed += OnShoot;
    }

    private void DisableNonOwnerInput()
    {
        // On this client, this object represents a remote player. Disable their PlayerInput
        // so it doesn't try to pair with local devices.
        if (playerInput)
        {
            // Option 1: disable the component outright.
            playerInput.enabled = false;

            // Option 2 (if you need PlayerInput for something else): just disable maps.
            // foreach (var map in playerInput.actions.actionMaps) map.Disable();
        }
    }

    private void OnFirePerformed(InputAction.CallbackContext ctx)
    {
        PerformCastAndShapeshiftServerRpc();
    }

    [ServerRpc]
    void PerformCastAndShapeshiftServerRpc()
    {

        if (!Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, shapeshiftRange))
            return;

        if (!hit.collider.CompareTag("ItemShapeshift"))
            return;

        var itemScript = hit.collider.GetComponent<ItemScript>();
        if (itemScript == null || !itemScript.item.canShapeshift)
            return;

        NetworkObject itemNetObj = itemScript.NetworkObject;

        UpdateMeshesClientRpc(
            new NetworkObjectReference(itemNetObj),
            hit.transform.parent.localScale
        );

    }


    [ClientRpc]
    void UpdateMeshesClientRpc(NetworkObjectReference itemRef, Vector3 newTransformScale)
    {
        if (!itemRef.TryGet(out NetworkObject netObj))
            return;

        ItemScript itemScript = netObj.GetComponent<ItemScript>();
        if (itemScript == null)
            return;

        Item item = itemScript.item;

        Mesh mesh = item.item.GetComponent<MeshFilter>().sharedMesh;
        filter.mesh = mesh;
        meshRenderer.material = item.item.GetComponent<MeshRenderer>().sharedMaterial;
        meshCollider.sharedMesh = mesh;

        genericItem.transform.localScale = newTransformScale;
        pointScan.UpdateMesh(item.verticesTooKeep);
    }


    private void OnShoot(InputAction.CallbackContext ctx)
    {
        PerformCastAndBlindServerRpc();
    }

    [ServerRpc]
    void PerformCastAndBlindServerRpc()
    {
        RaycastHit[] hits = Physics.RaycastAll(transform.position, transform.forward, blindRange);
        if (hits.Length > 0) 
        {
            foreach (RaycastHit cursorHit in hits)
            {
                Debug.Log("BlindHit");
                if (cursorHit.collider.tag == "Player")
                {
                    Debug.Log("BlindPlayer");
                    cursorHit.transform.GetComponent<PlayerStateController>().BlindClientRpc();
                }
            }
        }
    }

    private void OnEnable()
    {
        austronat?.SetActive(false);
        genericItem?.SetActive(true);
        if (IsClient)
            if (IsOwner)
            {
                EnableOwnerInput();
                gun?.SetActive(true);
                Debug.Log("ShowGun");
            }
    }

    private void OnDisable()
    {
        austronat?.SetActive(true);
        genericItem?.SetActive(false);
        gun?.SetActive(false);
        // clean up event subscriptions
        if (fire != null)
        {
            fire.performed -= OnFirePerformed;
            shoot.performed -= OnShoot;
        }
    }

}
