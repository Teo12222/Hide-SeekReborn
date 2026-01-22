
using System.Collections.Generic;
using UnityEngine;

public class ItemDatabase : MonoBehaviour
{
    public static ItemDatabase Instance { get; private set; }

    [Header("Item Registry")]
    [SerializeField] private List<Item> items = new();

    private Dictionary<int, Item> itemById;

    void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        BuildLookup();
    }

    void BuildLookup()
    {
        itemById = new Dictionary<int, Item>();

        foreach (var item in items)
        {
            if (item == null)
                continue;

            if (itemById.ContainsKey(item.id))
            {
                Debug.LogError($"Duplicate Item ID detected: {item.id}", item);
                continue;
            }

            itemById.Add(item.id, item);
        }
    }

    public Item Get(int id)
    {
        if (!itemById.TryGetValue(id, out var item))
        {
            Debug.LogError($"Item ID {id} not found in ItemDatabase");
            return null;
        }

        return item;
    }
}
