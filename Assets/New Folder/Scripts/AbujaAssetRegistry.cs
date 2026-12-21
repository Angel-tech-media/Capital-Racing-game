using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Optional drop-in registry for real 3D .fbx / .glb / prefab models placed in Assets/Resources/Models/.
/// Expected resource keys (without extension): PlayerCar, RivalCar, TrafficCar, PalmTree, SavannaTree, CityGate.
/// When no custom prefab is present, builders seamlessly fall back to the sculpted procedural geometry.
/// </summary>
public static class AbujaAssetRegistry
{
    private static readonly Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>();

    public static GameObject LoadModel(string resourceKey)
    {
        if (string.IsNullOrEmpty(resourceKey))
            return null;

        GameObject cached;
        if (prefabCache.TryGetValue(resourceKey, out cached))
            return cached;

        GameObject loaded = Resources.Load<GameObject>("Models/" + resourceKey);
        prefabCache[resourceKey] = loaded;
        return loaded;
    }

    public static bool TryInstantiateModel(
        string resourceKey,
        Transform parent,
        Vector3 localPos,
        Quaternion localRot,
        Vector3 targetScale,
        out GameObject instance)
    {
        GameObject prefab = LoadModel(resourceKey);
        if (prefab == null)
        {
            instance = null;
            return false;
        }

        instance = Object.Instantiate(prefab, parent);
        instance.name = "Model_" + resourceKey;
        instance.transform.localPosition = localPos;
        instance.transform.localRotation = localRot;
        instance.transform.localScale = targetScale;

        // Strip colliders on visual child models so physics stays on the root rig
        Collider[] cols = instance.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            cols[i].enabled = false;
            Object.Destroy(cols[i]);
        }
        return true;
    }

    public static void ClearCache()
    {
        prefabCache.Clear();
    }
}
