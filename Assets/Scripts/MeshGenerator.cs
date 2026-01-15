using System.Collections;
using UnityEditor;
using UnityEngine;



public class MeshGenerator : MonoBehaviour
{
    Mesh mesh;
    Vector3[] vertices;
    Vector2[] uvs;
    int[] triangles;
    System.Random prng;
    float[,] noise;

    int xGridSize;
    int zGridSize;
    GameObject[,] allPoints;

    //[SerializeField] Shader mainShader;
    [Space(10)]
    [Header("Required Objects")]
    [SerializeField][Tooltip("Mesh Filter of the mesh")] MeshFilter meshFilter;
    [SerializeField][Tooltip("Mesh Renderer of the mesh")] Renderer meshRenderer;
    [SerializeField][Tooltip("Mesh Collider of the mesh")] MeshCollider meshCollider;
    [SerializeField][Tooltip("Biome Prefab included with tool")] GameObject biomePrefab;
    [Space(5)]
    [Header("Noise Settings")]
    [SerializeField][Tooltip("Amount that the noise is zoomed in")] float noiseScale = 10f;
    [Min(0)]
    [SerializeField][Tooltip("Amount of additional noise added")] int octaves = 10;
    [Range(0, 1)]
    [SerializeField][Tooltip("How much each octave affects final noise (controlling amplitude)")] float persistance = 0.5f;
    [Min(1)]
    [SerializeField][Tooltip("Determines the size increase for every octave (controlling frequency)")] float lacunarity = 1.2f;
    [Space(5)]
    [Header("Size Settings")]
    [Min(1)]
    [SerializeField][Tooltip("Number of vertices generated in the x axis")] int xSize = 32;
    [Min(1)]
    [SerializeField][Tooltip("Number of vertices generated in the z axis")] int zSize = 32;
    [SerializeField][Tooltip("Scale of game object, this can be use in conjuction wit x and z size")] Vector3 overallScale = new Vector3(32, 10, 32);
    [SerializeField][Tooltip("Value multiplied to the noise to get the height for each vertex")] float multiplier = 30f;
    [Range(0, 1)]
    [SerializeField][Tooltip("Flattens all terrain below this percentage")] float minHeight = 0.2f;
    [Space(5)]
    [Header("Seed Settings")]
    [SerializeField][Tooltip("Seed to decide random generation")] int seed;
    [SerializeField][Tooltip("Noise offset, can be used to create more variety")] Vector2 offset;
    [Space(5)]
    [Header("Biome Settings")]
    [SerializeField][Tooltip("Determines the amount of biomes created in the mesh")] int biomeSize = 32;
    [SerializeField][Tooltip("Possible biomes that can be generated")] Biome[] biomes;

#if UNITY_EDITOR
    [CustomEditor(typeof(MeshGenerator))]
    public class MeshGeneratorEditor : Editor 
    {
        public override void OnInspectorGUI()
        {
            MeshGenerator meshGen = (MeshGenerator)target;

            DrawDefaultInspector();

            if (GUILayout.Button("Generate Mesh"))
            {
                meshGen.Clear();
                meshGen.GenerateMesh();
            }
            if (GUILayout.Button("Generate Texture"))
            {
                meshGen.Clear();
                meshGen.GenerateMesh();
                meshGen.GenerateTexture();
            }
            if (GUILayout.Button("Generate Items"))
            {
                meshGen.Clear();
                meshGen.GenerateMesh();
                meshGen.GenerateTexture();
                meshGen.GenerateItems();
            }
            if (GUILayout.Button("Clear Items"))
            {
                meshGen.Clear();
            }
        }
    }
#endif

    void Awake()
    {
        SetSeed(0);
    }

