using UnityEngine;
using UnityEngine.UI;

public class CollectableSlider : MonoBehaviour
{
    [Header("World placement")]
    [Tooltip("Width in world units. Keeps the original frame proportions."), Min(0.01f)]
    [SerializeField] private float worldWidth = 1.15f;
    [Tooltip("Vertical gap above the resource mesh, in world units.")]
    [SerializeField] private float heightOffset = 0.25f;

    [Header("Segments")]
    [SerializeField] private Image[] divisions;
    [SerializeField] private Color segmentColor = new Color(0.36f, 0.98f, 0.96f);
    [Range(0, 1)] [SerializeField] private float brightness = 0.58f;
    [Range(0, 1)] [SerializeField] private float opacity = 0.94f;
    [Tooltip("Additional tilt in degrees. The material already includes the original slant.")]
    [Range(-5, 5)] [SerializeField] private float tilt;
    [Tooltip("Distance between segment centers in the original 100-unit frame.")]
    [Range(10, 17)] [SerializeField] private float spacing = 14.666667f;
    [Tooltip("1 fades over a whole step. 2 fades over the final half of each step.")]
    [Range(1, 10)] [SerializeField] private float fadeSpeed = 2f;

    private void OnEnable()
    {
        Transform canvas = transform.parent;
        Transform resource = canvas.parent;
        if (resource && resource.TryGetComponent(out MeshRenderer mesh))
        {
            Bounds bounds = mesh.bounds;
            canvas.position = bounds.center + Vector3.up * (bounds.extents.y + heightOffset);
            // Original 100x100 frame has a 12.5 x 1.5 transform and nonuniform canvas scale.
            Vector3 scale = resource.lossyScale;
            canvas.localScale = new Vector3(worldWidth / (1250f * Mathf.Max(0.001f, Mathf.Abs(scale.x))),
                worldWidth * 0.22f / (150f * Mathf.Max(0.001f, Mathf.Abs(scale.y))), 1);
        }

        Color tint = segmentColor * brightness;
        tint.a = segmentColor.a * opacity;
        for (int i = 0; i < divisions.Length; i++)
        {
            Image segment = divisions[i];
            segment.color = tint;
            RectTransform rect = segment.rectTransform;
            rect.anchoredPosition = new Vector2(50.166667f - (i - (divisions.Length - 1) * 0.5f) * spacing,
                rect.anchoredPosition.y);
            rect.localRotation = Quaternion.Euler(0, 0, tilt);
        }
        UpdateSlider(0);
    }

    public void UpdateSlider(float value)
    {
        float steps = Mathf.Clamp01(value) * divisions.Length;
        for (int i = 0; i < divisions.Length; i++)
        {
            float alpha = Mathf.SmoothStep(0, 1, (i + 1 - steps) * fadeSpeed);
            CanvasRenderer renderer = divisions[i].canvasRenderer;
            if (renderer.GetAlpha() != alpha)
                renderer.SetAlpha(alpha);
        }
    }
}
