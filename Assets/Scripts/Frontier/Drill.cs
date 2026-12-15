using Gameplay.Items;
using UnityEngine;
using UnityEngine.UI;

namespace NTO.Frontier
{
    [System.Serializable]
    public class HeatCosts
    {
        [Range(0,1)] public float wood=.15f, stone=.20f, metal=.35f, gold=.55f, crystal=.80f, pulse=.10f;

        public float For(Core.ItemType type)
        {
            switch(type)
            {
                case Core.ItemType.Wood: return wood;
                case Core.ItemType.Stone: return stone;
                case Core.ItemType.Metal: return metal;
                case Core.ItemType.CrystalBlue: return gold;
                default: return crystal;
            }
        }
    }

    public sealed class Drill : MonoBehaviour
    {
        public FrontierWorld world;
        public Transform miningSocket, pulseSocket;
        public LineRenderer beam, hexagon;
        public ParticleSystem contact;
        public MeshRenderer hotspot;
        [Min(0)] public float surfaceOffset = .009f;
        [Range(0,30)] public int precisionBurst = 9;
        public AudioSource motor;
        [Range(0,1)] public float laserVolume=.41f;
        [Range(0,.25f)] public float focusLift=.06f;
        private bool focused;
        private float gain;

        private void UpdateMotor()
        {
            if (!motor) return;
            float target=running && Time.timeScale>0 ? laserVolume+(focused ? .055f : 0) : 0;
            gain=Mathf.MoveTowards(gain,target,Time.unscaledDeltaTime*5);
            motor.volume=gain*Gameplay.Systems.SoundManager.EffectsLevel;
            motor.pitch=Mathf.MoveTowards(motor.pitch,1+(focused?focusLift:0),Time.unscaledDeltaTime*.75f);
            if (gain<=0 && !running && motor.isPlaying) motor.Stop();
        }
        public Slider temperature;
        public Image fill;
        public LayerMask obstacles = ~0;
        [Min(.01f)] public float radius = .14f;
        [Min(.1f)] public float lifetime = 2.25f;
        [Min(1)] public float first = 2, second = 2.5f, third = 3;
        [Min(1)] public float durationMultiplier = 3.75f, coolSeconds = 32, forcedSeconds = 14;
        [Min(.1f)] public float hitLifetime = .9f;
        public HeatCosts costs = new HeatCosts();
        public Transform view;
        public TMPro.TMP_Text readout;
        public ParticleSystem steam;
        public bool Locked => State.tool.Locked;
        public void Pulse() => UpdateHeat(0, costs.pulse, false);
        [Min(0)] public float delay = .5f;
        public Color miningColor = new Color(.055f,.38f,1f);
        public Color glow = new Color(.26f,1,.92f);
        private CollectableItem item;
        private Collider surface;
        private Vector3 local;
        private float ttl, rest;
        private bool scored, running;
        private Expedition State => world.state;
        private float Radius => radius * (1 + State.levels.focus * .12f);
        private Vector3 miningTarget;

        private void OnEnable() => Camera.onPreCull += BeforeCameraRender;

        private void BeforeCameraRender(Camera camera)
        {
            if (running && camera == Camera.main)
                DrawBeam(beam, miningSocket, miningTarget);
        }

        // Camera rays select targets only. Always sample the visible model's socket
        // after camera movement, including the frame when a pulse first appears.
        public static void DrawBeam(LineRenderer line, Transform socket, Vector3 target)
        {
            if (!line) return;
            if (!socket || !socket.gameObject.activeInHierarchy)
            {
                line.enabled = false;
                return;
            }

            Vector3 origin = socket.position;
            Vector3 delta = target - origin;
            float depth = Vector3.Dot(delta, socket.forward);
            if (depth <= 0.001f)
            {
                // A close surface can be behind the socket. Never draw back into the camera.
                line.enabled = false;
                return;
            }

            line.useWorldSpace = true;
            line.positionCount = 3;
            line.SetPosition(0, origin);
            // Keep the first few centimetres aligned with the model.
            line.SetPosition(1, origin + socket.forward * Mathf.Min(.06f, depth * .15f));
            line.SetPosition(2, target);
            line.enabled = true;
        }

