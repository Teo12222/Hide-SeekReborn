
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.VFX;

public class LidarScannerNetworked : NetworkBehaviour
{
    // ---------- Input ----------
    [SerializeField] private PlayerInput playerInput;  // must be on the player prefab
    private InputAction fire;

    // ---------- VFX / textures ----------
    [SerializeField] private VisualEffect vfxPrefab;
    private VisualEffect vfx;

    private Texture2D texture;
    private Texture2D textureColor;
    private Texture2D textureLine;
    private Texture2D textureColorLine;

    private Color[] positions;       // main positions (encoded as Color)
    private Color[] colors;          // main colors
    private Color[] positionsLine;   // last N points for line effect
    private Color[] colorsLine;

    // ---------- Buffers ----------
    private readonly List<Vector3> positionsList = new();
    private readonly List<Color> colorList = new();

    // ---------- Scene refs & params ----------
    [SerializeField] private Transform castPoint;
    [SerializeField] private LayerMask layerMask;

    [SerializeField] private float radius = 10f;
    [SerializeField] private int pointsPerScan = 40;
    [SerializeField] private int linesOnScreen = 100;
    [SerializeField] private float range = 10f;

    [SerializeField] private int resolution = 100;

    // VFX parameter names
    private const string TEXTURE_NAME = "PositionTexture";
    private const string TEXTURE_COLOR_NAME = "ColorTexture";
    private const string TEXTURE_LINE_NAME = "PositionTextureLine";
    private const string TEXTURE_COLOR_LINE_NAME = "ColorTextureLine";
    private const string RESOLUTION_PARAMETER_NAME = "Resolution";
    private const string LINE_ALPHA_NAME = "LineAlpha";
    private const string LIDAR_SCANNER_POS = "LidarScannerPos";

    // ---- Lifecycle ----
    public override void OnNetworkSpawn()
    {
        // Input only for owner
        if (IsOwner && playerInput != null)
        {
            fire = playerInput.actions["Attack"];
        }

        // Instantiate local VFX on clients (each client has its own VFX instance to render)
        if (IsClient)
            CreateNewVisualEffectLocal();

        // Nothing VFX-related should run on server (no need to render there)
    }

    public override void OnDestroy()
    {
        if (vfx != null) Destroy(vfx.gameObject);
    }

    private void FixedUpdate()
    {
        // Drive the scanner over the network:
        // Owner requests scan while Attack is held down
        if (IsOwner && fire != null && fire.IsPressed())
        {
            // Let server do the scan from authoritative position
            RequestScanServerRpc();
        }

        // All clients: keep VFX position updated locally to match this player instance
        if (vfx != null && castPoint != null)
        {
            vfx.SetVector3(LIDAR_SCANNER_POS, castPoint.position);
        }
    }

    // ---- Local VFX creation & texture management (CLIENT ONLY) ----
    private void CreateNewVisualEffectLocal()
    {
        if (vfx != null) Destroy(vfx.gameObject);

        var spawnPos = transform.position;
        vfx = Instantiate(vfxPrefab, spawnPos, Quaternion.identity);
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

        ApplyTexturesLocal(); // initialize textures with empty data
    }

    /// <summary>
    /// Rebuilds the textures from current buffers and applies to local VFX.
    /// Runs only on the client (each client renders identical points).
    /// </summary>
    private void ApplyTexturesLocal()
    {
        if (vfx == null) return;

        Vector3 vfxPos = vfx.transform.position;
        int posLength = positionsList.Count;
        int loopLength = positions.Length;
        int indexLine = 0;

        // Build main position/color arrays
        for (int i = 0; i < loopLength; i++)
        {
            if (i < posLength)
            {
                Vector3 p = positionsList[i];
                positions[i] = new Color(p.x - vfxPos.x, p.y - vfxPos.y, p.z - vfxPos.z, 1f);
                colors[i] = colorList[i];

                // Fill the 'line' arrays with only the newest `linesOnScreen` points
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

        // Clear remaining line slots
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

        // Ensure VFX reinitializes if needed
        vfx.Reinit();
    }

    // ---------- SERVER-AUTH SCANNING ----------

    /// <summary>
    /// Owner asks server to perform a scan this tick. Server will:
    /// - compute points,
    /// - sample colors,
    /// - enforce capacity,
    /// - broadcast only NEW points to everyone.
    /// </summary>
    [ServerRpc]
    private void RequestScanServerRpc()
    {
        if (castPoint == null) return;

        // Compute a scanPoint straight ahead
        Vector3 scanPoint = transform.position + transform.forward * range;
        if (Physics.Raycast(transform.position, transform.forward, out RaycastHit cursorHit, range, layerMask))
        {
            scanPoint = cursorHit.point;
        }

        var newPoints = new List<Vector3>(pointsPerScan);
        var newColors = new List<Color>(pointsPerScan);

        for (int i = 0; i < pointsPerScan; i++)
        {
            Vector3 randomPoint = Random.insideUnitSphere * radius + scanPoint;
            Vector3 direction = (randomPoint - castPoint.position).normalized;

            if (Physics.Raycast(castPoint.position, direction, out RaycastHit hit, range + radius, layerMask))
            {
                newPoints.Add(hit.point);

                // Attempt to sample color from hit material (server may not have textures on headless builds)
                Color c = Color.white;
                var rend = hit.collider.GetComponent<Renderer>();
                if (rend != null && rend.material != null && rend.material.mainTexture is Texture2D tex)
                {
                    Vector2 uv = hit.textureCoord;
                    try
                    {
                        c = tex.GetPixelBilinear(uv.x, uv.y);
                    }
                    catch
                    {
                        // In case texture is not readable on server build; fallback
                        c = Color.white;
                    }
                }
                newColors.Add(c);
            }
        }

        if (newPoints.Count == 0) return;

        // Server keeps no local VFX—just broadcast the new points to everyone.
        BroadcastNewPointsClientRpc(newPoints.ToArray(), newColors.ToArray());
    }

    /// <summary>
    /// Clients receive newly scanned points from server and update their local buffers/VFX.
    /// </summary>
    [ClientRpc]
    private void BroadcastNewPointsClientRpc(Vector3[] newPoints, Color[] newColors)
    {
        if (newPoints == null || newColors == null) return;
        int n = Mathf.Min(newPoints.Length, newColors.Length);
        if (n == 0) return;

        // Append and enforce capacity (resolution*resolution)
        int capacity = resolution * resolution;

        for (int i = 0; i < n; i++)
        {
            // Capacity control: drop oldest if full
            if (positionsList.Count >= capacity)
            {
                positionsList.RemoveAt(0);
                colorList.RemoveAt(0);
            }

            positionsList.Add(newPoints[i]);
            colorList.Add(newColors[i]);

            // Schedule TTL removal (same behavior as your coroutine) — client-side only
            StartCoroutine(RemovePointAfterSeconds(5f));
        }

        // Rebuild textures locally

        vfx.SetFloat(LINE_ALPHA_NAME, 1);
        ApplyTexturesLocal();
    }

    private IEnumerator RemovePointAfterSeconds(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (positionsList.Count > 0 && colorList.Count > 0)
        {
            positionsList.RemoveAt(0);
            colorList.RemoveAt(0);

            vfx.SetFloat(LINE_ALPHA_NAME, 0);
            ApplyTexturesLocal(); // reflect removal
        }
    }
}
