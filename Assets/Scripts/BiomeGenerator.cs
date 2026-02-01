
using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.VisualScripting;
using UnityEngine;

public class BiomeGenerator : MonoBehaviour
{
    [SerializeField][Tooltip("Item Prefab included with tool")] GameObject itemObject;
    [SerializeField] Biome biome;

    List<Vector3> biomeVertices;
    List<Color> biomeColors;
    List<Vector2> points;
    int amountOfItems;
    int itemsPlaced;

    public Color GetBiomeColor()
    {
        return biome.backgroundColor;
    }

    public float GetBiomeHeight()
    {
        return biome.height;
    }

    public void SetBiome(Biome selectedBiome)
    {
        biome = selectedBiome;
        biomeVertices = new();
        biomeColors = new();
        points = new();
    }

    public void AddPoint(Vector2 point)
    {
        points.Add(point);
    }

    public void GenerateAllItems(System.Random prng)
    {
        amountOfItems = 0;
        itemsPlaced = 0;
        for (int i = 0; i < biome.items.Length; i++)
        {
            amountOfItems += (int)(points.Count / 100f * biome.items[i].density);
        }
        for (int i = 0; i < biome.items.Length; i++)
        {
            StartCoroutine(GenerateItem(i, prng));
        }
    }

    IEnumerator GenerateItem(int index, System.Random prng)
    {
        ItemWithDensity selectedItem = biome.items[index];
        int itemsToAdd = (int)(points.Count / 100f * selectedItem.density);  // 
        for (int i = 0; i < itemsToAdd; i++)
        {
            StartCoroutine(PlaceItem(selectedItem, prng));
        }
        yield return null;
    }

    // https://www.youtube.com/watch?v=XpG3YqUkCTY
    // https://stackoverflow.com/questions/1064901/random-number-between-2-double-numbers
    // https://discussions.unity.com/t/solved-strange-behavior-with-overlapbox/777728/7

    IEnumerator PlaceItem(ItemWithDensity selectedItem, System.Random prng)
    {
        itemsPlaced++;

        Vector2 decidedPoint = Vector2.Lerp(points[prng.Next(0, points.Count - 1)], points[prng.Next(0, points.Count - 1)], (float)prng.NextDouble());
        Vector3 rayStart = new Vector3(decidedPoint.x, selectedItem.item.maxHeight, decidedPoint.y);
        //Debug.Log(rayStart);
        if (!Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, Mathf.Infinity) || hit.transform.CompareTag("Item") || hit.transform.CompareTag("ItemShapeshift"))
        {
            if (itemsPlaced >= amountOfItems)
            {
                GetComponentInParent<MeshGenerator>().AddItemVertices(ref biomeVertices, ref biomeColors);
            }
            yield break;
        }
     
        GameObject newItemObject = Instantiate(itemObject, transform);
        GameObject newItem = Instantiate(selectedItem.item.item, newItemObject.transform);
        newItemObject.transform.position = hit.point;
        newItemObject.transform.rotation = Quaternion.Lerp(transform.rotation, transform.rotation * Quaternion.FromToRotation(newItem.transform.up, hit.normal), selectedItem.item.rotateTowardsNormal);
        newItemObject.transform.Rotate(Vector3.up, prng.Next(selectedItem.item.rotationRange.x, selectedItem.item.rotationRange.y), Space.Self);
        newItemObject.transform.localScale = new Vector3(
            (float)prng.NextDouble() * (selectedItem.item.maxScale.x - selectedItem.item.minScale.x) + selectedItem.item.minScale.x,
            (float)prng.NextDouble() * (selectedItem.item.maxScale.y - selectedItem.item.minScale.y) + selectedItem.item.minScale.y,
            (float)prng.NextDouble() * (selectedItem.item.maxScale.z - selectedItem.item.minScale.z) + selectedItem.item.minScale.z);
        if (selectedItem.item.needsCollision)
        {
            if (newItem.GetComponent<Rigidbody>() == null) newItem.AddComponent<Rigidbody>();
            newItem.GetComponent<Rigidbody>().isKinematic = true;
            newItem.GetComponent<Rigidbody>().useGravity = false;
            if (newItem.GetComponent<MeshCollider>() == null) newItem.AddComponent<MeshCollider>();
        }
        if (selectedItem.item.canShapeshift)
        {
            newItem.transform.tag = "ItemShapeshift";
            newItem.AddComponent<ItemScript>().itemId = selectedItem.item.id;
            //newItem.GetComponent<NetworkObject>().Spawn(true);
        }
        else
            newItem.transform.tag = "Item";

        if (newItem.GetComponent<Renderer>())
        {
            Bounds itemBounds = newItem.GetComponent<Renderer>().bounds;
            Physics.SyncTransforms();
            if (Physics.OverlapBox(itemBounds.center, itemBounds.extents / 2f, newItem.transform.rotation).Length > 1)
            {
                DestroyImmediate(newItemObject);
            }
            else
            {
                Vector3[] verts = newItem.GetComponent<MeshFilter>().sharedMesh.vertices;
                Vector2[] uvs = newItem.GetComponent<MeshFilter>().sharedMesh.uv;
                Texture2D tex = newItem.GetComponent<Renderer>().sharedMaterial.mainTexture as Texture2D;

                //Debug.Log(verts.Length);
                //Debug.Log(uvs.Length);
                int newVertLength = (int)(verts.Length * selectedItem.item.verticesTooKeep);
                int timesAmount = verts.Length / newVertLength;
                for (int i = 0; i < newVertLength; i++)
                {
                    biomeVertices.Add(newItem.transform.TransformPoint(verts[i* timesAmount]));
                    biomeColors.Add(tex.GetPixelBilinear(uvs[i* timesAmount].x, uvs[i* timesAmount].y));  
                }
                
            }

        }
        if (itemsPlaced >= amountOfItems)
        {
            GetComponentInParent<MeshGenerator>().AddItemVertices(ref biomeVertices, ref biomeColors);
        }
        yield return null;
    }
    

}