        private void Awake()
        {
            if (!beam || !hexagon || !world || !miningSocket || beam == hexagon)
            {
                Debug.LogError("Drill needs a world, a mining socket and two distinct renderers.",this);
                enabled = false;
                return;
            }
            beam.useWorldSpace = hexagon.useWorldSpace = true;
            beam.positionCount = 3;
            hexagon.loop = true;
            hexagon.positionCount = 6;
            beam.enabled = hexagon.enabled = false;
            if (motor) { motor.loop = true; motor.Stop(); }
        }

        public void Tick(float reach, LayerMask items, float speed, bool input)
        {
            float dt = Time.deltaTime;
            if (dt <= 0) { SetRunning(false); hexagon.enabled=false; return; }
            if (view && Camera.main && view.parent != Camera.main.transform)
                view.SetParent(Camera.main.transform,false);
            float work = 0;
            var state = State;
            var heat = state.tool;
            Camera cam = Camera.main;
            RaycastHit hit = default;
            var next = input && cam && Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out hit,
                reach, items.value | obstacles.value, QueryTriggerInteraction.Ignore) &&
                (items.value & (1 << hit.collider.gameObject.layer)) != 0
                ? hit.collider.GetComponentInParent<CollectableItem>() : null;
            if (next && (next.CanBeCollected || !next.data)) next = null;
            if (item != next || (!item && running)) Release();
            item = next;
            bool held = item && Input.GetMouseButton(1);
            bool active = held && !heat.Locked && dt > 0;
            if (!held && !heat.Locked && item && item.IsBeingBroken) Release();
            if (item && surface != hit.collider) { surface = hit.collider; ttl = rest = 0; }
            if (item) UpdateSpot(cam, hit, reach, dt);
            else hexagon.enabled = false;

            bool accurate = active && hexagon.enabled &&
                (hit.point - surface.transform.TransformPoint(local)).sqrMagnitude <= Radius * Radius;
            if (active)
            {
                if (!item.IsBeingBroken)
                {
                    if (state.miningId != item.GetResourceId()) Forget();
                    state.miningId = item.GetResourceId();
                    item.BeginDrill(state.progress);
                }
                if (!running)
                {
                    if (motor && !motor.isPlaying) { motor.volume=0; motor.Play(); }
                    world.Emit(Cue.Drill, hit.point);
                }
                ShowContact(hit, cam, accurate && !scored);
                if (accurate && !scored)
                {
                    scored = true;
                    state.streak++;
                    ttl = Mathf.Min(ttl,hitLifetime);
                    world.Emit(Cue.Critical, hit.point);
                }
                miningTarget = hit.point;
                beam.startColor = beam.endColor = accurate
                    ? Color.Lerp(miningColor, Color.white, .18f) : miningColor;
                focused=accurate;
                float factor = state.MiningFactor(accurate, first, second, third);
                float rate = speed * factor / durationMultiplier;
                float previous = state.progress;
                state.progress = Mathf.Clamp01(state.progress + dt * rate / Mathf.Max(.01f,item.data.breakTime));
                work = (state.progress - previous) * costs.For(item.data.type);
                bool perfect = state.streak >= 2 && !state.missed;
                item.AdvanceDrill(state.progress, perfect ? state.levels.bonus : 0);
                if (state.progress >= 1)
                {
                    if (perfect) world.Emit(Cue.Perfect, hit.point);
                    Forget();
                    item = null;
                    ttl = 0;
                    hexagon.enabled = false;
                }
            }
            SetRunning(active && item);
            UpdateHeat(dt, work, accurate);
        }

