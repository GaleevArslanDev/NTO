using System;
using System.Collections.Generic;
using Core;
using UnityEngine;

namespace NTO.Frontier
{
    public enum Cue { Drill, Critical, Perfect, Warning, Overheat, Ready, Charge, Cancel, Depart,
        Arrive, Deposit, Meteor, Impact, Storm, Clear, Mining, Load, Unload, Enemy, Attack, Hurt, Defeat }
    public enum Role { Miner, Hauler }
    public enum Task { Searching, Mining, Waiting, Loading, Returning, Paused }
    public enum Kind { Ordinary, Rich, Vein, Mixed }
    public enum Weather { Quiet, Meteor, Storm }

    [Serializable]
    public sealed class MiningWeights
    {
        [Range(1,100)] public int wood=40, stone=30, iron=15, gold=10, diamond=5;

        public int Weight(ItemType type)
        {
            switch(type)
            {
                case ItemType.Wood: return wood;
                case ItemType.Stone: return stone;
                case ItemType.Metal: return iron;
                case ItemType.CrystalBlue: return gold;
                default: return diamond;
            }
        }
    }

    [Serializable]
    public class Upgrades
    {
        [Range(0,5)] public int recall, cooling, capacity, efficiency, precision, focus, bonus, range, mining, flight, miners, couriers, cargo;
    }

    [Serializable]
    public class Thermal
    {
        public float heat, delay, lockLeft;
        public bool Locked => lockLeft > 0;
        public void Step(float dt, float work, bool critical, Upgrades rank,
            float lockSeconds, float coolingDelay, float coolingSeconds)
        {
            float level = Mathf.Clamp01(rank.cooling / 3f);
            if (Locked)
            {
                heat *= Mathf.Max(0, 1 - dt / lockLeft);
                lockLeft = Mathf.Max(0, lockLeft - dt);
                return;
            }
            if (work > 0)
            {
                delay = coolingDelay;
                float gain = critical ? 1f - .1f * rank.precision : 1f;
                heat += work * gain / ((1 + rank.capacity * .2f) * (1 + rank.efficiency * .12f));
                if (heat >= .99999f)
                {
                    heat = 1;
                    delay = 0;
                    lockLeft = Mathf.Lerp(lockSeconds, 4f, level);
                }
                return;
            }
            float available = Mathf.Max(0, dt - delay);
            delay = Mathf.Max(0, delay - dt);
            heat = Mathf.Max(0, heat - available / Mathf.Lerp(coolingSeconds, 10f, level));
        }
    }

    [Serializable]
    public class Stock
    {
        public int[] counts = new int[Enum.GetValues(typeof(ItemType)).Length];
        public int Total { get { int t = 0; foreach (int n in counts) t += n; return t; } }
        public bool Valid()
        {
            if (counts == null || counts.Length != Enum.GetValues(typeof(ItemType)).Length) return false;
            foreach (int n in counts) if (n < 0) return false;
            return true;
        }
        public bool Spend(ItemType type, int amount)
        {
            if (amount <= 0 || counts[(int)type] < amount) return false;
            counts[(int)type] -= amount;
            return true;
        }
        public int Transfer(Stock to, int room)
        {
            if (to == null || to == this) return 0;
            int sent = 0;
            for (int i = 0; i < counts.Length && sent < room; i++)
            {
                int n = Math.Min(Math.Min(room - sent, counts[i]), int.MaxValue - to.counts[i]);
                counts[i] -= n;
                to.counts[i] += n;
                sent += n;
            }
            return sent;
        }
    }

    [Serializable]
    public class Site
    {
        public int id, group, stage, remaining, initial;
        public Kind kind;
        public Vector3 point;
        public ItemType type;
        public float recovery;
        public bool hidden;
        public bool Available => !hidden && remaining > 0;
    }

    [Serializable]
    public class Drone
    {
        public Role role;
        public Task task;
        public int id, group, target;
        // Already paid units still occupy freight capacity until unloading.
        public int credited;
        public int Load => hold.Total + credited;
        public bool grounded;
        public bool paused, recall, filter, selfDeliver;
        public ItemType priority;
        public Vector3 position, center;
        public float radius = 30, work;
        public Stock hold = new Stock();
    }

    [Serializable]
    public class Expedition
    {
        public bool seeded;
        public int pendingUnits;
        public ItemType pendingType;
        public int version = 1, nextId = 1;
        public Upgrades levels = new Upgrades();
        public Thermal tool = new Thermal();
        public Stock warehouse = new Stock();
        public List<Site> sites = new List<Site>();
        public List<Drone> fleet = new List<Drone>();
        public float recallCooldown, eventTimer = 180, eventDuration;
        public bool hasReturn, hasBeacon;
        public Vector3 previous, beacon, impact;
        public Weather weather;
        public bool stormDischarged;

