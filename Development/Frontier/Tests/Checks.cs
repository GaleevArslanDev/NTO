using System;
using Core;
using UnityEngine;
using NTO.Frontier;

class Checks
{
    static void Check(bool ok,string name)
    {
        if (!ok) throw new Exception(name);
        Console.WriteLine("OK "+name);
    }

    static void VillageChecks()
    {
        var journal = new VillageJournal();
        var offer = new Gameplay.Dialogue.DialogueOption {
            promiseAmount=6, promiseResource=ItemType.Wood, promiseSeconds=600,
            effects=new[] {
                new Gameplay.Dialogue.SocialEffect {npc=1,sympathy=4,trust=2,respect=3,mood=1},
                new Gameplay.Dialogue.SocialEffect {npc=2,trust=-3}
            }
        };
        Check(journal.Choose("GorkDialogue1",1,offer),"first dialogue");
        Check(!journal.Choose("GorkDialogue1",1,offer) && journal.promises.Count==1,"one commitment per question");
        Check(journal.For(1).sympathy==4 && journal.For(2).trust==-3,"different reactions");
        Check(journal.promises[0].resource==ItemType.Wood && journal.promises[0].amount==6,"promised resources");
        journal.Tick(0);
        journal.Tick(20);
        Check(journal.promises[0].seconds==580,"promise clock");
        var save = new Data.Game.QuestSaveData { journal=journal };
        Check(save.journal.For(1).respect==3 && save.journal.answered.Count==1,"journal snapshot fields");
        var job=journal.promises[0];
        Check(!journal.CanDeliver(job,5) && journal.CanDeliver(job,6),"promise stock");
        journal.Tick(580);
        Check(journal.expired==1 && journal.delivered==0 && !journal.CanDeliver(job,6),"promise expiry");
        journal.Tick(20);
        Check(journal.expired==1 && journal.For(1).trust==-5,"single timeout penalty");
        offer.requiredTech="front_miners_1";
        Check(!journal.Choose("GorkDialogue2",1,offer) && journal.answered.Count==1,"locked option");
        journal.For(1).Add(120,-150,0,0);
        Check(journal.For(1).sympathy==100 && journal.For(1).trust==-100,"relationship bounds");
    }

