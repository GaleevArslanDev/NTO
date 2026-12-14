using UnityEngine;

namespace NTO.Frontier
{
    public sealed class StormAtmosphere : MonoBehaviour
    {
        public FrontierWorld world;
        public Light sunlight;
        public MeshRenderer horizon;
        private MaterialPropertyBlock block;
        private static readonly int Sand = Shader.PropertyToID("_Color");
        public Color sandColor = new Color(.73f,.39f,.21f);
        [Min(5)] public float visibility = 45;
        [Range(0,1)] public float daylight = .52f;
        private bool saved, fog;
        private float start, end, lightLevel;
        private Color color;
        private FogMode mode;

        private void LateUpdate()
        {
            if (!world || world.state.weather != Weather.Storm) { ResetSky(); return; }
            if (!saved)
            {
                fog=RenderSettings.fog;
                color=RenderSettings.fogColor;
                mode=RenderSettings.fogMode;
                start=RenderSettings.fogStartDistance;
                end=RenderSettings.fogEndDistance;
                lightLevel=sunlight ? sunlight.intensity : 0;
                saved=true;
            }
            float t=world.state.eventTimer/Mathf.Max(.01f,world.state.eventDuration);
            float strength=Mathf.SmoothStep(0,1,Mathf.Min(t,1-t)*5);
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.Linear;
            RenderSettings.fogColor=Color.Lerp(color,sandColor,strength);
            RenderSettings.fogStartDistance=Mathf.Lerp(fog?start:900,0,strength);
            RenderSettings.fogEndDistance=Mathf.Lerp(fog?end:1600,visibility,strength);
            if (sunlight) sunlight.intensity=lightLevel*Mathf.Lerp(1,daylight,strength);

            // The skybox ignores scene fog. Depth-test a camera-centred shell
            // against nearby scenery, using exactly the same colour as the fog.
            if (!horizon) return;
            var cam = Camera.main;
            horizon.enabled = cam && strength > 0;
            if (!horizon.enabled) return;
            horizon.transform.position = cam.transform.position;
            horizon.transform.localScale = Vector3.one * (2 * Mathf.Min(visibility,cam.farClipPlane*.94f));
            block ??= new MaterialPropertyBlock();
            var tint = RenderSettings.fogColor;
            tint.a = strength;
            block.SetColor(Sand,tint);
            horizon.SetPropertyBlock(block);
        }

        private void OnDisable() => ResetSky();

        private void ResetSky()
        {
            if (horizon) horizon.enabled=false;
            if (!saved) return;
            RenderSettings.fog=fog;
            RenderSettings.fogColor=color;
            RenderSettings.fogMode=mode;
            RenderSettings.fogStartDistance=start;
            RenderSettings.fogEndDistance=end;
            if (sunlight) sunlight.intensity=lightLevel;
            saved=false;
        }
    }
}