        public static int Yield(ItemType type, float roll)
        {
            // Cumulative probabilities for one and two units.
            switch (type)
            {
                case ItemType.Wood: return roll < .35f ? 1 : roll < .75f ? 2 : 3;
                case ItemType.Stone: return roll < .45f ? 1 : roll < .80f ? 2 : 3;
                case ItemType.Metal: return roll < .60f ? 1 : roll < .90f ? 2 : 3;
                case ItemType.CrystalBlue: return roll < .75f ? 1 : roll < .95f ? 2 : 3;
                default: return roll < .85f ? 1 : roll < .98f ? 2 : 3;
            }
        }
        public string miningId;
        public float progress;
        public int streak;
        public bool missed;

        public float MiningFactor(bool accurate, float first, float second, float third)
        {
            if (!accurate) return 1;
            return (streak <= 1 ? first : streak == 2 ? second : third) + .15f * levels.focus;
        }

        public bool Valid()
        {
            if (version != 1 || sites == null || fleet == null || tool == null || levels == null ||
                warehouse == null || nextId < 1 || !warehouse.Valid() || !(tool.heat >= 0 && tool.heat <= 1) ||
                !(progress >= 0 && progress <= 1) || (weather != Weather.Quiet && !(eventDuration > 0))) return false;
            var ids = new HashSet<int>();
            foreach (var s in sites)
                if (s == null || s.id <= 0 || !ids.Add(s.id) || s.id >= nextId || s.remaining < 0 ||
                    s.remaining > s.initial || !Enum.IsDefined(typeof(ItemType),s.type)) return false;
            foreach (var d in fleet)
                if (d == null || d.id <= 0 || !ids.Add(d.id) || d.id >= nextId || d.hold == null ||
                    d.credited < 0 || d.credited > 40 || !d.hold.Valid() || !Enum.IsDefined(typeof(Role),d.role)) return false;
            return true;
        }

        public Site Find(int id)
        {
            foreach (var s in sites) if (s.id == id) return s;
            return null;
        }

        public int Extract(Site site, int requested, float respawn)
        {
            if (site == null || !site.Available || requested <= 0) return 0;
            int n = Math.Min(requested, site.remaining);
            site.remaining -= n;
            if (site.remaining != 0) return n;
            site.recovery = respawn;
            if (site.kind == Kind.Vein)
                foreach (var next in sites)
                    if (next.group == site.group && next.stage == site.stage + 1) next.hidden = false;
            return n;
        }

        public Drone Create(Role role, Vector3 depot)
        {
            var d = new Drone { id = nextId++, role = role, position = depot, center = depot };
            fleet.Add(d);
            return d;
        }

        public bool Assign(int id, Vector3 center, float radius, int group = 0, ItemType? preferred = null)
        {
            if (radius <= 0 || float.IsNaN(radius) || float.IsInfinity(radius)) return false;
            foreach (var d in fleet)
            {
                if (d.id != id) continue;
                d.center = center;
                d.radius = radius;
                d.group = group;
                d.target = 0;
                d.filter = preferred.HasValue;
                d.priority = preferred.GetValueOrDefault();
                d.recall = d.paused = false;
                d.task = Task.Searching;
                return true;
            }
            return false;
        }

        public bool Command(int id, bool pause, bool returnHome)
        {
            foreach (var d in fleet)
            {
                if (d.id != id) continue;
                d.paused = pause && !returnHome;
                d.recall = returnHome;
                return true;
            }
            return false;
        }

        [NonSerialized] private Site[] candidates;
        [NonSerialized] private System.Random routing;
        private static readonly MiningWeights defaults = new MiningWeights();

        public float TravelSpeed(Drone drone, Vector3 depot)
        {
            float speed = drone.role == Role.Hauler ? 6 + levels.flight * 3 : 6;
            return (drone.position-depot).sqrMagnitude > 90*90 ? speed*(1+.2f*levels.range) : speed;
        }

