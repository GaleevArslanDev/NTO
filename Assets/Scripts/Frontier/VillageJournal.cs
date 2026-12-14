using System;
using System.Collections.Generic;
using Core;
using Data.Game;
using Gameplay.Characters.NPC;
using Gameplay.Characters.Player;
using Gameplay.Dialogue;
using Gameplay.Items;
using Gameplay.Systems;
using UnityEngine;

namespace NTO.Frontier
{
    [Serializable]
    public sealed class Bond
    {
        public int npc, sympathy, trust, respect, mood;

        public void Add(int warmth, int reliability, int esteem, int feeling)
        {
            sympathy = Mathf.Clamp(sympathy + warmth, -100, 100);
            trust = Mathf.Clamp(trust + reliability, -100, 100);
            respect = Mathf.Clamp(respect + esteem, -100, 100);
            mood = Mathf.Clamp(mood + feeling, -100, 100);
        }
    }

    [Serializable]
    public sealed class Promise
    {
        public int npc, amount;
        public ItemType resource;
        public float seconds;
        public string source;
    }

    [Serializable]
    public sealed class VillageJournal
    {
        public List<Bond> bonds = new List<Bond>();
        public List<Promise> promises = new List<Promise>();
        public List<string> answered = new List<string>();
        public bool collapsed;
        public int delivered, expired;
        [NonSerialized] public string notice;
        [NonSerialized] public float noticeTime;
        public static VillageJournal Current => QuestSystem.Instance ? QuestSystem.Instance.journal : null;
        public static bool Russian => !LocalizationManager.LocalizationManager.Instance ||
            LocalizationManager.LocalizationManager.Instance.GetCurrentLanguage().StartsWith("ru");
        public static string Text(string key) => LocalizationManager.LocalizationManager.Instance
            ? LocalizationManager.LocalizationManager.Instance.GetString(key) : key;

        public Bond For(int id)
        {
            var bond = bonds.Find(b => b.npc == id);
            if (bond == null)
            {
                bond = new Bond { npc = id };
                bonds.Add(bond);
            }
            return bond;
        }

        public static bool Available(DialogueOption option)
        {
            return string.IsNullOrEmpty(option.requiredTech) ||
                (PlayerProgression.Instance && PlayerProgression.Instance.IsTechUnlocked(option.requiredTech));
        }

        public bool Choose(string tree, int speaker, DialogueOption option)
        {
            if (answered.Contains(tree) || !Available(option)) return false;
            answered.Add(tree);
            if (option.promiseAmount > 0)
            {
                promises.Add(new Promise { source = tree, npc = speaker, resource = option.promiseResource,
                    amount = option.promiseAmount, seconds = Mathf.Max(1,option.promiseSeconds) });
                collapsed = false;
            }
            foreach (var effect in option.effects)
            {
                For(effect.npc).Add(effect.sympathy, effect.trust, effect.respect, effect.mood);
                Change(effect.npc, effect.overall);
            }
            return true;
        }

        public static void Change(int id, int amount)
        {
            var player = PlayerData.Instance;
            if (!player || amount == 0) return;
            player.ModifyRelationship(id,amount);
            var manager = RelationshipManager.Instance;
            if (manager && manager.GetNpcData(id) != null)
                manager.ModifyRelationship(id,player.playerID,amount);
        }

        public void Tick(float dt)
        {
            noticeTime = Mathf.Max(0, noticeTime-dt);
            for (int i=promises.Count-1;i>=0;i--)
            {
                var job = promises[i];
                job.seconds -= dt;
                if (job.seconds <= 0) Finish(job,false);
            }
        }

        public bool CanDeliver(Promise job, int stock) =>
            job != null && promises.Contains(job) && job.seconds > 0 && stock >= job.amount;

        public bool Deliver(Promise job, Inventory bag)
        {
            if (!bag || job == null || !CanDeliver(job,bag.GetItemCount(job.resource))) return false;
            Finish(job,true);
            bag.RemoveItem(job.resource,job.amount);
            return true;
        }

        private void Finish(Promise job, bool success)
        {
            promises.Remove(job);
            if (success) delivered++; else expired++;
            For(job.npc).Add(success?3:-1,success?9:-7,success?4:-2,success?6:-4);
            Change(job.npc,success?8:-5);
            notice = Text("v_name_"+job.npc)+"   "+Text(success?"v_done":"v_late");
            noticeTime = 4;
        }
    }
}
