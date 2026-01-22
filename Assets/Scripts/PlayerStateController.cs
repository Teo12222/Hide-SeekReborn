using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;


public enum ZONES
{
    HIDER,
    SEEKER
}

public class PlayerStateController : NetworkBehaviour
{
    [SerializeField] GameObject blindImage;
    [SerializeField] GameObject lidarScanner;
    [SerializeField] GameObject shapeshift;
    [SerializeField] int maxHealth;


    [SerializeField] private PlayerInput playerInput;
    InputAction ready;
    InputAction previous1;
    InputAction next2;

    CharacterController cc;
    public NetworkVariable<int> health = new NetworkVariable<int>(0);

    private string ownerActionMapName = "Player"; // set to your map name

    Collider col;

    public ZONES selectedZone { get; private set; }
    bool inside=false;
    bool playing = false;

    private void Awake()
    {
        cc = GetComponent<CharacterController>();
        col = GetComponent<Collider>();
    }

    public override void OnNetworkSpawn()
    {
        blindImage.SetActive(false);
        lidarScanner.SetActive(true);
        shapeshift.SetActive(false);
        if (IsServer) health.Value = maxHealth;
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
            Debug.LogError("[PlayerStateController] No PlayerInput found on owner.");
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
        ready = playerInput.actions?["Ready"];
        previous1 = playerInput.actions?["Previous"];
        next2 = playerInput.actions?["Next"];
        if (ready == null)
        {
            Debug.LogError("[PlayerStateController] 'Ready' action not found in the current action map.");
            return;
        }

        // Enable either the whole map or the single action
        if (!ready.actionMap.enabled) ready.actionMap.Enable();
        if (!ready.enabled) ready.Enable();
        // Enable either the whole map or the single action
        if (!previous1.actionMap.enabled) previous1.actionMap.Enable();
        if (!previous1.enabled) previous1.Enable();
        // Enable either the whole map or the single action
        if (!next2.actionMap.enabled) next2.actionMap.Enable();
        if (!next2.enabled) next2.Enable();

        // Recommended: use events so you don't have to poll every frame
        ready.performed += Ready;
        previous1.performed += PreviousSeeker;
        next2.performed += NextHider;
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

    private void OnEnable()
    {
        if (IsClient)
            if (IsOwner)
                EnableOwnerInput();
    }

    private void OnDisable()
    {
        // clean up event subscriptions
        if (ready != null)
            ready.performed -= Ready;
        if (previous1 != null)
            previous1.performed -= PreviousSeeker;
        if (next2 != null)
            next2.performed -= NextHider;
    }

    private void Update()
    {
        if (IsServer)
        {
            if (health.Value <= 0)
            {
                SpawnSeekerClientRpc();
                health.Value = maxHealth;
                // Teleport to middle
                cc.enabled = false;
                transform.position =  GameManager.Instance.teleportPosition;
                cc.enabled = true;
                GameManager.Instance.amountOfHiders--;
            }
        }
    }

    [ClientRpc]
    public void BlindClientRpc()
    {
        if (IsOwner)
        {
            blindImage.SetActive(true);
            StopAllCoroutines();
            StartCoroutine(WaitForBlindStop());
        }
    }

    IEnumerator WaitForBlindStop()
    {
        yield return new WaitForSeconds(2.5f);
        blindImage.SetActive(false);
    }

    void StartGame()
    {
        // Assign/Reset HP
        //Tp straight away if Hider to middle.
        // Also geenrate mesh here

        // If Seeker put a 30second timer and then spawn

        // Either way give back character controller 
    }

    [ClientRpc]
    void SpawnHiderClientRpc()
    {
        Debug.Log("Hider");
        col.enabled = false;
        lidarScanner.SetActive(false);
        shapeshift.SetActive(true);
    }

    [ClientRpc]
    void SpawnSeekerClientRpc()
    {
        Debug.Log("Seeker");
        col.enabled = true;
        shapeshift.SetActive(false);
        lidarScanner.SetActive(true);
    }

    [ServerRpc]
    void SpawnHiderServerRpc()
    {
        SpawnHiderClientRpc();
        selectedZone = ZONES.HIDER;
    }

    [ServerRpc]
    void SpawnSeekerServerRpc()
    {
        SpawnSeekerClientRpc();
        selectedZone = ZONES.SEEKER;
    }

    void PreviousSeeker(InputAction.CallbackContext ctx)
    {
        if (playing) return;
        Debug.Log("SeekerHelp");
        SpawnSeekerServerRpc();
    }

    void NextHider(InputAction.CallbackContext ctx)
    {
        if (playing) return;
        Debug.Log("HiderHelp");
        SpawnHiderServerRpc();
    }

    void Ready(InputAction.CallbackContext ctx)
    {
        if (!inside) return;
        Debug.Log("Ready");
        // Stop character controller (this should stop movement)
        //cc.enabled = false; nvm
        // Assign the role depending on where the player is
        switch (selectedZone)
        {
            case ZONES.HIDER:
                SpawnHiderServerRpc();
                break;
            case ZONES.SEEKER:
                SpawnSeekerServerRpc();
                break;
        }
        GameManager.Instance.ReadiedPlayerServerRpc();
        // Stop players from getting ready again or changing selection
        playing = true;
    }

    [ClientRpc]
    public void ReturnToHubClientRpc()
    {
        if (IsOwner)
        {
            playing = false;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Hider"))
        {
            selectedZone = ZONES.HIDER;
            inside = true;
        }
        else if (other.CompareTag("Seeker"))
        {
            selectedZone = ZONES.SEEKER;
            inside = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Hider"))
        {
            selectedZone = ZONES.HIDER;
            inside = false;
        }
        else if (other.CompareTag("Seeker"))
        {
            selectedZone = ZONES.SEEKER;
            inside = false;
        }
    }
}
