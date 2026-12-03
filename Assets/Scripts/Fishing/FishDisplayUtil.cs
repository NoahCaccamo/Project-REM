using UnityEngine;

public static class FishDisplayUtil
{
    /// <summary>
    /// Instantiates the fish's display model under parent, strips gameplay components,
    /// scales its longest side to targetSize and centres it on parent's origin.
    /// Parent should have a scale of 1.
    /// </summary>
    public static GameObject CreateModel(FishDefinition definition, Transform parent, float targetSize, int layer)
    {
        GameObject prefab = definition != null ? definition.DisplayModel : null;
        if (prefab == null) return null;

        GameObject go = Object.Instantiate(prefab, parent);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        foreach (var wrangler in go.GetComponentsInChildren<FishWrangler>(true)) Object.Destroy(wrangler);
        foreach (var col in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(col);
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(rb);

        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds b = GetBounds(renderers);
            float max = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (max > 0.0001f)
            {
                go.transform.localScale = Vector3.one * (targetSize / max);
            }

            b = GetBounds(renderers);
            go.transform.position += parent.position - b.center;
        }

        return go;
    }

    private static Bounds GetBounds(Renderer[] renderers)
    {
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }
}