        private void UpdateHeat(float dt, float work, bool accurate)
        {
            var heat = State.tool;
            float before = heat.heat;
            bool locked = heat.Locked;
            heat.Step(dt, work, accurate, State.levels, forcedSeconds, delay, coolSeconds);
            if (heat.Locked != locked)
            {
                SetRunning(false);
                world.Emit(heat.Locked ? Cue.Overheat : Cue.Ready, transform.position);
            }
            else if (before < .8f && heat.heat >= .8f) world.Emit(Cue.Warning,transform.position);
            if (temperature) temperature.normalizedValue = heat.heat;
            Color tint = heat.Locked ? new Color(1,.23f,.12f) : heat.heat >= .8f ?
                new Color(1,.55f,.15f) : heat.heat >= .6f ? Color.yellow : glow;
            if (fill)
            {
                fill.fillAmount = heat.heat;
                fill.color = tint;
            }
            if (readout)
            {
                readout.color = tint;
                readout.SetText("{0}%", Mathf.RoundToInt(heat.heat * 100));
            }
            if (steam && steam.gameObject.activeInHierarchy && steam.isEmitting != heat.Locked)
            {
                if (heat.Locked) steam.Play(true);
                else steam.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void LateUpdate()
        {
            UpdateMotor();
            if (view && view.gameObject.activeSelf != (Cursor.lockState == CursorLockMode.Locked))
                view.gameObject.SetActive(Cursor.lockState == CursorLockMode.Locked);

        }

        private void UpdateSpot(Camera cam, RaycastHit hit, float reach, float dt)
        {
            if (!State.tool.Locked) { ttl -= dt; rest -= dt; }
            var eye = cam.transform.position;
            Vector3 point = surface.transform.TransformPoint(local);
            Vector3 dir = point - eye;
            bool visible = ttl > 0 && Physics.Raycast(eye,dir,out var check,dir.magnitude+.03f,
                obstacles.value | (1 << surface.gameObject.layer),QueryTriggerInteraction.Ignore)
                && check.collider == surface && (check.point-point).sqrMagnitude < .001f;
            if (!visible)
            {
                if (hexagon.enabled && running && !scored) { State.streak = 0; State.missed = true; }
                hexagon.enabled = false;
                if (rest > 0 || State.tool.Locked) return;
                rest = .12f;
                Bounds bounds = surface.bounds;
                for (int i=0;i<16;i++)
                {
                    Vector3 sample = bounds.center + Vector3.Scale(Random.insideUnitSphere,bounds.extents);
                    if (!Physics.Raycast(eye,sample-eye,out var h,reach,obstacles.value | (1<<surface.gameObject.layer),
                        QueryTriggerInteraction.Ignore) || h.collider != surface) continue;
                    if ((point-h.point).magnitude < Radius && i < 13) continue;
                    hit = h;
                    break;
                }
                point = hit.point;
                local = surface.transform.InverseTransformPoint(point);
                scored = false;
                ttl = lifetime * (1 + State.levels.focus * .1f);
            }
            hexagon.enabled = true;
            Vector3 center = Vector3.MoveTowards(point,eye,.025f);
            float size = Radius * (1 + .075f * Mathf.Sin(Time.time*9));
            for (int i=0;i<6;i++)
            {
                float a = i * Mathf.PI / 3;
                hexagon.SetPosition(i,center + size * (cam.transform.right*Mathf.Cos(a)+cam.transform.up*Mathf.Sin(a)));
            }
            Color c = scored ? Color.white : glow;
            c.a = Mathf.Clamp01(ttl * 7) * (.8f + .2f * Mathf.Sin(Time.time*9));
            hexagon.startColor = hexagon.endColor = c;
        }

        private void ShowContact(RaycastHit hit, Camera cam, bool precisionHit)
        {
            // Keep the marker just clear of the surface, even at grazing angles.
            var point = hit.point + hit.normal * surfaceOffset;
            if (hotspot)
            {
                hotspot.transform.SetPositionAndRotation(point, cam.transform.rotation);
                hotspot.enabled = true;
            }
            if (!contact) return;
            contact.transform.SetPositionAndRotation(point, Quaternion.FromToRotation(Vector3.forward, hit.normal));
            if (!running)
            {
                var main = contact.main;
                var tint = Color.Lerp(item.data.particleColor, new Color(.54f,.41f,.32f), .38f);
                tint.a = 1;
                main.startColor = tint;
                contact.Play();
            }
            if (precisionHit && precisionBurst > 0) contact.Emit(precisionBurst);
        }

        private void SetRunning(bool value)
        {
            if (value) DrawBeam(beam, miningSocket, miningTarget);
            else beam.enabled = false;
            if (!value && hotspot) hotspot.enabled = false;
            if (!value && running)
            {
                focused=false;
                if (contact) contact.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            running = value;
        }

        private void Forget()
        {
            State.miningId = null;
            State.progress = State.streak = 0;
            State.missed = false;
        }

        private void Release()
        {
            if (item && item.IsBeingBroken) { item.StopBreaking(.18f); Forget(); }
            item = null;
            surface = null;
            ttl = rest = 0;
            hexagon.enabled = false;
            SetRunning(false);
        }

        private void OnDisable()
        {
            Camera.onPreCull -= BeforeCameraRender;
            if (world && beam && hexagon) Release();
            gain=0;
            if (motor) motor.Stop();
        }
    }
}
