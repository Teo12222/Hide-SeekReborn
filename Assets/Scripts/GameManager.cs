using System.Collections;
using Unity.Netcode;
using Unity.VisualScripting;
using UnityEngine;

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    [SerializeField] float hideTime = 30f;
    [SerializeField] float searchTime = 180f;

    public Vector3 teleportPosition { get; private set; }
    int readiedPlayers;
    public bool gameStarted {get; private set;}
    public int amountOfHiders {get; set;}

    private void Awake()
    {
        readiedPlayers = 0;
        amountOfHiders = 0;
        gameStarted = false;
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
                        amountOfHiders++;
                    }
                    cc.enabled = true;
                }
                readiedPlayers = 0; 
                gameStarted = true;
                StartCoroutine(WaitForSeekerStart());
            }
            if (gameStarted && amountOfHiders == 0)
            {
                EndGame(true);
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
        StartCoroutine(WaitForEndOfTime());
    }

    IEnumerator WaitForEndOfTime()
    {
        yield return new WaitForSeconds(searchTime);
        EndGame(false);
    }

    void EndGame(bool seekerVictory)
    {
        gameStarted = false;
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            CharacterController cc = p.GetComponent<CharacterController>();
            
            // TODO: Redo inital teleport function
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
                p.transform.position = spawn.position;
                cc.enabled = true;
            }
            p.GetComponent<PlayerStateController>().ReturnToHubClientRpc();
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
