using NUnit.Framework.Internal.Execution;
using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class Shapeshift : NetworkBehaviour
{
    private InputAction fire;
    private InputAction shoot;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private Transform castPoint;
    [SerializeField] private float shapeshiftRange = 3f;
    [SerializeField] private float blindRange = 10f;
    [SerializeField] private float blindRayDuration = 0.3f;
    [SerializeField] private float blindCooldown = 10f;
    [SerializeField] GameObject austronat;
    [SerializeField] GameObject genericItem;
    [SerializeField] GameObject gun;
    [Header("UI")]
    [SerializeField] Image playerImage;
    [SerializeField] GameObject cooldown;
    [SerializeField] Image cooldownImage;
    [SerializeField] TextMeshProUGUI cooldownText;
    float currentCooldown = -1;
    NetworkVariable<bool> canShoot = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    LineRenderer lineRenderer;
    [Header("Sounds")]
    [SerializeField] string blindSound;
    [SerializeField] string reloadSound;
    [SerializeField] string transformSound;
    MeshFilter filter;
    MeshRenderer meshRenderer;
    MeshCollider meshCollider;
    ObjectPointScan pointScan;

    private string ownerActionMapName = "Player"; // set to your map name


    private void Awake()
    {
        cooldown.SetActive(false);
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.enabled = false;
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
        PerformCastAndShapeshiftServerRpc(transform.forward);
        SoundManager.Instance.PlaySoundClip(transformSound, transform.position, 0.5f);
    }

    [ServerRpc]
    void PerformCastAndShapeshiftServerRpc(Vector3 forward)
    {
        if (!Physics.Raycast(transform.position, forward, out RaycastHit hit, shapeshiftRange))
            return;

        if (!hit.collider.CompareTag("ItemShapeshift"))
            return;


        ItemScript itemScript = hit.collider.GetComponent<ItemScript>();
        if (itemScript == null)
            return;

        Item item = ItemDatabase.Instance.Get(itemScript.itemId);
        if (item == null || !item.canShapeshift)
            return;


        UpdateMeshesClientRpc(
            item.id,
            hit.transform.localScale
        );

    }


    [ClientRpc]
    void UpdateMeshesClientRpc(int id, Vector3 newTransformScale)
    {
        Item item = ItemDatabase.Instance.Get(id);
        if (item == null)
            return;

        Mesh mesh = item.item.GetComponent<MeshFilter>().sharedMesh;
        filter.mesh = mesh;
        meshRenderer.material = item.item.GetComponent<MeshRenderer>().sharedMaterial;
        meshCollider.sharedMesh = mesh;

        genericItem.transform.localScale = newTransformScale;
        pointScan.UpdateMesh(item.verticesTooKeep);
        playerImage.sprite = item.itemImage;
    }

    private void OnShoot(InputAction.CallbackContext ctx)
    {
        PerformCastAndBlindServerRpc(transform.forward);
    }

    [ServerRpc]
    void PerformCastAndBlindServerRpc(Vector3 forward)
    {
        if (!canShoot.Value) return;
        Vector3 endRayPos = transform.position + forward * blindRange;
        RaycastHit[] hits = Physics.RaycastAll(transform.position, forward, blindRange);
        if (hits.Length > 0) 
        {
            foreach (RaycastHit cursorHit in hits)
            {
                Debug.Log(
                cursorHit.transform.name);
                if (cursorHit.transform.gameObject.GetComponent<Collider>().enabled && cursorHit.collider.tag == "Player")
                {
                    Debug.Log("BlindPlayer");
                    cursorHit.transform.GetComponent<PlayerStateController>().BlindClientRpc();
                    endRayPos = cursorHit.point;
                }
            }
        }
        ShowBlindRayClientRpc(castPoint.position, endRayPos);
        SoundManager.Instance.PlaySoundClipClientRpc(blindSound, transform.position, 0.5f);
    }

    [ClientRpc]
    void ShowBlindRayClientRpc(Vector3 start, Vector3 end)
    {
        lineRenderer.enabled = true;
        lineRenderer.SetPositions(new Vector3[]{ start, end});
        StartCoroutine(BlindRayAnim(start, end));
        if (IsOwner)
        {
            StartCoroutine(BlindCooldown());
        }
    }

    IEnumerator BlindRayAnim(Vector3 start, Vector3 end)
    {
        float elapsed = 0f;
        while(elapsed < blindRayDuration)
        {
            lineRenderer.SetPosition(1, Vector3.Lerp(start, end, elapsed / blindRayDuration));
            elapsed += Time.deltaTime;
            yield return null;
        }
        lineRenderer.enabled = false;
    } 

    IEnumerator BlindCooldown()
    {
        canShoot.Value = false;
        cooldown.SetActive(true);
        if (currentCooldown < 0) currentCooldown = blindCooldown;
        while (currentCooldown >= 0)
        {
            currentCooldown -= Time.deltaTime;
            cooldownText.text = ((int)(currentCooldown + 0.5f)).ToString();
            cooldownImage.fillAmount = 1 - currentCooldown / blindCooldown;
            yield return null;
        }
        canShoot.Value = true;
        cooldown.SetActive(false);
        SoundManager.Instance.PlaySoundClip(reloadSound, transform.position, 1f);
    }

    private void OnEnable()
    {
        austronat?.SetActive(false);
        genericItem?.SetActive(true);
        if (IsClient)
        {
            if (IsOwner)
            {
                EnableOwnerInput();
                gun?.SetActive(true);
                Debug.Log("ShowGun");
            }
        }
        if (currentCooldown >= 0) StartCoroutine(BlindCooldown());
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
