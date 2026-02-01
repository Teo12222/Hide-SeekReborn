using Unity.Netcode;
using UnityEngine;
using UnityEngine.VFX;

public class ObjectPointScan : MonoBehaviour
{
    private const string TEXTURE_NAME = "PositionTexture";
    private const string TEXTURE_COLOR_NAME = "ColorTexture";
    private const string TEXTURE_LINE_NAME = "PositionTextureLine";
    private const string TEXTURE_COLOR_LINE_NAME = "ColorTextureLine";
    private const string RESOLUTION_PARAMETER_NAME = "Resolution";
    private const string LINE_ALPHA_NAME = "LineAlpha";
    private const string LIFETIME_NAME = "LifetimeTime";

    [SerializeField] VisualEffect vfxPrefab;
    [SerializeField] float verticesTooKeep = 1f;
    [SerializeField] bool constant = false;

    Color[] vertices;
    Color[] colors;
    VisualEffect vfx;
    Texture2D texture;
    Texture2D textureColor;
    int newVertLength;
    int timesAmount;
    int resolution;

    public bool isRed {get; set;}

    private void Start()
    {
        // Spawn vfx
        isRed = false;
        vfx = Instantiate(vfxPrefab, new Vector3(0, 0, 0), Quaternion.identity);
        vfx.transform.parent = null;

       
        UpdateMesh(verticesTooKeep);
        
        // Send lidar scanner position and arbitrary point that is selected in inspector
        vfx.SetFloat(LINE_ALPHA_NAME, 0);
        //vfx.GetComponent<NetworkObject>().Spawn(true);
        if (!constant)
        {
            GetVertices();
            vfx.SetFloat(LIFETIME_NAME, -1f);
        }
        else
        {
            vfx.SetFloat(LIFETIME_NAME, 0.1f);
        }
    }

    public void UpdateMesh(float newVerticesToKeep)
    {
        Vector3[] verts = GetComponent<MeshFilter>().sharedMesh.vertices;

        newVertLength = (int)(verts.Length * newVerticesToKeep);
        timesAmount = verts.Length / newVertLength;
        resolution = (int)Mathf.Sqrt(newVertLength);
        vertices = new Color[newVertLength];
        colors = new Color[newVertLength];


        vfx.SetUInt(RESOLUTION_PARAMETER_NAME, (uint)resolution);

        texture = new Texture2D(resolution, resolution, TextureFormat.RGBAFloat, false); ;
        textureColor = new Texture2D(resolution, resolution, TextureFormat.RGBAFloat, false);
    }

    private void FixedUpdate()
    {
        if (constant) GetVertices();
    }

    void GetVertices()
    {
        Vector3[] verts = GetComponent<MeshFilter>().sharedMesh.vertices;
        Vector2[] uvs = GetComponent<MeshFilter>().sharedMesh.uv;
        Texture2D tex = GetComponent<Renderer>().sharedMaterial.mainTexture as Texture2D;

        //Debug.Log(verts.Length);
        //Debug.Log(uvs.Length);
        for (int i = 0; i < resolution * resolution; i++)
        {
            if (i > newVertLength)
            {
                vertices[i] = new Color(0, 0, 0, 0);
                colors[i] = new Color(0, 0, 0, 0);
            }
            else
            {
                Vector3 vertPos = transform.TransformPoint(verts[i * timesAmount]);
                vertices[i] = new Color(vertPos.x, vertPos.y, vertPos.z, 1);
                if (isRed) colors[i] = new Color(1, 0, 0, 1);
                else colors[i] = tex.GetPixelBilinear(uvs[i * timesAmount].x, uvs[i * timesAmount].y);
            }
        }

        texture.SetPixels(vertices);
        texture.Apply();
        textureColor.SetPixels(colors);
        textureColor.Apply();

        vfx.SetTexture(TEXTURE_NAME, texture);
        vfx.SetTexture(TEXTURE_COLOR_NAME, textureColor);
        vfx.SetTexture(TEXTURE_LINE_NAME, texture);
        vfx.SetTexture(TEXTURE_COLOR_LINE_NAME, textureColor);
        vfx.Reinit();
    }

}
