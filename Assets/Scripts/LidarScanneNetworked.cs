using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.VFX;

public class LidarScannerNetworked : NetworkBehaviour
{
    // ---------- Input ----------
    [SerializeField] private PlayerInput playerInput;  // On the player prefab
    private InputAction fire;
    private InputAction shoot;

    // ---------- VFX / textures (client-only) ----------
    [SerializeField] private VisualEffect vfxPrefab;
    private VisualEffect vfx;

    private Texture2D texture;
    private Texture2D textureColor;
    private Texture2D textureLine;
    private Texture2D textureColorLine;

    private Color[] positions;       // main positions (encoded as Color)
    private Color[] colors;          // main colors
    private Color[] positionsLine;   // last N points
    private Color[] colorsLine;

    // ---------- Local buffers (client-only rendering) ----------
    private readonly List<Vector3> positionsList = new();
    private readonly List<Color> colorList = new();

    // ---------- Scene & params ----------
    [SerializeField] GameObject gun;
    [SerializeField] private Transform castPoint;
    [SerializeField] private LayerMask layerMask;

    [Header("Lidar Settings")]
    [Tooltip("Used same for bopth lidar and damage")][SerializeField] private float radius = 10f;
    [SerializeField] private int pointsPerScan = 40;
    [SerializeField] private int linesOnScreen = 100;
    [SerializeField] private float range = 10f;

    [SerializeField] private int resolution = 100;

    // Server scan rate control
    [SerializeField] private float serverScanInterval = 0.05f; // 20 Hz
    private float serverScanTimer;


    [Header("Damage Settings")]
    [SerializeField] GameObject spherePrefab;
    [SerializeField] float castDuration = 0.5f;
    [SerializeField] int numberOfSpheres = 5;
    [SerializeField] float damageCooldown;


    [Header("UI")]
    [SerializeField] GameObject cooldown;
    [SerializeField] Image cooldownImage;
    [SerializeField] TextMeshProUGUI cooldownText;
    float currentCooldown = -1;
    NetworkVariable<bool> canShoot = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    [Header("Sounds")]
    [SerializeField] string damageLaserSound;
    [SerializeField] string damageSound;
    [SerializeField] string reloadSound;
    [SerializeField] string scanSound;
    AudioSource scanSource;
    // VFX parameter names
    private const string TEXTURE_NAME = "PositionTexture";
    private const string TEXTURE_COLOR_NAME = "ColorTexture";
    private const string TEXTURE_LINE_NAME = "PositionTextureLine";
    private const string TEXTURE_COLOR_LINE_NAME = "ColorTextureLine";
    private const string RESOLUTION_PARAMETER_NAME = "Resolution";
    private const string LIDAR_SCANNER_POS = "LidarScannerPos";
    private const string LINE_ALPHA_NAME = "LineAlpha";