        // Choose a resource once per route. More deposits of one type must not increase its weight.
        private Site ChooseSite(Drone drone, int reserved, MiningWeights weights)
        {
            var current = Find(drone.target);
            if (current != null && current.Available && current.id != reserved &&
                (drone.group == 0 || current.group == drone.group)) return current;

            candidates ??= new Site[Enum.GetValues(typeof(ItemType)).Length];
            Array.Clear(candidates,0,candidates.Length);
            Site busy = null;
            foreach (var site in sites)
            {
                if (!site.Available || site.id == reserved || (drone.group != 0 && site.group != drone.group)) continue;
                bool taken = false;
                foreach (var other in fleet)
                    if (other != drone && other.role == Role.Miner && other.target == site.id &&
                        !other.paused && !other.grounded && !other.recall &&
                        (other.task == Task.Searching || other.task == Task.Mining))
                    { taken = true; break; }
                float distance = (drone.position-site.point).sqrMagnitude;
                if (taken)
                {
                    if (busy == null || distance < (drone.position-busy.point).sqrMagnitude) busy=site;
                    continue;
                }
                int index=(int)site.type;
                var nearest=candidates[index];
                if (nearest==null || distance < (drone.position-nearest.point).sqrMagnitude) candidates[index]=site;
            }

            int total=0;
            foreach (var site in candidates)
            {
                if (site==null) continue;
                if (drone.filter && drone.priority==site.type) return site;
                total+=Math.Max(1,weights.Weight(site.type));
            }
            if (total==0) return busy;
            routing ??= new System.Random();
            int roll=routing.Next(total);
            foreach (var site in candidates)
                if (site!=null && (roll-=Math.Max(1,weights.Weight(site.type)))<0) return site;
            return null;
        }

        public void TickFleet(float dt, Vector3 player, Vector3 depot, float recovery,
            Action<Cue,Vector3> signal, int playerSite = 0, Func<ItemType,bool> credit = null, MiningWeights weights = null)
        {
            if (dt <= 0) return;
            foreach (var d in fleet)
            {
                if (d.grounded) continue;
                if (d.paused) { d.task = Task.Paused; continue; }
                int room = (d.role == Role.Hauler ? 20 : 6) + levels.cargo * 4 - d.Load;
                float step = dt * TravelSpeed(d,depot);
                if (d.recall || ((d.role == Role.Hauler || d.selfDeliver) && room <= 0) || d.task == Task.Returning)
                {
                    d.task = Task.Returning;
                    if (!Fly(d, depot, step)) continue;
                    int unloaded = d.hold.Transfer(warehouse, int.MaxValue) + d.credited;
                    d.credited = 0;
                    if (unloaded > 0) signal?.Invoke(Cue.Unload, depot);
                    d.paused = d.recall;
                    d.recall = false;
                    d.task = d.paused ? Task.Paused : Task.Searching;
                    continue;
                }
                float best = float.MaxValue;
                if (d.role == Role.Hauler)
                {
                    Drone source = null;
                    foreach (var m in fleet)
                    {
                        if (m.role != Role.Miner || m.grounded || m.Load == 0 || m.recall || (d.group != 0 && m.group != d.group)) continue;
                        float dist = (m.position - d.position).sqrMagnitude;
                        if (dist < best) { best = dist; source = m; }
                    }
                    if (source == null)
                    {
                        d.task = d.Load > 0 ? Task.Returning : Task.Waiting;
                        continue;
                    }
                    d.task = Task.Loading;
                    if (Fly(d, source.position, step))
                    {
                        int sent = source.hold.Transfer(d.hold, room);
                        int prepaid = Math.Min(source.credited, room - sent);
                        source.credited -= prepaid;
                        d.credited += prepaid;
                        if (sent + prepaid == 0) continue;
                        signal?.Invoke(Cue.Load, d.position);
                        d.task = Task.Returning;
                    }
                    continue;
                }
                if (room <= 0) { d.task = Task.Waiting; continue; }
                Site selected = ChooseSite(d,playerSite,weights ?? defaults);
                if (selected == null)
                {
                    d.target = 0;
                    d.task = d.selfDeliver && d.Load > 0 ? Task.Returning : Task.Waiting;
                    continue;
                }
                if (d.target != selected.id) { d.work = 0; d.target = selected.id; }
                d.task = Task.Searching;
                if (!Fly(d, selected.point + Vector3.up * 2, step)) continue;
                d.task = Task.Mining;
                d.work += dt * (1 + .4f * levels.mining);
                if (d.work < 2) continue;
                d.work -= 2;
                if (Extract(selected, 1, recovery) == 0) continue;
                d.credited++;
                if (credit == null || !credit(selected.type))
                {
                    d.credited--;
                    d.hold.counts[(int)selected.type]++;
                }
                signal?.Invoke(Cue.Mining, d.position);
            }
        }

        private static bool Fly(Drone d, Vector3 goal, float step)
        {
            d.position = Vector3.MoveTowards(d.position, goal, step);
            return (goal - d.position).sqrMagnitude < .01f;
        }
    }
}
