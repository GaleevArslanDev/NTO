using UnityEngine;

namespace NTO.Frontier
{
    // Attach in an isolated scene. Restore the authored environment even on interruption.
    public sealed class StormAtmosphere : MonoBehaviour
    {
        public FrontierWorld world;
        public Light sunlight;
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
        }

        private void OnDisable() => ResetSky();

        private void ResetSky()
        {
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
