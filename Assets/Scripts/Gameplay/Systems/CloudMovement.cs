using UnityEngine;
using UnityEngine.Rendering;

// Only pooled clouds are driven by CloudSpawner. Hand-placed scenery stays untouched.
[DisallowMultipleComponent]
public class CloudMovement : MonoBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private Renderer[] _renderers;
    private Transform _root;
    private Quaternion _rotation;
    private Vector3 _baseScale;
    private Vector3 _pivotOffset;
    private Color _color;
    private float _speed;
    private float _visibility;
    private float _lastAlpha = -1;
    public Vector3 Center { get; private set; }

    internal void Initialize(Material material, bool shadows)
    {
        _root = transform;
        _rotation = _root.rotation;
        _baseScale = _root.localScale;
        _renderers = GetComponentsInChildren<Renderer>(true);
        Bounds bounds = _renderers[0].bounds;
        foreach (var part in _renderers)
        {
            bounds.Encapsulate(part.bounds);
            part.sharedMaterial = material;
            part.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            part.receiveShadows = false;
        }
        // Normalize different source models by their horizontal span in world units.
        _baseScale /= Mathf.Max(0.001f, Mathf.Max(bounds.size.x, bounds.size.z));
        _color = material.color;
    }

    internal void Place(Vector3 center, float size, float yaw, float aspect, float speed, bool prefill)
    {
        _root.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * _rotation;
        _root.localScale = Vector3.Scale(_baseScale, new Vector3(aspect, 1 / aspect, 1)) * size;
        Bounds bounds = _renderers[0].bounds;
        for (int i = 1; i < _renderers.Length; i++)
            bounds.Encapsulate(_renderers[i].bounds);
        _pivotOffset = _root.position - bounds.center;
        Center = center;
        _root.position = center + _pivotOffset;
        _speed = speed;
        _visibility = prefill ? 1 : 0;
    }

    internal bool Advance(Vector3 origin, Vector3 wind, float dt, float radius, float limit,
        float fadeIn, float fadeOut, MaterialPropertyBlock block)
    {
        Center += wind * (_speed * dt);
        _root.position = Center + _pivotOffset;
        Vector3 offset = Center - origin;
        offset.y = 0;
        float distance = offset.magnitude;
        bool leaving = distance > radius;
        _visibility = Mathf.MoveTowards(_visibility, leaving ? 0 : 1, dt / (leaving ? fadeOut : fadeIn));
        float alpha = Mathf.SmoothStep(0, 1, _visibility) *
                      Mathf.SmoothStep(0, 1, Mathf.InverseLerp(limit, radius, distance));
        if (alpha != _lastAlpha)
        {
            Color tint = _color;
            tint.a *= alpha;
            block.SetColor(ColorId, tint);
            foreach (var part in _renderers)
                part.SetPropertyBlock(block);
            _lastAlpha = alpha;
        }
        return leaving && alpha <= 0;
    }
}
