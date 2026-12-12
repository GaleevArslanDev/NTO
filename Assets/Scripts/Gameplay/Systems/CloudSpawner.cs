using UnityEngine;

public class CloudSpawner : MonoBehaviour
{
    [Header("Pool • built at scene start")]
    [Tooltip("Cloud models. Each root needs CloudMovement and a mesh renderer.")]
    [SerializeField] private GameObject[] cloudPrefabs;
    [Tooltip("Shared fade material with a _Color property.")]
    [SerializeField] private Material cloudMaterial;
    [Range(1, 150)] [SerializeField] private int cloudCount = 56;
    [Tooltip("Fraction of Cloud Count populated on startup.")]
    [Range(0, 1)] [SerializeField] private float cloudDensity = 0.85f;
    [SerializeField] private bool castShadows;

    [Header("Sky volume • world units")]
    [Tooltip("Optional center. Defaults to the main camera. Only X and Z are used.")]
    [SerializeField] private Transform observer;
    [Min(10)] [SerializeField] private float spawnRadius = 680;
    [Tooltip("Hard outer edge of the fade band.")]
    [Min(11)] [SerializeField] private float despawnDistance = 835;
    [Min(1)] [SerializeField] private float minHeight = 145;
    [Min(1)] [SerializeField] private float maxHeight = 265;
    [Tooltip("Horizontal span before random yaw and aspect variation.")]
    [Min(1)] [SerializeField] private float minScale = 85;
    [Min(1)] [SerializeField] private float maxScale = 175;
    [Tooltip("Yaw in degrees, relative to the model's original rotation.")]
    [SerializeField] private Vector2 rotationRange = new Vector2(0, 360);
    [Range(0, 0.3f)] [SerializeField] private float aspectVariation = 0.14f;

    [Header("Wind and visibility")]
    [Tooltip("World X and Z. Zero pauses drift.")]
    [SerializeField] private Vector2 windDirection = new Vector2(0.25f, 1);
    [Min(0)] [SerializeField] private float minSpeed = 4;
    [Min(0)] [SerializeField] private float maxSpeed = 6;
    [Tooltip("Seconds to reach full opacity after recycling.")]
    [Min(0.1f)] [SerializeField] private float fadeInDuration = 8;
    [Tooltip("Seconds to fade outside Spawn Radius, capped by Despawn Distance.")]
    [Min(0.1f)] [SerializeField] private float fadeOutDuration = 10;

    private readonly System.Random _random = new System.Random();
    private CloudMovement[] _pool;
    private MaterialPropertyBlock _block;

    private Vector3 Wind => new Vector3(windDirection.x, 0, windDirection.y).normalized;

    private void OnValidate()
    {
        despawnDistance = Mathf.Max(spawnRadius + 1, despawnDistance);
        maxHeight = Mathf.Max(minHeight, maxHeight);
        maxScale = Mathf.Max(minScale, maxScale);
        maxSpeed = Mathf.Max(minSpeed, maxSpeed);
    }

    private float Sample(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

    private void Start()
    {
        if (!cloudMaterial || !cloudMaterial.HasProperty("_Color") || cloudPrefabs == null || cloudPrefabs.Length == 0)
        {
            Debug.LogError("Assign the cloud prefabs and fade material.", this);
            enabled = false;
            return;
        }

        foreach (var prefab in cloudPrefabs)
        {
            if (prefab && prefab.GetComponent<CloudMovement>() && prefab.GetComponentInChildren<MeshRenderer>())
                continue;
            Debug.LogError("Every cloud needs CloudMovement on its root and a MeshRenderer.", this);
            enabled = false;
            return;
        }

        _block = new MaterialPropertyBlock();
        _pool = new CloudMovement[Mathf.RoundToInt(cloudCount * cloudDensity)];
    }

    private void LateUpdate()
    {
        if (!observer || !observer.gameObject.activeInHierarchy)
        {
            Camera camera = Camera.main;
            if (!camera) return;
            observer = camera.transform;
        }

        Vector3 origin = observer.position;
        Vector3 wind = Wind;
        float dt = Time.deltaTime;
        for (int i = 0; i < _pool.Length; i++)
        {
            CloudMovement cloud = _pool[i];
            if (!cloud)
            {
                var prefab = cloudPrefabs[_random.Next(cloudPrefabs.Length)];
                cloud = Instantiate(prefab, transform).GetComponent<CloudMovement>();
                cloud.Initialize(cloudMaterial, castShadows);
                Place(cloud, origin, wind, true);
                _pool[i] = cloud;
            }

            if (cloud.Advance(origin, wind, dt, spawnRadius, despawnDistance,
                    fadeInDuration, fadeOutDuration, _block))
                Place(cloud, origin, wind, false);
        }
    }

    private void Place(CloudMovement cloud, Vector3 origin, Vector3 wind, bool prefill)
    {
        // Pick the least crowded candidate. Fixed work even with a very dense sky.
        Vector3 best = origin;
        float bestGap = -1;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector3 point;
            if (prefill || wind == Vector3.zero)
            {
                float angle = Sample(0, 2 * Mathf.PI);
                float radius = spawnRadius * Mathf.Sqrt(Sample(0, 1));
                point = origin + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
            }
            else
            {
                // Sample across the wind front, including the edges of the disk.
                float lateral = Sample(-0.99f, 0.99f);
                Vector3 side = new Vector3(wind.z, 0, -wind.x);
                point = origin + (side * lateral - wind * Mathf.Sqrt(1 - lateral * lateral))
                    * (spawnRadius * Sample(0.9f, 0.995f));
            }

            float gap = float.MaxValue;
            foreach (var other in _pool)
            {
                if (!other || other == cloud) continue;
                Vector3 offset = other.Center - point;
                offset.y = 0;
                gap = Mathf.Min(gap, offset.sqrMagnitude);
            }
            if (gap <= bestGap) continue;
            best = point;
            bestGap = gap;
        }

        best.y = Sample(minHeight, maxHeight);
        cloud.Place(best, Sample(minScale, maxScale), Sample(rotationRange.x, rotationRange.y),
            Sample(1 - aspectVariation, 1 + aspectVariation), Sample(minSpeed, maxSpeed), prefill);
    }

    private void OnDrawGizmosSelected()
    {
        Transform focus = observer ? observer : Camera.main ? Camera.main.transform : transform;
        Vector3 center = focus.position;
        center.y = minHeight;
        Gizmos.color = Color.cyan;
        DrawRing(center, spawnRadius);
        center.y = maxHeight;
        DrawRing(center, spawnRadius);
        Gizmos.color = Color.yellow;
        DrawRing(center, despawnDistance);
        Gizmos.DrawRay(center, Wind * spawnRadius);
    }

    private static void DrawRing(Vector3 center, float radius)
    {
        Vector3 previous = center + Vector3.right * radius;
        for (int i = 1; i <= 64; i++)
        {
            float angle = i * Mathf.PI / 32;
            Vector3 next = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }
}
