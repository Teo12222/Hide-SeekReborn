using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.VFX;

public class LidarScanner : NetworkBehaviour
{
    private InputAction fire;
    private List<Vector3> positionsList = new();
    private List<Color> colorList = new();
    private Texture2D texture;
    private Texture2D textureColor;
    private Texture2D textureLine;
    private Texture2D textureColorLine;
    private Color[] positions;
    private Color[] colors;
    private Color[] positionsLine;
    private Color[] colorsLine;

    private VisualEffect vfx;

    //private const string REJECT_LAYER_NAME = "PointReject";
    private const string TEXTURE_NAME = "PositionTexture";
    private const string TEXTURE_COLOR_NAME = "ColorTexture";
    private const string TEXTURE_LINE_NAME = "PositionTextureLine";
    private const string TEXTURE_COLOR_LINE_NAME = "ColorTextureLine";
    private const string RESOLUTION_PARAMETER_NAME = "Resolution";
    private const string LIDAR_SCANNER_POS = "LidarScannerPos";

    [SerializeField] private LayerMask layerMask;
    [SerializeField] private VisualEffect vfxPrefab;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private Transform castPoint;
    [SerializeField] private float radius = 10f;
    [SerializeField] private int pointsPerScan = 40;
    [SerializeField] private int linesOnScreen = 100;
    [SerializeField] private float range = 10f;

    [SerializeField] private int resolution = 100;

    void Start()
    {
        vfx = GetComponentInChildren<VisualEffect>();
        fire = playerInput.actions["Attack"];

        CreateNewVisualEffect();
        ApplyPositionsServerRpc();
    }

    private void FixedUpdate()
    {
        Scan();
    }

    void Scan()
    {
        if (fire.IsPressed() && IsOwner)
        {
            Vector3 scanPoint = transform.position + transform.forward * range;
            if (Physics.Raycast(transform.position, transform.forward, out RaycastHit cursorHit, range, layerMask))
                scanPoint = cursorHit.point;
            for (int i = 0; i < pointsPerScan; i++)
            {
                Vector3 randomPoint = Random.insideUnitSphere * radius;
                randomPoint += scanPoint;

                Vector3 direction = (randomPoint - castPoint.position).normalized;
                if (Physics.Raycast(castPoint.position, direction, out RaycastHit hit, range+radius, layerMask))
                {
                    if (positionsList.Count < resolution * resolution)
                    {
                    }
                    else
                    {
                        positionsList.RemoveAt(0); colorList.RemoveAt(0);

                    }
                    positionsList.Add(hit.point);
                    Texture2D texture = hit.collider.GetComponent<Renderer>().material.mainTexture as Texture2D;
                    if (texture)
                    {
                        Vector2 uv = hit.textureCoord;
                        colorList.Add(texture.GetPixelBilinear(uv.x, uv.y));
                    }
                    else
                    {
                        colorList.Add(new Color(1, 1, 1, 1));
                    }
                    StartCoroutine(RemovePoint());
                    
                }
            }
            ApplyPositionsServerRpc();
        }
        vfx.SetVector3(LIDAR_SCANNER_POS, castPoint.position);
    }

    IEnumerator RemovePoint()
    {
        yield return new WaitForSeconds(5f);
        if (positionsList.Count > 0 && colorList.Count > 0)
        {
            positionsList.RemoveAt(0); colorList.RemoveAt(0);
        }
    }

    void CreateNewVisualEffect()
    {
        vfx = Instantiate(vfxPrefab, transform.position, Quaternion.identity);
        vfx.transform.parent = null;
        vfx.SetUInt(RESOLUTION_PARAMETER_NAME, (uint)resolution);

        texture = new Texture2D(resolution, resolution, TextureFormat.RGBAFloat, false);
        textureColor = new Texture2D(resolution, resolution, TextureFormat.RGBAFloat, false);
        textureLine = new Texture2D(resolution/2, resolution/2, TextureFormat.RGBAFloat, false);
        textureColorLine = new Texture2D(resolution/2, resolution/2, TextureFormat.RGBAFloat, false);

        positions = new Color[resolution * resolution];
        colors = new Color[resolution * resolution];
        positionsLine = new Color[resolution/2 * resolution/2];
        colorsLine = new Color[resolution/2 * resolution/2];


        positionsList.Clear(); colorList.Clear();

    }

    [ServerRpc]
    void ApplyPositionsServerRpc()
    {
        Vector3[] pos = positionsList.ToArray();

        Vector3 vfxPos = vfx.transform.position;

        int posLength = pos.Length;
        int loopLength = texture.width * texture.height;
        int indexLine = 0;
        for (int i = 0; i < loopLength; i++)
        {
            Color data;
            if (i < posLength - 1)
            {
                data = new Color(pos[i].x - vfxPos.x, pos[i].y - vfxPos.y, pos[i].z - vfxPos.z);
                colors[i] = colorList[i];
                if (i > posLength - 1 - linesOnScreen)
                {
                    //Debug.Log("Adding");
                    positionsLine[indexLine] = data;
                    colorsLine[indexLine] = colorList[i];
                    indexLine++;
                }
            }
            else
            {
                data = new Color(0, 0, 0, 0);
                colors[i] = data;
            }
            positions[i] = data;

        }
        for (int i = indexLine; i < positionsLine.Length; i++) 
        {
            positionsLine[indexLine] = new Color(0, 0, 0, 0);
            colorsLine[indexLine] = new Color(0, 0, 0, 0);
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
}
