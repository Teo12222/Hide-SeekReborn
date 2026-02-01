using UnityEngine;
using UnityEngine.UI;

[CreateAssetMenu(fileName = "Item", menuName = "Item")]
public class Item : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Unique and persistent ID. Must be the same on all clients.")] public int id;

    [Header("Item Info")]
    [Tooltip("Prefab of item being placed in the world")]public GameObject item;
    [Tooltip("Spirte of item being placed in the world")]public Sprite itemImage;
    [Tooltip("Adds a rigidbody and mesh collider to the item when spawned")] public bool needsCollision = false;
    [Tooltip("Maximum height where the item can be place")] public float maxHeight = 500f;
    [Tooltip("Percentage of amount of vertices kept")][Range(0,1)] public float verticesTooKeep = 1f;
    [Tooltip("Whether the player can shapeshift to this item")] public bool canShapeshift = false;
    [Space(5)]
    [Header("Variation Settings")]
    [Tooltip("How much should the item be rotated according to where it is placed")][Range(0, 1)] public float rotateTowardsNormal = 0.2f;
    [Tooltip("Item is rotated upwards using a random value using the range")] public Vector2Int rotationRange = new Vector2Int(0, 360);
    [Tooltip("Minimum scale that the item can be created")] public Vector3 minScale = new Vector3(0.9f, 0.9f, 0.9f);
    [Tooltip("Maximum scale that the item can be created")] public Vector3 maxScale = new Vector3(1.1f, 1.1f, 1.1f);
}