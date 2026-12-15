using System;
using System.Collections.Generic;
using Core;
using Gameplay.Items;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace NTO.Frontier
{
    public sealed partial class FrontierWorld : MonoBehaviour
    {
        public Expedition state = new Expedition();
        public CharacterController player;
        public Transform depot;
        public LayerMask terrain, blocked;
        public bool story, menu, combat, blockCombat = true;
        public KeyCode recallKey = KeyCode.R;
        public enum Destination { Village, Return, Beacon }
        public Destination destination;
        public Slider charge;
        public ParticleSystem warp, sand, dust;
        public Transform meteor;
        public UnityEvent<float> stormIntensity;
        public UnityEvent<Vector3> relocated;
        public Vector2 interval = new Vector2(180,420);
        [Range(0,1)] public float stormChance = .15f;
        public float stormSeconds = 150, descent = 6, eventRange = 95;
        public bool eventsEnabled = true, regenerate = true;
        public float spacing = 4, recovery = 480;
        public int maxSites = 128;
        public MiningWeights miningWeights = new MiningWeights();
        public DroneView[] droneModels = Array.Empty<DroneView>();
        public SiteModel[] resources = Array.Empty<SiteModel>();
        [Serializable] public struct SiteModel { public ItemType type; public CollectableItem prefab; }
        [Serializable] public struct DroneView { public Role role; public Transform prefab; }
        public event Action<Cue,Vector3> Signal;
        private readonly Dictionary<int,CollectableItem> views = new Dictionary<int,CollectableItem>();
        private readonly Dictionary<int,Transform> drones = new Dictionary<int,Transform>();
        private readonly Dictionary<int,LineRenderer> miningBeams = new Dictionary<int,LineRenderer>();
        private readonly Dictionary<int,Transform> lenses = new Dictionary<int,Transform>();
        private readonly Plane[] frustum = new Plane[6];
        private bool hasCamera;
        private float held, elapsed;
        private Action<Cue,Vector3> emit;
        private void Awake() { Instance=this; emit = Emit; }
        public void Emit(Cue cue, Vector3 point) => Signal?.Invoke(cue,point);
        // Defer saving until the existing inventory has accepted the in-flight item.
        public bool CanSnapshot => !Mtb.Instance || !Mtb.Instance.CollectionPending;
        public string Snapshot() => CanSnapshot ? JsonUtility.ToJson(state) : null;

        public bool Restore(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            Expedition saved;
            try { saved = JsonUtility.FromJson<Expedition>(json); }
            catch (ArgumentException) { return false; }
            if (saved == null || !saved.Valid()) return false;
            foreach (var view in views.Values) if (view) Destroy(view.gameObject);
            foreach (var view in drones.Values) if (view) Destroy(view.gameObject);
            if (sand) sand.Stop();
            if (meteor) meteor.gameObject.SetActive(false);
            stormIntensity?.Invoke(0);
            views.Clear();
            drones.Clear();
            miningBeams.Clear();
            lenses.Clear();
            held = elapsed = 0;
            state = saved;
            // Inventory entries in transit at save time have not been credited yet.
            if (state.pendingUnits > 0 && Enum.IsDefined(typeof(ItemType),state.pendingType))
                state.warehouse.counts[(int)state.pendingType] += state.pendingUnits;
            state.pendingUnits=0;
            applyFleet=true;
            return true;
        }

        public bool PlaceBeacon()
        {
            if (state.levels.recall < 5 || !Ground(player.transform.position, out var p)) return false;
            state.beacon = p;
            return state.hasBeacon = true;
        }

        private bool Ground(Vector3 center, out Vector3 p)
        {
            p = center;
            var ground = Terrain.activeTerrain;
            if (!ground || !ground.GetComponent<TerrainCollider>().Raycast(
                new Ray(center + Vector3.up*80,Vector3.down),out var h,160) || h.normal.y < .8f) return false;
            p = h.point;
            float radius = Mathf.Max(.6f, player.radius);
            int hits=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*(radius+.06f),
                p+Vector3.up*Mathf.Max(radius+.06f,player.height-radius+.1f),radius,overlap,blocked,QueryTriggerInteraction.Ignore);
            if (hits == overlap.Length) return false;
            for (int i=0;i<hits;i++)
                if (!(overlap[i] is TerrainCollider) && !overlap[i].transform.IsChildOf(player.transform)) return false;
            return true;
        }

        private void Recall(float dt)
        {
            int rank = state.levels.recall;
            state.recallCooldown = Mathf.Max(0,state.recallCooldown-dt);
            float duration = rank <= 1 ? 3 : rank == 2 ? 1.6f : .35f;
            bool allowed = rank > 0 && state.recallCooldown <= 0 && !story && !menu && (!combat || !blockCombat)
                && Cursor.lockState == CursorLockMode.Locked && !Input.GetMouseButton(1) && !Input.GetMouseButton(0);
            if (!allowed || !Input.GetKey(recallKey))
            {
                if (held > 0) Emit(Cue.Cancel,player.transform.position);
                held = 0;
            }
            else
            {
                if (held == 0) Emit(Cue.Charge,player.transform.position);
                held += dt;
                if (held >= duration)
                {
                    held = 0;
                    if (!Travel(rank)) Emit(Cue.Cancel,player.transform.position);
                }
            }
            if (charge) charge.normalizedValue = held / duration;
        }

        private bool Travel(int rank)
        {
            Vector3 point = depot.position;
            if (destination == Destination.Return)
            {
                if (rank < 4 || !state.hasReturn || (player.transform.position - depot.position).magnitude > 12) return false;
                point = state.previous;
            }
            if (destination == Destination.Beacon)
            {
                if (rank < 5 || !state.hasBeacon) return false;
                point = state.beacon;
            }
            if (!Ground(point,out var safe)) return false;
            Vector3 from = player.transform.position;
            if (rank >= 4 && destination == Destination.Village)
            {
                state.previous = from;
                state.hasReturn = true;
            }
            if (destination == Destination.Return) state.hasReturn = false;
            Emit(Cue.Depart,from);
            player.enabled = false;
            player.transform.position = safe + Vector3.up*(player.height*.5f-player.center.y+.08f);
            player.enabled = true;
            Gameplay.Characters.Player.PlayerController.Instance.ResetFall();
            relocated?.Invoke(player.transform.position);

            state.recallCooldown = rank == 1 ? 90 : rank == 2 ? 60 : 30;
            destination = Destination.Village;
            Emit(Cue.Arrive,player.transform.position);
            return true;
        }

        [ContextMenu("Seed test deposit in Play Mode")]
        private void TestDeposit()
        {
            if (Application.isPlaying) Seed(transform.position, Kind.Vein, ItemType.Stone, 5, 12);
        }

        public int Seed(Vector3 center, Kind kind, ItemType type, int count, float radius)
        {
            int group = state.nextId, added = 0;
            for (int i=0;i<count*12 && added<count && state.sites.Count<maxSites;i++)
            {
                var off = Random.insideUnitCircle*radius;
                if (!Ground(center + new Vector3(off.x,0,off.y),out var p) || !Remote(p)) continue;
                bool taken = false;
                foreach (var s in state.sites)
                    if ((s.point-p).sqrMagnitude < spacing*spacing) { taken=true; break; }
                if (taken) continue;
                var resource = kind==Kind.Mixed && resources.Length>0 ? resources[Random.Range(0,resources.Length)].type : type;
                int units = Expedition.Yield(resource,Random.value);
                state.sites.Add(new Site { id=state.nextId++,group=group,kind=kind,point=p,
                    type=resource,
                    stage=added,hidden=kind==Kind.Vein && added>0,initial=units,remaining=units });
                added++;
            }
            if (added>0) Emit(Cue.Deposit,center);
            return added;
        }

        private bool Remote(Vector3 point) => (point-depot.position).sqrMagnitude>400 &&
            (point-player.transform.position).sqrMagnitude>36;

        [Min(.1f)] public float stormRise = 3;
        [Min(1)] public float pickupRadius = 3;
        public float StormStrength => Mathf.SmoothStep(0,1,
            Mathf.Min((state.eventDuration-state.eventTimer)/Mathf.Max(.1f,stormRise),state.eventTimer/10f));

        private Vector3 Landing(Drone d)
        {
            Vector3 origin = drones.TryGetValue(d.id,out var model) && model ? model.position : d.position;
            if (Ground(origin,out var point)) return point + Vector3.up*.31f;
            // Seek a clear patch beside a rock or building.
            for (int ring=1;ring<=8;ring++)
                for (int j=0;j<12;j++)
                {
                    float angle = (j+d.id)*Mathf.PI/6;
                    if (Ground(origin+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*ring,out point))
                        return point+Vector3.up*.31f;
                }
            return player.transform.position + Vector3.up*.31f;
        }

        public Drone NearbyDrone()
        {
            if (!player || story) return null;
            Drone nearest=null;
            float best=pickupRadius*pickupRadius;
            foreach (var d in state.fleet)
            {
                if (!d.grounded || !drones.TryGetValue(d.id,out var model) || !model ||
                    (model.position-d.position).sqrMagnitude>.01f) continue;
                float distance=(player.transform.position-d.position).sqrMagnitude;
                if (distance>best) continue;
                nearest=d;
                best=distance;
            }
            return nearest;
        }

        public bool RecoverDrone()
        {
            var d=NearbyDrone();
            if (d==null) return false;
            d.grounded=false;
            d.position+=Vector3.up*1.7f;
            Emit(Cue.Ready,d.position);
            return true;
        }

        private static bool CreditOre(ItemType type)
        {
            var bag=Inventory.Instance;
            if (!bag || bag.GetItemCount(type)>=bag.GetCapacity()) return false;
            bag.AddItem(type,1);
            return true;
        }

        private void Events(float dt)
        {
            if (state.weather == Weather.Quiet)
            {
                if (meteor) meteor.gameObject.SetActive(false);
                if (!eventsEnabled || story || (state.eventTimer-=dt)>0) return;
                Vector3 center = player.transform.position;
                var dir = Random.insideUnitCircle.normalized * Random.Range(25,eventRange);
                if (!Ground(center+new Vector3(dir.x,0,dir.y),out state.impact) || !Remote(state.impact))
                { state.eventTimer=10; return; }
                bool storm = Random.value<stormChance;
                state.stormDischarged=false;
                state.weather=storm ? Weather.Storm : Weather.Meteor;
                state.eventTimer=state.eventDuration=Mathf.Max(1,storm?stormSeconds:descent);
                Emit(storm?Cue.Storm:Cue.Meteor,state.impact);
            }
            state.eventTimer=Mathf.Max(0,state.eventTimer-dt);
            float t=1-state.eventTimer/state.eventDuration;
            bool windy=state.weather==Weather.Storm;
            if (windy)
            {
                if (sand && !sand.isPlaying) sand.Play();
                stormIntensity?.Invoke(StormStrength);
                if (!state.stormDischarged && state.eventDuration-state.eventTimer>=stormRise)
                {
                    state.stormDischarged=true;
                    foreach (var d in state.fleet)
                    {
                        if (d.grounded) continue;
                        d.position=Landing(d);
                        d.grounded=true;
                    }
                }
            }
            else if (meteor)
            {
                meteor.gameObject.SetActive(true);
                meteor.position=state.impact + new Vector3(-140,190,20)*(1-t*t);
            }
            if (state.eventTimer>0) return;
            if (sand && windy) sand.Stop();
            if (meteor) meteor.gameObject.SetActive(false);
            if (windy) Emit(Cue.Clear,state.impact);
            if (Ground(state.impact,out var landing) && Remote(landing))
            {
                if (!windy)
                {
                    if (dust) { dust.transform.position=landing; dust.Play(); }
                    Emit(Cue.Impact,landing);
                }
                Seed(landing,windy?Kind.Mixed:Kind.Rich,ItemType.Metal,windy?6:10,14);
            }
            state.weather=Weather.Quiet;
            state.eventTimer=Random.Range(interval.x,interval.y);
        }

        private void Update()
        {
            if (!player && Gameplay.Characters.Player.PlayerController.Instance)
                player = Gameplay.Characters.Player.PlayerController.Instance.GetComponent<CharacterController>();
            float dt=Time.deltaTime;
            if (dt<=0 || !player || !depot) return;
            Bindings();
            Recall(dt);
            Events(dt);
            elapsed+=dt;
            if (elapsed<.1f) return;
            int reserved=0;
            foreach (var kv in views)
                if (kv.Value && kv.Value.IsBeingBroken) { reserved=kv.Key; break; }
            state.TickFleet(elapsed,player.transform.position,depot.position+Vector3.up*2,recovery,emit,reserved,CreditOre,miningWeights);
            Sync(elapsed);
            elapsed=0;
        }

        private void Sync(float dt)
        {
            foreach (var d in state.fleet)
            {
                if (drones.TryGetValue(d.id,out var model) && model) continue;
                foreach (var entry in droneModels)
                    if (entry.role==d.role && entry.prefab)
                    {
                        model=Instantiate(entry.prefab,d.position,Quaternion.identity,transform);
                        drones[d.id]=model;
                        if(d.role==Role.Miner && model.TryGetComponent(out LineRenderer beam))
                        {
                            lenses[d.id]=model.Find("Mining Lens");
                            miningBeams[d.id]=beam;
                        }
                        break;
                    }
            }
            var cam = Camera.main;
            hasCamera = cam != null;
            if (hasCamera) GeometryUtility.CalculateFrustumPlanes(cam,frustum);
            foreach (var s in state.sites)
            {
                views.TryGetValue(s.id,out var view);
                if (s.remaining==0 && regenerate && (s.recovery-=dt)<=0 && Remote(s.point))
                {
                    if (!Offscreen(s)) continue;
                    if (s.kind==Kind.Vein)
                    {
                        if (s.stage!=0 || !VeinReady(s.group)) continue;
                        foreach (var other in state.sites)
                            if (other.group==s.group) {other.remaining=other.initial=Expedition.Yield(other.type,Random.value);other.hidden=other.stage>0;}
                    }
                    else s.remaining=s.initial=Expedition.Yield(s.type,Random.value);
                }
                if (!s.Available)
                {
                    if (view) Destroy(view.gameObject);
                    views.Remove(s.id);
                    continue;
                }
                if (view) continue;
                foreach (var entry in resources)
                {
                    if (entry.type!=s.type || !entry.prefab || !entry.prefab.data || entry.prefab.data.type!=s.type) continue;
                    var obj=Instantiate(entry.prefab,s.point,Quaternion.AngleAxis(s.id*137.5f,Vector3.up)*entry.prefab.transform.rotation,transform);
                    obj.transform.localScale*=1+(s.id%7)*.035f+(s.kind == Kind.Rich ? .3f : 0);
                    obj.BindSite(this,s.id);
                    views[s.id]=obj;
                    break;
                }
            }
        }

        private bool Offscreen(Site s) => hasCamera && Remote(s.point) &&
            !GeometryUtility.TestPlanesAABB(frustum,new Bounds(s.point,Vector3.one*6));

        private bool VeinReady(int group)
        {
            foreach (var s in state.sites)
                if (s.group==group && (s.remaining>0 || s.recovery>0 || !Offscreen(s))) return false;
            return true;
        }

        public int Collect(int id)
        {
            views.Remove(id);
            return Mathf.Min(3,state.Extract(state.Find(id),int.MaxValue,recovery));
        }

        private void LateUpdate()
        {
            foreach (var d in state.fleet)
            {
                if (!drones.TryGetValue(d.id,out var view) || !view) continue;
                miningBeams.TryGetValue(d.id,out var beam);
                if (d.grounded)
                {
                    if (beam) beam.enabled=false;
                    view.position=Vector3.MoveTowards(view.position,d.position,Time.deltaTime*6);
                    continue;
                }

                Vector3 target = d.position + new Vector3(Mathf.Sin(d.id*9f)*.65f,.2f*Mathf.Sin(Time.time*3+d.id),Mathf.Cos(d.id*9f)*.65f);
                var terrainData=Terrain.activeTerrain;
                if (terrainData) target.y=Mathf.Max(target.y,terrainData.SampleHeight(target)+terrainData.transform.position.y+1.4f);
                Collider ore=null;
                if (beam && d.task==Task.Mining && views.TryGetValue(d.target,out var resource) && resource)
                    ore=resource.GetComponent<Collider>();
                if (ore) target.y=Mathf.Max(target.y,ore.bounds.max.y+.85f);
                Vector3 direction=Vector3.ProjectOnPlane((ore ? ore.bounds.center : target)-view.position,Vector3.up);
                if (direction.sqrMagnitude>.0025f)
                    view.rotation=Quaternion.RotateTowards(view.rotation,Quaternion.LookRotation(direction),Time.deltaTime*280);
                view.position=Vector3.MoveTowards(view.position,target,Time.deltaTime*(1+state.TravelSpeed(d,depot.position+Vector3.up*2)));
                if (!beam) continue;
                var lens=lenses[d.id];
                beam.enabled=ore && ore.enabled && lens && lens.position.y>ore.bounds.center.y;
                if (!beam.enabled) continue;
                Vector3 start=lens.position, end=ore.bounds.center;
                if (ore.Raycast(new Ray(start,end-start),out var hit,Vector3.Distance(start,end)+ore.bounds.extents.magnitude))
                    end=hit.point;
                beam.SetPosition(0,start);
                beam.SetPosition(1,end);
            }
        }
    }
}
