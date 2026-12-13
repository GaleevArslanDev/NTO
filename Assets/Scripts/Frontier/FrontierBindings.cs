using Core;
using Gameplay.Items;
using Gameplay.Systems;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace NTO.Frontier
{
    public sealed partial class FrontierWorld
    {
        public static FrontierWorld Instance { get; private set; }
        public Drill drill;
        public TMP_Text status;
        public Image recallBar;
        private readonly Collider[] overlap = new Collider[32];
        private bool applyFleet = true;
        private float hudTime;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public void LoadSession(string snapshot)
        {
            if (!Restore(snapshot)) Restore(JsonUtility.ToJson(new Expedition()));
            state.levels = new Upgrades();
            applyFleet = true;
        }

        public void Upgrade(string key,int rank)
        {
            var l = state.levels;
            switch (key)
            {
                case "miners": l.miners=Mathf.Max(l.miners,rank); break;
                case "couriers": l.couriers=Mathf.Max(l.couriers,rank); break;
                case "flight": l.flight=Mathf.Max(l.flight,rank); break;
                case "mining": l.mining=Mathf.Max(l.mining,rank); break;
                case "range": l.range=Mathf.Max(l.range,rank); break;
                case "cargo": l.cargo=Mathf.Max(l.cargo,rank); break;
                case "recall": l.recall=Mathf.Max(l.recall,rank); break;
                case "focus": l.focus=Mathf.Max(l.focus,rank); break;
                case "precision": l.precision=Mathf.Max(l.precision,rank); break;
                case "bonus": l.bonus=Mathf.Max(l.bonus,rank); break;
                case "capacity": l.capacity=Mathf.Max(l.capacity,rank); break;
                case "cooling": l.cooling=Mathf.Max(l.cooling,rank); break;
                case "efficiency": l.efficiency=Mathf.Max(l.efficiency,rank); break;
            }
            applyFleet=true;
        }

        private void Fleet(Role role, int count)
        {
            int number=0;
            foreach (var d in state.fleet) if (d.role==role) number++;
            while (number<count && number<3)
            {
                var spawn=depot.position+new Vector3(number*1.6f-1.6f,2,role==Role.Miner?2:-2);
                var drone=state.Create(role,spawn);
                drone.radius=90;
                drone.center=depot.position;
                number++;
            }
        }

        public Image flash;
        public GameObject hud;
        public ParticleSystem trail;
        private float flashTime;

        private void Start()
        {
            Signal+=Animate;
            Configure(sand,new Color(.89f,.52f,.31f,.42f),1.2f,60,8);
            Configure(warp,Color.cyan,.075f,0,2);
            Configure(drill.contact,new Color(.38f,1,1),.027f,35,.12f);
            Configure(trail,new Color(1,.28f,.06f),1.2f,55,1);
        }

        private static void Configure(ParticleSystem fx,Color tint,float size,int rate,float radius)
        {
            if(!fx) return;
            var main=fx.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startColor=tint;
            main.startSize=size;
            main.startSpeed=rate==60?8:1;
            main.startLifetime=rate==60?3:.48f;
            main.gravityModifier=0;
            main.maxParticles=240;
            var emission=fx.emission;
            emission.enabled=true;
            emission.rateOverTime=rate;
            if(rate>0) emission.burstCount=0;
            var shape=fx.shape;
            shape.enabled=true;
            shape.shapeType=ParticleSystemShapeType.Sphere;
            shape.radius=radius;
        }

        private void Animate(Cue cue,Vector3 position)
        {
            if(cue!=Cue.Arrive) return;
            flashTime=.32f;
            if(warp) { warp.transform.position=position; warp.Emit(55); }
        }

        private void Visuals()
        {
            var cam=Camera.main;
            if(cam && drill.miningSocket.parent!=cam.transform)
            {
                drill.miningSocket.SetParent(cam.transform,false);
                drill.pulseSocket.SetParent(cam.transform,false);
            }
            if(hud && hud.activeSelf!=(!menu && !story)) hud.SetActive(!menu && !story);
            if(sand) sand.transform.position=player.transform.position+Vector3.up*2;
            if(trail && meteor)
            {
                trail.transform.position=meteor.position;
                if(meteor.gameObject.activeSelf && !trail.isPlaying) trail.Play();
                if(!meteor.gameObject.activeSelf && trail.isPlaying) trail.Stop();
            }
            if(flash)
            {
                flashTime=Mathf.Max(0,flashTime-Time.deltaTime);
                flash.gameObject.SetActive(held>0 || flashTime>0);
                flash.color=new Color(.14f,.93f,.97f,flashTime+.1f*held);
            }
        }

        private void Bindings()
        {
            story=StoryManager.Instance && StoryManager.Instance.IsInStoryMode();
            menu=Cursor.lockState!=CursorLockMode.Locked;
            Visuals();
            if (!state.seeded && !story && Terrain.activeTerrain)
            {
                for (int i=0;i<5;i++)
                {
                    float angle=i*1.257f;
                    Seed(depot.position+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*36,
                        (Kind)(i%4),(ItemType)i,5,10);
                }
                state.seeded=state.sites.Count>0;
            }
            if (applyFleet)
            {
                Fleet(Role.Miner,state.levels.miners);
                Fleet(Role.Hauler,state.levels.couriers);
                foreach(var d in state.fleet) d.selfDeliver=d.role==Role.Miner && state.levels.couriers==0;
                applyFleet=false;
            }
            if (!menu && !story && Input.GetKeyDown(KeyCode.B) && PlaceBeacon()) Emit(Cue.Ready,state.beacon);
            destination = Input.GetKey(KeyCode.LeftShift) && state.levels.recall>=4 ? Destination.Return :
                Input.GetKey(KeyCode.LeftAlt) && state.levels.recall>=5 ? Destination.Beacon : Destination.Village;
            if (recallBar) recallBar.fillAmount=held/(state.levels.recall<=1?3:state.levels.recall==2?1.6f:.35f);
            if (Time.time<hudTime) return;
            hudTime=Time.time+.2f;
            var bag=Inventory.Instance;
            if (bag && !story && (player.transform.position-depot.position).sqrMagnitude<225)
            {
                for(int i=0;i<state.warehouse.counts.Length;i++)
                {
                    var type=(ItemType)i;
                    int n=Mathf.Min(state.warehouse.counts[i],bag.GetCapacity()-bag.GetItemCount(type));
                    if(n>0 && state.warehouse.Spend(type,n)) bag.AddItem(type,n);
                }
            }
            if (!status) return;
            var loc=LocalizationManager.LocalizationManager.Instance;
            bool ru=loc && loc.GetCurrentLanguage().StartsWith("ru");
            string text=string.Empty;
            if(state.levels.recall>0) text+="   R  "+(state.recallCooldown>0 ? Mathf.CeilToInt(state.recallCooldown).ToString() : ru?"БАЗА":"BASE");
            if(state.fleet.Count>0) text+=(text.Length>0?"\n":"")+(ru?"ДРОНЫ ":"DRONES ")+state.levels.miners+" / "+state.levels.couriers+
                (ru?"    СКЛАД ":"    DEPOT ")+state.warehouse.Total;
            status.text=text;
            status.transform.parent.gameObject.SetActive(text.Length>0);
        }
    }
}
