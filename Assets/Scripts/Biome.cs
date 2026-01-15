using UnityEngine;

[CreateAssetMenu(fileName = "Biome", menuName = "Biome")]
public class Biome : ScriptableObject
{
    [Tooltip("Colour of the ground")] public Color backgroundColor;
    [Tooltip("Terrain Height")] public float height;
    [Tooltip("All items that need to be placed in biome")] public ItemWithDensity[] items = new ItemWithDensity[0];
    
}

[System.Serializable]
public class ItemWithDensity
{
    [Tooltip("Item to be placed in the biome")] public Item item;
    [Tooltip("Place this amount for evey 100 points")] public int density = 10;
}