    static void SaveFileChecks()
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static |
            System.Reflection.BindingFlags.NonPublic;
        var manager = typeof(Gameplay.Systems.SaveManager);
        var write = manager.GetMethod("WriteAtomically", flags);
        var hash = manager.GetMethod("HashJson", flags);
        var verify = manager.GetMethod("ChecksumFromFile", flags);
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "NTO-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            foreach (var preview in new[]{"","dGVzdA=="})
            {
                string json = "{\"saveName\":\"manual_Тихий кратер_20261214_120000\",\"screenshotData\":\"" +
                    preview + "\",\"checksum\":\"\"}";
                var digest = (string)hash.Invoke(null,new object[]{json});
                string pretty = json.Replace("\"checksum\":\"\"", "\n  \"checksum\": \"" + digest + "\"");
                write.Invoke(null,new object[]{path,pretty});
                string read = System.IO.File.ReadAllText(path);
                Check(read == pretty && digest == (string)verify.Invoke(null,new object[]{read,digest}),
                    preview.Length==0 ? "manual save without preview" : "manual save with preview");
            }
        }
        finally { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
    }

    static void StormChecks()
    {
        float previous=2;
        foreach(var type in new[]{ItemType.Wood,ItemType.Stone,ItemType.Metal,ItemType.CrystalBlue,ItemType.CrystalRed})
        {
            int[] bins=new int[4];
            for(int i=0;i<1000;i++) bins[Expedition.Yield(type,(i+.5f)/1000f)]++;
            Check(bins[0]==0 && bins[1]>0 && bins[2]>0 && bins[3]>0 && bins[3]<previous*1000,"weighted yield "+type);
            previous=bins[3]/1000f;
        }
        var sim=new Expedition();
        var zero=Vector3.zero;
        var miner=sim.Create(Role.Miner,zero);
        var courier=sim.Create(Role.Hauler,zero);
        sim.sites.Add(new Site {id=sim.nextId++,remaining=3,initial=3,type=ItemType.Wood});
        miner.grounded=courier.grounded=true;
        int paid=0;
        Action tick=()=>sim.TickFleet(.1f,zero,zero,60,null,0,t=>{if(paid>=2)return false; paid++;return true;});
        for(int i=0;i<100;i++)tick();
        Check(paid==0 && sim.sites[0].remaining==3,"grounded drones stop");
        miner.grounded=false;
        for(int i=0;i<150;i++)tick();
        Check(paid==2 && miner.Load==3 && courier.Load==0 && sim.Valid(),"instant credit and overflow");
        courier.grounded=false;
        for(int i=0;i<150;i++)tick();
        Check(sim.warehouse.Total==1 && miner.Load+courier.Load==0 && paid==2,"no duplicate drone payment");
    }

    static void RouteChecks()
    {
        var zero=Vector3.zero;
        var sim=new Expedition();
        var miner=sim.Create(Role.Miner,zero);
        var courier=sim.Create(Role.Hauler,zero);
        miner.radius=courier.radius=90;
        sim.sites.Add(new Site {id=sim.nextId++,type=ItemType.Wood,initial=2,remaining=2,point=new Vector3(450,0,0)});
        for(int i=0;i<3200;i++) sim.TickFleet(.1f,zero,zero,60,null);
        Check(sim.warehouse.Total==2,"route beyond old radius and delivery");
        sim.levels.range=3;
        miner.position=new Vector3(120,0,0);
        Check(Math.Abs(sim.TravelSpeed(miner,zero)-9.6f)<.001f,"long flight upgrade");
        var types=new[]{ItemType.Wood,ItemType.Stone,ItemType.Metal,ItemType.CrystalBlue,ItemType.CrystalRed};
        var expected=new[]{40,30,15,10,5};
        foreach(var type in types)
            sim.sites.Add(new Site {id=sim.nextId++,type=type,initial=1,remaining=1,point=new Vector3(230,0,0)});
        for(int i=0;i<20;i++) sim.sites.Add(new Site {id=sim.nextId++,type=ItemType.CrystalRed,initial=1,remaining=1,point=new Vector3(2,0,0)});
        var counts=new int[5];
        for(int i=0;i<50000;i++)
        {
            miner.target=0;
            miner.position=zero;
            sim.TickFleet(.1f,zero,zero,60,null);
            int chosen=miner.target;
            counts[Array.IndexOf(types,sim.Find(chosen).type)]++;
            sim.TickFleet(.1f,zero,zero,60,null);
            if(miner.target!=chosen) throw new Exception("changed route mid-flight");
        }
        Console.WriteLine("Route results "+string.Join(",",counts));
        for(int i=0;i<5;i++) Check(Math.Abs(counts[i]/500f-expected[i])<1.5f,"route weight "+types[i]);
        foreach(var site in sim.sites) site.hidden=site.type!=ItemType.Stone;
        sim.TickFleet(.1f,zero,zero,60,null);
        Check(sim.Find(miner.target).type==ItemType.Stone,"route fallback");
    }

    static void Main()
    {
        RouteChecks();
        StormChecks();
        SaveFileChecks();
        VillageChecks();
        foreach (int fps in new[]{30,60,144})
        {
            var heat=new Thermal();
            var rank=new Upgrades();
            var costs=new HeatCosts();
            foreach(var pair in new[]{(ItemType.Wood,.15f),(ItemType.Stone,.2f),(ItemType.Metal,.35f),
                (ItemType.CrystalBlue,.55f),(ItemType.CrystalRed,.8f)})
            {
                heat=new Thermal();
                for(int i=0;i<fps*5;i++) heat.Step(1f/fps,costs.For(pair.Item1)/(fps*5),i%2==0,rank,14,.5f,32);
                Check(Math.Abs(heat.heat-pair.Item2)<.0001f,pair.Item1+" "+fps);
            }
            heat.Step(0,costs.pulse,false,rank,14,.5f,32);
            heat.Step(0,costs.pulse,false,rank,14,.5f,32);
            Check(heat.Locked && heat.lockLeft==14,"shared lock "+fps);
            for(int i=0;i<fps*14+1;i++) heat.Step(1f/fps,0,false,rank,14,.5f,32);
            Check(!heat.Locked && heat.heat<.01f,"reset "+fps);
            foreach(int level in new[]{0,3})
            {
                rank.cooling=level;
                heat.Step(0,.5f,false,rank,14,.5f,32);
                heat.Step(.5f+(level==0?8:2.5f),0,false,rank,14,.5f,32);
                Check(Math.Abs(heat.heat-.25f)<.001f,"cooling "+level);
                heat.Step(0,.8f,false,rank,14,.5f,32);
                Check(heat.lockLeft==(level==0?14:4),"lock duration "+level);
                heat=new Thermal();
            }
        }
        for(int level=0;level<=3;level++)
        {
            var sim=new Expedition();
            sim.levels.flight=level;
            sim.levels.mining=level;
            var drill=sim.Create(Role.Miner,new Vector3(0,2,0));
            var truck=sim.Create(Role.Hauler,new Vector3(50,2,0));
            truck.radius=100;
            drill.hold.counts[0]=1;
            sim.sites.Add(new Site {id=sim.nextId++,remaining=10,initial=10});
            sim.TickFleet(.1f,Vector3.zero,Vector3.zero,60,null);
            Check(Mathf.Abs(drill.work-.1f*(1+.4f*level))<.001f,"mining level "+level);
            Check(Mathf.Abs(truck.position.x-(50-.1f*(6+level*3)))<.001f,"delivery level "+level);
        }
        var state=new Expedition();
        var zero=Vector3.zero;
        var a=new Site { id=state.nextId++,group=1,kind=Kind.Vein,initial=12,remaining=12,type=ItemType.Metal };
        var b=new Site { id=state.nextId++,group=1,kind=Kind.Vein,stage=1,hidden=true,initial=5,remaining=5,type=ItemType.Metal };
        state.sites.Add(a);state.sites.Add(b);
        var miner=state.Create(Role.Miner,zero);
        state.Create(Role.Miner,zero);
        state.Create(Role.Hauler,zero);
        state.Create(Role.Hauler,zero);
        for(int i=0;i<300;i++) state.TickFleet(.1f,zero,zero,60,null,a.id);
        Check(a.remaining==12 && !b.Available,"reserved and hidden");
        for(int i=0;i<3000;i++)
        {
            state.TickFleet(.1f,zero,zero,60,null);
            int total=a.remaining+b.remaining+state.warehouse.Total;
            foreach(var d in state.fleet) total+=d.hold.Total;
            if(total!=17) throw new Exception("cargo duplication or loss");
        }
        Check(state.warehouse.Total==17 && !b.hidden,"vein and simultaneous delivery");
        Check(!state.warehouse.Spend(ItemType.Metal,18) && state.warehouse.Spend(ItemType.Metal,17),"stock");
        Check(state.Extract(a,1,1)==0,"no double collection");
        Check(state.Valid(),"valid snapshot state");
        b.id=a.id;
        Check(!state.Valid(),"reject duplicate IDs");
        b.id=2;
        state.streak=3;
        Check(state.MiningFactor(true,2,2.5f,3)==3 && state.MiningFactor(false,2,2.5f,3)==1,"critical requires tracking");
        Check(state.Assign(miner.id,zero,8,1,ItemType.Metal) && miner.filter,"assignment");
        Check(state.Command(miner.id,false,true),"return command");
        for(int i=0;i<100;i++) state.TickFleet(.1f,zero,zero,60,null);
        Check(miner.paused,"recall");
    }
}
