using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Renders a spinning fish model into a RenderTexture shown by a RawImage.
/// Place this object far from the level (e.g. y = -5000). Needs a "FishDisplay" layer that the main camera does not render.
/// </summary>
public class FishModelStage : MonoBehaviour
{
    [SerializeField] Camera stageCamera;
    [SerializeField] RawImage view;
    [SerializeField] Transform modelRoot;   // scale 1, spins around Y
    [SerializeField] string layerName = "FishDisplay";
    [SerializeField] Vector2Int textureSize = new Vector2Int(256, 256);
    [SerializeField] float modelSize = 1f;
    [SerializeField] float spinSpeed = 90f;

    RenderTexture rt;
    GameObject current;
    int layer;

    void Awake()
    {
        layer = LayerMask.NameToLayer(layerName);
        if (layer < 0)
        {
            Debug.LogError($"Layer '{layerName}' does not exist. Add it in Project Settings > Tags and Layers.", this);
            enabled = false;
            return;
        }

        rt = new RenderTexture(textureSize.x, textureSize.y, 24, RenderTextureFormat.ARGB32) { name = "FishStageRT" };
        rt.Create();

        stageCamera.transform.SetPositionAndRotation(modelRoot.position + new Vector3(0f, 0f, -5f), Quaternion.identity);
        stageCamera.orthographic = true;
        stageCamera.orthographicSize = modelSize * 0.6f;
        stageCamera.nearClipPlane = 0.1f;
        stageCamera.farClipPlane = 20f;
        stageCamera.clearFlags = CameraClearFlags.SolidColor;
        stageCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        stageCamera.cullingMask = 1 << layer;
        stageCamera.targetTexture = rt;
        stageCamera.enabled = false;

        view.texture = rt;
        view.raycastTarget = false;
    }

    void OnDestroy()
    {
        if (rt != null) rt.Release();
    }

    void Update()
    {
        if (current != null)
        {
            modelRoot.Rotate(0f, spinSpeed * Time.unscaledDeltaTime, 0f, Space.World);
        }
    }

    public void Show(FishDefinition definition)
    {
        Clear();
        if (!enabled) return;

        modelRoot.rotation = Quaternion.identity;
        current = FishDisplayUtil.CreateModel(definition, modelRoot, modelSize, layer);
        stageCamera.enabled = current != null;
    }

    public void Clear()
    {
        if (current != null) Destroy(current);
        current = null;
        if (stageCamera != null) stageCamera.enabled = false;
    }
}