    void GenerateNoise()
    {
        // https://www.youtube.com/watch?v=WP-Bm65Q-1Y
        // https://www.youtube.com/watch?v=MRNFcywkUSA

        noise = new float[xSize, zSize];

        prng = new System.Random(seed);
        Vector2[] octaveOffsets = new Vector2[octaves];
        for (int i = 0; i < octaves; i++)
        {
            float offSetX = prng.Next(-100000, 100000) + offset.x;
            float offSetY = prng.Next(-100000, 100000) + offset.y;
            octaveOffsets[i] = new Vector2(offSetX, offSetY);
        }

        if (noiseScale <= 0) noiseScale = 0.0001f;

        float maxNoiseHeight = float.MinValue;
        float minNoiseHeight = float.MaxValue;

        for (int z = 0; z < zSize; z++)
        {
            for (int x = 0; x < xSize; x++)
            {
                float amplitude = 1;
                float frequency = 1;
                float noiseHeight = 0;

                for (int i = 0; i < octaves; i++)
                {
                    float sampleX = ((float)x / noiseScale + octaveOffsets[i].x) * frequency;
                    float sampleZ = ((float)z / noiseScale + octaveOffsets[i].y) * frequency;

                    float perlinValue = Mathf.PerlinNoise(sampleX, sampleZ) * 2 - 1;
                    noiseHeight += perlinValue * amplitude;

                    amplitude *= persistance;
                    frequency *= lacunarity;
                }
                if (noiseHeight > maxNoiseHeight)
                    maxNoiseHeight = noiseHeight;
                else if (noiseHeight < minNoiseHeight)
                    minNoiseHeight = noiseHeight;

                noise[x, z] = noiseHeight;
            }
        }

        for (int z = 0; z < zSize; z++)
        {
            for (int x = 0; x < xSize; x++)
            {
                noise[x, z] = Mathf.InverseLerp(minNoiseHeight, maxNoiseHeight, noise[x, z]);
            }
        }
    }

    // https://www.youtube.com/watch?v=64NblGkAabk

    void CreateShape()
    {
        GenerateNoise();
        // Generate Vertices and UVs by using the noise height map
        vertices = new Vector3[xSize * zSize];
        uvs = new Vector2[xSize * zSize];
        for (int i = 0, z = 0; z < zSize; z++)
        {
            for (int x = 0; x < xSize; x++)
            {
                float y = Mathf.Max(noise[x, z], minHeight) * multiplier;
                vertices[i] = new Vector3(x, y, z);
                // uvs so the texture is correctly drawn on the mesh
                uvs[i] = new Vector2(x / (float)xSize, z / (float)zSize);  
                i++;
            }
        }
        // Then builds the mesh by drawing triangles 
        triangles = new int[(xSize-1) * (zSize-1) * 6];
        int vert = 0;
        int tris = 0;
        


        for (int z = 0; z < zSize - 1; z++)
        {
            for (int x = 0; x < xSize - 1; x++)
            {
                triangles[tris + 2] = vert + 0;
                triangles[tris + 1] = vert + xSize + 1;
                triangles[tris + 0] = vert + xSize;
                triangles[tris + 5] = vert + xSize + 1;
                triangles[tris + 4] = vert;
                triangles[tris + 3] = vert + 1;
                vert++;
                tris += 6;
            }
            vert++;
        }
    }

    void UpdateMesh()
    {
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.uv = uvs;
        mesh.RecalculateNormals();

    }

    void GenerateItems()
    {
        // Generates items in the biomes
        for (int i = 0; i < xGridSize; i++)
        {
            for (int j = 0; j < zGridSize; j++)
            {
                allPoints[i, j].GetComponent<BiomeGenerator>().GenerateAllItems(prng);
            }
        }
    }

    Texture2D GenerateNoiseTexture()
    {
        Texture2D noiseTexture = new Texture2D(xSize, zSize);
        Color[] noiseColourMap = new Color[(xSize) * (zSize)];
        for (int z = 0; z < zSize; z++)
        {
            for (int x = 0; x < xSize; x++)
            {
                // Lerping between white and 
                noiseColourMap[z * xSize + x] = Color.Lerp(Color.white, new Color(1 - minHeight, 1 - minHeight, 1 - minHeight), Mathf.Max(noise[x, z], minHeight));
            }
        }
        noiseTexture.SetPixels(noiseColourMap);
        noiseTexture.Apply();
        return noiseTexture;
    }

