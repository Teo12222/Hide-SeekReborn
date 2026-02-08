using System.Collections;
using Unity.Netcode;
using Unity.VisualScripting;
using UnityEngine;

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    [SerializeField] float hideTime = 30f;
    [SerializeField] float searchTime = 180f;
    [SerializeField] GameObject scanPoint;

    public Vector3 teleportPosition { get; private set; }
    int readiedPlayers;
    public bool gameStarted {get; private set;}
    public int amountOfHiders {get; set;}

    [HideInInspector] public NetworkVariable<float> timer = new NetworkVariable<float>(0);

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
        //DontDestroyOnLoad(gameObject);

    }

    private void Update()
    {
        if (IsServer)
        {
            int amountOfPlayers = NetworkManager.Singleton.ConnectedClients.Count;
            if (readiedPlayers >= amountOfPlayers)
            {
                // Calculate size of terrain and where the middle is and set teleport position, and move 
                int size = (int)Mathf.Lerp(10f, 32f, amountOfPlayers / 16f);
                int biomeSize = (int)Mathf.Lerp(4f, 8f, amountOfPlayers / 16f);
                float middle = size * 5f;
                scanPoint.transform.position = new Vector3(middle, scanPoint.transform.position.y, middle);
                teleportPosition = new Vector3(middle, 50, middle);
                GenerateMeshClientRpc(Random.Range(-10000, 1000), size, biomeSize);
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
                foreach (GameObject p in players)
                {
                    p.GetComponent<PlayerStateController>().UpdateAmountOfHidersUIClientRpc(amountOfHiders);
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
        timer.Value = hideTime;
        foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player"))
        {
            p.GetComponent<PlayerStateController>().UpdateTimerTextUIClientRpc("Hiding Time:");
        }
        while (timer.Value >= 0)
        {
            timer.Value -= Time.deltaTime;
            yield return null;
        }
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
        timer.Value = searchTime; 
        foreach (GameObject p in GameObject.FindGameObjectsWithTag("Player"))
        {
            p.GetComponent<PlayerStateController>().UpdateTimerTextUIClientRpc("Seeking Time:");
        }
        while (timer.Value >= 0f)
        {
            timer.Value -= Time.deltaTime;
            yield return null;
        }
        EndGame(false);
    }

    void EndGame(bool seekerVictory)
    {
        StopAllCoroutines();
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
            p.GetComponent<PlayerStateController>().ReturnToHubClientRpc(seekerVictory);
        }
    }

    [ClientRpc]
    void GenerateMeshClientRpc(int seed, int size, int biomeSize)
    {
        FindAnyObjectByType<MeshGenerator>().SetSeed(seed, size, biomeSize);
    } 


    [Rpc(SendTo.Server, InvokePermission=RpcInvokePermission.Everyone)]
    public void ReadiedPlayerServerRpc()
    {
        readiedPlayers++;
    }

}