    // ---- Network variables (server-authoritative) ----
    // Owner can set IsFiring; everyone can read.
    private readonly NetworkVariable<bool> IsFiring = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner
    );


    private string ownerActionMapName = "Player"; // set to your map name

    NetworkVariable<Vector3> forward = new NetworkVariable<Vector3>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private void Awake()
    {
        // Make sure we actually have a PlayerInput reference at runtime
        if (!playerInput) playerInput = GetComponent<PlayerInput>();
        scanSource = GetComponent<AudioSource>();
        scanSource.clip = SoundsDatabase.Instance.GetSound(scanSound);
        scanSource.Play();
        scanSource.Pause();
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

        if (IsClient)
            CreateNewVisualEffectLocal();
    }

    private void EnableOwnerInput()
    {
        if (!playerInput)
        {
            Debug.LogError("[Lidar] No PlayerInput found on owner.");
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
            Debug.LogError("[Lidar] 'Attack' action not found in the current action map.");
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
        fire.canceled += OnFireCanceled;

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
        // Owner writes to the NetworkVariable; server observes it
        IsFiring.Value = true;
        // Debug.Log("[Lidar] Fire performed -> IsFiring = true");
    }

    private void OnFireCanceled(InputAction.CallbackContext ctx)
    {
        IsFiring.Value = false;
        //Debug.Log("[Lidar] Fire canceled -> IsFiring = false");
    }

    private void OnShoot(InputAction.CallbackContext ctx)
    {
        PerformCastAndDamageServerRpc(transform.forward);
        Debug.Log("[Lidar] Shoot");
    }

    [ServerRpc]
    void PerformCastAndDamageServerRpc(Vector3 forward)
    {
        Debug.Log("Cast");
        if (!canShoot.Value) return;
        RaycastHit[] hits = Physics.SphereCastAll(transform.position, radius, forward, range);
        StartCoroutine(ShowSphereCast(castPoint.transform.position, transform.position + forward * range));
        if (hits.Length > 0)
        {
            foreach (var cursorHit in hits)
            {
                Debug.Log("Hit");
                if (cursorHit.collider.tag == "PlayerHider")
                {
                    // Play animation or change color or smth
                    cursorHit.collider.GetComponent<HiderDamage>()?.ShowTakeDamageClientRpc();
                    SoundManager.Instance.PlaySoundClipClientRpc(damageSound, cursorHit.point, 1f);
                    // Deal daamge if game has started
                    if (GameManager.Instance.gameStarted)
                    {
                        Debug.Log("PlayerHit");
                        cursorHit.transform.parent.GetComponent<PlayerStateController>().health.Value--;
                    }
                }
            }
        }

        CooldownClientRpc();
        SoundManager.Instance.PlaySoundClipClientRpc(damageLaserSound, transform.position, 0.5f);
    }

    //https://www.youtube.com/watch?v=GSX4ZKaSDag
    IEnumerator ShowSphereCast(Vector3 start, Vector3 end)
    {
        float timeBetweenSpheres = castDuration / numberOfSpheres;
        List<GameObject> spheres = new();
        for (int i = 0; i < numberOfSpheres; i++)
        {
            GameObject sphere = Instantiate(spherePrefab, Vector3.Lerp(start, end, i / (float)(numberOfSpheres-1)), Quaternion.identity);
            sphere.GetComponent<NetworkObject>().Spawn(false);
            sphere.transform.localScale = Vector3.Lerp(new Vector3(20, 20, 20), new Vector3(200, 200, 200), i / (float)(numberOfSpheres - 1));
            spheres.Add(sphere);
            yield return new WaitForSeconds(timeBetweenSpheres);
        }
        yield return new WaitForSeconds(castDuration);
        foreach (var sphere in spheres)
        {
            sphere.GetComponent<NetworkObject>().Despawn(true);
        }
        spheres.Clear();
    }

    [ClientRpc]
    void CooldownClientRpc()
    {
        if (IsOwner)
            StartCoroutine(DamageCooldown());
    }

    IEnumerator DamageCooldown()
    {
        canShoot.Value = false;
        cooldown.SetActive(true);
        if (currentCooldown < 0) currentCooldown = damageCooldown;
        while (currentCooldown >= 0)
        {
            currentCooldown -= Time.deltaTime;
            cooldownText.text = ((int)(currentCooldown + 0.5f)).ToString();
            cooldownImage.fillAmount = 1 - currentCooldown / damageCooldown;
            yield return null;
        }
        canShoot.Value = true;
        cooldown.SetActive(false);
        SoundManager.Instance.PlaySoundClip(reloadSound, transform.position, 1f);
    }

    private void OnEnable()
    {
        gun?.SetActive(true);
        if (IsClient)
            if (IsOwner)
                EnableOwnerInput();
        if (currentCooldown >= 0) StartCoroutine(DamageCooldown());
        if (IsClient)
        {
            scanSource.Play();
            scanSource.Pause();
        }
    }

    private void OnDisable()
    {
        gun?.SetActive(false);
        // clean up event subscriptions
        if (fire != null)
        {
            fire.performed -= OnFirePerformed;
            fire.canceled -= OnFireCanceled;
        }
        if (shoot != null)
            shoot.performed -= OnShoot;
        positionsList.Clear();
        colorList.Clear();
        ApplyTexturesLocal();
    }


    public override void OnDestroy()
    {
        if (vfx != null) Destroy(vfx.gameObject);
    }

    private void Update()
    {
        // OWNER: update IsFiring state when input changes (no per-frame RPC)
        /*if (IsOwner && fire != null)
        {
            Debug.Log("Owner and Fire");
            bool pressed = fire.IsPressed();
            
            Debug.Log("Fire" + pressed);
            if (pressed != IsFiring.Value)
            {
                IsFiring.Value = pressed;
                Debug.Log($"Owner toggled IsFiring={IsFiring.Value}");
            }
        }*/
        if (IsClient)
        {
            if (scanSource.isPlaying && !IsFiring.Value)
            {
                scanSource.Pause();
            }
            if (!scanSource.isPlaying && IsFiring.Value)
            {
                scanSource.UnPause();
            }
        } 
    }

    private void FixedUpdate()
    {
        // Server performs scans at a fixed rate when IsFiring
        if (IsServer)
        {
            serverScanTimer -= Time.fixedDeltaTime;
            if (serverScanTimer <= 0f)
            {
                if (IsFiring.Value)
                {
                    serverScanTimer = serverScanInterval;
                    DoServerScanAndBroadcast();
                }
            }
        }


        // All clients keep VFX position synced locally for rendering
        if (IsClient && vfx != null && castPoint != null)
        {
            vfx.SetVector3(LIDAR_SCANNER_POS, castPoint.position); 
            if (IsOwner) forward.Value = transform.forward;
        }
    }

    // ---------- Local VFX setup (client-only) ----------
    private void CreateNewVisualEffectLocal()
    {
        if (vfx != null) Destroy(vfx.gameObject);

        vfx = Instantiate(vfxPrefab, transform.position, Quaternion.identity);
        vfx.transform.SetParent(null);
        vfx.SetUInt(RESOLUTION_PARAMETER_NAME, (uint)resolution);

        texture = new Texture2D(resolution, resolution, TextureFormat.RGBAFloat, false);
        textureColor = new Texture2D(resolution, resolution, TextureFormat.RGBAFloat, false);
        textureLine = new Texture2D(resolution / 2, resolution / 2, TextureFormat.RGBAFloat, false);
        textureColorLine = new Texture2D(resolution / 2, resolution / 2, TextureFormat.RGBAFloat, false);

        positions = new Color[resolution * resolution];
        colors = new Color[resolution * resolution];
        positionsLine = new Color[(resolution / 2) * (resolution / 2)];
        colorsLine = new Color[(resolution / 2) * (resolution / 2)];

        positionsList.Clear();
        colorList.Clear();

        ApplyTexturesLocal();
    }

    private void ApplyTexturesLocal()
    {
        if (vfx == null) return;

        Vector3 vfxPos = vfx.transform.position;
        int posLength = positionsList.Count;
        int loopLength = positions.Length;
        int indexLine = 0;

        for (int i = 0; i < loopLength; i++)
        {
            if (i < posLength)
            {
                Vector3 p = positionsList[i];
                positions[i] = new Color(p.x - vfxPos.x, p.y - vfxPos.y, p.z - vfxPos.z, 1f);
                colors[i] = colorList[i];

                if (i >= posLength - linesOnScreen && indexLine < positionsLine.Length)
                {
                    positionsLine[indexLine] = positions[i];
                    colorsLine[indexLine] = colors[i];
                    indexLine++;
                }
            }
            else
            {
                positions[i] = new Color(0, 0, 0, 0);
                colors[i] = new Color(0, 0, 0, 0);
            }
        }

        for (int i = indexLine; i < positionsLine.Length; i++)
        {
            positionsLine[i] = new Color(0, 0, 0, 0);
            colorsLine[i] = new Color(0, 0, 0, 0);
        }

        texture.SetPixels(positions);
        texture.Apply();
        textureColor.SetPixels(colors);
        textureColor.Apply();
        textureLine.SetPixels(positionsLine);
        textureLine.Apply();
        textureColorLine.SetPixels(colorsLine);
        textureColorLine.Apply();

        vfx.SetTexture(TEXTURE_NAME, texture);
        vfx.SetTexture(TEXTURE_COLOR_NAME, textureColor);
        vfx.SetTexture(TEXTURE_LINE_NAME, textureLine);
        vfx.SetTexture(TEXTURE_COLOR_LINE_NAME, textureColorLine);
        vfx.Reinit();
    }

    // ---------- Server scan + broadcast ----------
    private void DoServerScanAndBroadcast()
    {
        if (castPoint == null) return;

        // Build scanPoint in front
        Vector3 scanPoint = transform.position + forward.Value * range;
        if (Physics.Raycast(transform.position, forward.Value, out RaycastHit cursorHit, range, layerMask, QueryTriggerInteraction.Ignore))
            scanPoint = cursorHit.point;

        var newPoints = new List<Vector3>(pointsPerScan);
        var newColors = new List<Color>(pointsPerScan);

        for (int i = 0; i < pointsPerScan; i++)
        {
            Vector3 randomPoint = Random.insideUnitSphere * radius + scanPoint;
            Vector3 dir = (randomPoint - castPoint.position).normalized;

            if (Physics.Raycast(castPoint.position, dir, out RaycastHit hit, range + radius, layerMask, QueryTriggerInteraction.Ignore))
            {
                newPoints.Add(hit.point);

                // Sample color (may fail on server if textures not readable; fallback to white)
                Color c = Color.white;
                var rend = hit.collider.GetComponent<Renderer>();
                if (rend && rend.material && rend.material.mainTexture is Texture2D tex)
                {
                    Vector2 uv = hit.textureCoord;
                    if (hit.collider.tag == "PlayerHider")
                        c = Color.red;
                    else
                    {
                        try { c = tex.GetPixelBilinear(uv.x, uv.y); }
                        catch { c = Color.white; }
                    }
                }
                newColors.Add(c);
            }
        }

        if (newPoints.Count > 0)
            BroadcastNewPointsClientRpc(newPoints.ToArray(), newColors.ToArray());
    }

    [ClientRpc]
    private void BroadcastNewPointsClientRpc(Vector3[] newPoints, Color[] newColors)
    {
        if (newPoints == null || newColors == null) return;
        int n = Mathf.Min(newPoints.Length, newColors.Length);
        if (n == 0) return;

        int capacity = resolution * resolution;

        for (int i = 0; i < n; i++)
        {
            if (positionsList.Count >= capacity)
            {
                positionsList.RemoveAt(0);
                colorList.RemoveAt(0);
            }

            positionsList.Add(newPoints[i]);
            colorList.Add(newColors[i]);

            // TTL removal (client-only visual behavior)
            StartCoroutine(RemovePointAfterSeconds(5f));
        }

        //vfx.SetFloat(LINE_ALPHA_NAME, 1f);
        ApplyTexturesLocal();
    }

    private IEnumerator RemovePointAfterSeconds(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (positionsList.Count > 0 && colorList.Count > 0)
        {
            positionsList.RemoveAt(0);
            colorList.RemoveAt(0);
            //vfx.SetFloat(LINE_ALPHA_NAME, 0f);
            //ApplyTexturesLocal();
        }
    }
}