    void GenerateTexture()
    {
        Texture2D noiseTexture = GenerateNoiseTexture();  // Noise colours
        Texture2D terrainTexture = new Texture2D(xSize, zSize);

        
        xGridSize = xSize / biomeSize;
        zGridSize = zSize / biomeSize;
        allPoints = new GameObject[xGridSize, zGridSize];

        // Generate point position - Then create a prefab and set it a biome
        for (int i = 0; i < xGridSize; i++)
        {
            for (int j = 0; j < zGridSize; j++)
            {
                allPoints[i, j] = Instantiate(
                    biomePrefab, 
                    new Vector3(transform.position.x + (i * biomeSize + prng.Next(0, biomeSize)) * overallScale.x, 
                    0,
                    transform.position.z + (j * biomeSize + prng.Next(0, biomeSize)) * overallScale.z), Quaternion.identity);
                allPoints[i, j].transform.parent = transform;
                Biome selectedBiome = biomes[prng.Next(0, biomes.Length)];
                allPoints[i, j].GetComponent<BiomeGenerator>().SetBiome(selectedBiome);

            }
        }

        // https://www.youtube.com/watch?v=-fYI_5hQcOI
        // Do Voronoi diagram and send all the pixels to the prefab
        for (int i = 0, x = 0; x < xSize; x++)
        {
            for (int z = 0; z < zSize; z++)
            {
                int gridX = x / biomeSize;
                int gridZ = z / biomeSize;

                float nearestDistance = Mathf.Infinity;
                Vector2 nearestPoint = new();
                
                //Checks all adjacent points including where the area that the current pixel is in
                for (int a = -1; a < 2; a++)
                {
                    for (int b = -1; b < 2; b++)
                    {
                        int X = gridX + a;
                        int Z = gridZ + b;
                        if (X < 0 || Z < 0 || X >= xGridSize || Z >= zGridSize) continue;

                        float distance = Vector2.Distance(new Vector2(x, z), 
                            new Vector2(allPoints[X, Z].transform.position.x / overallScale.x, allPoints[X, Z].transform.position.z / overallScale.z));
                        if (distance < nearestDistance)
                        {
                            nearestDistance = distance;
                            nearestPoint = new Vector2(X, Z);
                        }
                    }
                }
                // Adds colours together
                terrainTexture.SetPixel(x, z, allPoints[(int)nearestPoint.x, (int)nearestPoint.y].GetComponent<BiomeGenerator>().GetBiomeColor() * noiseTexture.GetPixel(x, z));
                // Adds current point to the list of points for the selected biome.
                allPoints[(int)nearestPoint.x, (int)nearestPoint.y].GetComponent<BiomeGenerator>().AddPoint(new Vector2(transform.position.x + x * overallScale.x, transform.position.z + z * overallScale.z));
                float y = allPoints[(int)nearestPoint.x, (int)nearestPoint.y].GetComponent<BiomeGenerator>().GetBiomeHeight() * multiplier;
                vertices[i] = new Vector3(x, y, z);
                // uvs so the texture is correctly drawn on the mesh
                uvs[i] = new Vector2(x / (float)xSize, z / (float)zSize);
                i++;
            }
        }

        terrainTexture.wrapMode = TextureWrapMode.Clamp;
        terrainTexture.Apply();
        meshRenderer.sharedMaterial.mainTexture = terrainTexture;

        // Then builds the mesh by drawing triangles 
        triangles = new int[(xSize - 1) * (zSize - 1) * 6];
        int vert = 0;
        int tris = 0;



        for (int z = 0; z < zSize - 1; z++)
        {
            for (int x = 0; x < xSize - 1; x++)
            {
                triangles[tris + 0] = vert + 0;
                triangles[tris + 1] = vert + xSize + 1;
                triangles[tris + 2] = vert + xSize;
                triangles[tris + 3] = vert + xSize + 1;
                triangles[tris + 4] = vert;
                triangles[tris + 5] = vert + 1;
                vert++;
                tris += 6;
            }
            vert++;
        }

        UpdateMesh();
        meshCollider.sharedMesh = mesh;
        meshFilter.sharedMesh = mesh;
        meshRenderer.transform.localScale = new Vector3(overallScale.x, overallScale.y, overallScale.z);

        /*https://discussions.unity.com/t/how-to-save-a-material-at-run-time/477758/5
        var atlasMaterial = new Material(mainShader);
        atlasMaterial.mainTexture = terrainTexture;
        AssetDatabase.CreateAsset(meshRenderer.sharedMaterial.mainTexture, "Assets/MaterialForMain.mat");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();*/
    }

    void GenerateMesh()
    {
        mesh = new Mesh();
        CreateShape();
        UpdateMesh();
        meshCollider.sharedMesh = mesh;
        meshFilter.sharedMesh = mesh;
        meshRenderer.transform.localScale = new Vector3(overallScale.x, overallScale.y, overallScale.z);


        Texture2D noiseTexture = GenerateNoiseTexture();
        meshRenderer.sharedMaterial.mainTexture = noiseTexture;
    }

    void Clear()
    {
        while (transform.childCount > 0)
        {
            DestroyImmediate(transform.GetChild(0).gameObject);
        }
    }

    public void SetSeed(int setSeed)
    {
        seed = setSeed;
        Clear();
        GenerateMesh();
        GenerateTexture();
        GenerateItems();
    }

}