using System.Collections;
using Unity.Netcode;
using Unity.VisualScripting;
using UnityEngine;

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    [SerializeField] float hideTime = 30f;
    [SerializeField] float searchTime = 180f;

    Vector3 teleportPosition;
    int readiedPlayers;

    private void Awake()
    {
        readiedPlayers = 0;
        // Robust singleton for networked contexts:
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[GameManager] Duplicate instance destroyed.");
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

    }

    private void Update()
    {
        if (IsServer)
        {
            if (readiedPlayers >= NetworkManager.Singleton.ConnectedClients.Count)
            {
                // Calculate size of terrain and where the middle is and set 
                teleportPosition = new Vector3(160, 160, 160);
                GenerateMeshClientRpc();
                GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
                foreach (GameObject p in players)
                {
                    CharacterController cc = p.GetComponent<CharacterController>();
                    if (p.GetComponent<PlayerStateController>().selectedZone == ZONES.HIDER)
                    {
                        cc.enabled = false;
                        p.transform.position = teleportPosition;
                    }
                    cc.enabled = true;
                }
                readiedPlayers = 0;
                StartCoroutine(WaitForSeekerStart());
            }
        }
    }

    IEnumerator WaitForSeekerStart()
    {
        yield return new WaitForSeconds(hideTime);
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            CharacterController cc = p.GetComponent<CharacterController>();
            if (p.GetComponent<PlayerStateController>().selectedZone == ZONES.SEEKER)
            {
                cc.enabled = false;
                p.transform.position = teleportPosition;
            }
            cc.enabled = true;
        }
    }

    [ClientRpc]
    void GenerateMeshClientRpc()
    {
        FindAnyObjectByType<MeshGenerator>().SetSeed(0);
    }


    [Rpc(SendTo.Server, InvokePermission=RpcInvokePermission.Everyone)]
    public void ReadiedPlayerServerRpc()
    {
        readiedPlayers++;
    }

}
