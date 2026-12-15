using System;
using System.Collections.Generic;
using System.Linq;
using Core;
using Data.Game;
using Gameplay.Items;
using UnityEngine;

namespace Gameplay.Systems
{
    public sealed class QuestSystem : MonoBehaviour
    {
        public static QuestSystem Instance;
        [NonSerialized] public NTO.Frontier.VillageJournal journal = new NTO.Frontier.VillageJournal();

        [Serializable]
        public class Quest
        {
            public string questId;
            public string tech;
            public int promisesRequired;
            [Tooltip("Ключ локализации для названия квеста")]
            public string titleLocalizationKey;
            [Tooltip("Ключ локализации для описания квеста")]
            public string descriptionLocalizationKey;
            public QuestType type;
            public List<ResourceCost> requirements;
            public List<ResourceCost> rewards;
            public bool isCompleted;
            public bool isActive;

            // Для квестов на убийство
            public string enemyType;
            public int requiredKills;
            public int currentKills;

            // Для квестов на сбор ресурсов (дополнительные поля)
            public Dictionary<string, int> requiredResources; // Тип ресурса -> количество
            public Dictionary<string, int> currentResources; // Текущий прогресс

            // Время создания/принятия квеста
            public string acceptedTime;
            public string completedTime;

            public Quest()
            {
                requirements = new List<ResourceCost>();
                rewards = new List<ResourceCost>();
                requiredResources = new Dictionary<string, int>();
                currentResources = new Dictionary<string, int>();
                currentKills = 0;
            }

            // Метод для проверки выполнения квеста
            public bool CheckCompletion()
            {
                switch (type)
                {
                    case QuestType.GatherResources:
                        return CheckResourceCompletion();
                    case QuestType.KillEnemies:
                        return currentKills >= requiredKills;
                    case QuestType.UpgradeBuilding:
                        // Логика для проверки улучшений зданий
                        return false;
                    case QuestType.UnlockTech:
                        return Gameplay.Characters.Player.PlayerProgression.Instance &&
                            Gameplay.Characters.Player.PlayerProgression.Instance.IsTechUnlocked(tech);
                    case QuestType.KeepPromise:
                        return Instance && Instance.journal.delivered >= promisesRequired;
                    default:
                        return false;
                }
            }

            private bool CheckResourceCompletion()
            {
                if (requirements == null || requirements.Count == 0) return false;

                var inventory = Inventory.Instance;
                if (inventory == null) return false;

                return requirements.All(req => inventory.GetItemCount(req.type) >= req.amount);
            }
            
            public string GetLocalizedTitle()
            {
                if (!string.IsNullOrEmpty(titleLocalizationKey) && LocalizationManager.LocalizationManager.Instance != null)
                {
                    return LocalizationManager.LocalizationManager.Instance.GetString(titleLocalizationKey);
                }

                return "Localization failed";
            }
    
            public string GetLocalizedDescription(params object[] args)
            {
                if (!string.IsNullOrEmpty(descriptionLocalizationKey) && LocalizationManager.LocalizationManager.Instance != null)
                {
                    if (args.Length == 0)
                    {
                        if (type == QuestType.KillEnemies) args = new object[] { requiredKills };
                        else if (requirements.Count > 0) args = new object[] { requirements[0].amount };
                    }
                    return LocalizationManager.LocalizationManager.Instance.GetString(descriptionLocalizationKey, args);
                }
                return "Localization failed";
            }
        }

        [Header("Quest Settings")] public int maxActiveQuests = 3;
        public float questRefreshTime = 300f; // 5 минут

        private List<Quest> _availableQuests = new();
        private List<Quest> _activeQuests = new();
        private List<Quest> _completedQuests = new();
        private float _questRefreshTimer;

        public event Action<Quest> OnQuestAccepted;
        public event Action<Quest> OnQuestCompleted;
        public event Action OnQuestsUpdated;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void Start()
        {
            GenerateInitialQuests();
            _questRefreshTimer = questRefreshTime;
        }

        public void Update()
        {
            // Авто-обновление квестов
            if (Time.timeScale > 0 && Cursor.lockState == CursorLockMode.Locked &&
                (!StoryManager.Instance || !StoryManager.Instance.IsInStoryMode()) &&
                (!Gameplay.Dialogue.DialogueManager.Instance || !Gameplay.Dialogue.DialogueManager.Instance.IsInDialogue))
                journal.Tick(Time.deltaTime);
            _questRefreshTimer -= Time.deltaTime;
            if (_questRefreshTimer <= 0)
            {
                RefreshQuests();
                _questRefreshTimer = questRefreshTime;
            }

            // Проверка выполнения квестов
            CheckQuestProgress();
        }

        private void GenerateInitialQuests()
        {
            // Очищаем существующие квесты
            _availableQuests.Clear();
            bool CanOffer(string id) => !_activeQuests.Any(q => q.questId == id)
                && !_completedQuests.Any(q => q.questId == id);

            if (CanOffer("gather_wood_1"))
            {
                _availableQuests.Add(new Quest
                {
                    questId = "gather_wood_1",
                    titleLocalizationKey = "quest_gather_wood_title",
                    descriptionLocalizationKey = "quest_gather_wood_desc",
                    type = QuestType.GatherResources,
                    requirements = new List<ResourceCost> { new ResourceCost { type = ItemType.Wood, amount = 20 } },
                    rewards = new List<ResourceCost> { new ResourceCost { type = ItemType.Metal, amount = 5 } },
                    isCompleted = false,
                    isActive = false
                });
            }

            if (CanOffer("kill_beetles_1"))
            {
                _availableQuests.Add(new Quest
                {
                    questId = "kill_beetles_1",
                    titleLocalizationKey = "quest_kill_beetles_title",
                    descriptionLocalizationKey = "quest_kill_beetles_desc",
                    type = QuestType.KillEnemies,
                    enemyType = nameof(Gameplay.Characters.Enemies.BeetleEnemy),
                    requiredKills = 3,
                    currentKills = 0,
                    rewards = new List<ResourceCost>
                    {
                        new ResourceCost { type = ItemType.CrystalRed, amount = 2 },
                        new ResourceCost { type = ItemType.Metal, amount = 10 }
                    },
                    isCompleted = false,
                    isActive = false
                });
            }
            OfferJobs();
        }

        private void OfferJobs()
        {
            void Offer(string id, string after, string tech, int promises, ItemType reward, int count)
            {
                if (_activeQuests.Any(q => q.questId == id) || _completedQuests.Any(q => q.questId == id) ||
                    _availableQuests.Any(q => q.questId == id) ||
                    (after != null && !_completedQuests.Any(q => q.questId == after))) return;
                _availableQuests.Add(new Quest {
                    questId=id, titleLocalizationKey=id+"_title", descriptionLocalizationKey=id+"_desc",
                    type=tech == null ? QuestType.KeepPromise : QuestType.UnlockTech,
                    tech=tech, promisesRequired=promises,
                    rewards=new List<ResourceCost> {new ResourceCost {type=reward, amount=count}}
                });
            }
            Offer("lip_word",null,null,1,ItemType.Stone,8);
            Offer("lip_neighbor","lip_word",null,3,ItemType.CrystalRed,3);
            Offer("lip_farm","gather_wood_1","passive_wood",0,ItemType.Metal,8);
            Offer("lip_miner","lip_farm","front_miners_1",0,ItemType.CrystalBlue,4);
            Offer("lip_courier","lip_miner","front_couriers_1",0,ItemType.CrystalRed,5);
            Offer("lip_cool","kill_beetles_1","front_cooling_1",0,ItemType.Wood,15);
        }

        public void AcceptQuest(string questId)
        {
            var quest = _availableQuests.Find(q => q.questId == questId);
            if (quest == null || _activeQuests.Count >= maxActiveQuests) return;
            quest.isActive = true;
            _availableQuests.Remove(quest);
            _activeQuests.Add(quest);

            OnQuestAccepted?.Invoke(quest);
            OnQuestsUpdated?.Invoke();
        }

        public void CompleteQuest(string questId)
        {
            var quest = _activeQuests.Find(q => q.questId == questId);
            if (quest == null || !IsQuestComplete(quest)) return;
            quest.isCompleted = true;
            quest.isActive = false;

            // Inventory changes can trigger a save or a UI callback.
            _activeQuests.Remove(quest);
            _completedQuests.Add(quest);
            OfferJobs();
            // Stage the entire reward before AddItem can trigger an autosave.
            var world = NTO.Frontier.FrontierWorld.Instance;
            var bag = Inventory.Instance;
            if (world)
                foreach (var reward in quest.rewards)
                    world.state.warehouse.counts[(int)reward.type] += reward.amount;
            bool stored = false;
            foreach (var reward in quest.rewards)
            {
                int amount = world ? Mathf.Min(reward.amount, Mathf.Max(0, bag.GetCapacity()-bag.GetItemCount(reward.type))) : reward.amount;
                stored |= amount < reward.amount;
                if (amount > 0 && (!world || world.state.warehouse.Spend(reward.type,amount)))
                    bag.AddItem(reward.type,amount);
            }
            bool ru = NTO.Frontier.VillageJournal.Russian;
            journal.notice = stored ? (ru ? "Часть награды на складе" : "Reward sent to storage")
                : (ru ? "Награда Липа получена" : "Lip's reward received");
            journal.noticeTime = 4;

            OnQuestCompleted?.Invoke(quest);
            OnQuestsUpdated?.Invoke();
        }

        private static bool IsQuestComplete(Quest quest) => quest.CheckCompletion();

        private void CheckQuestProgress()
        {
            for (int i = _activeQuests.Count - 1; i >= 0; i--)
            {
                var quest = _activeQuests[i];
                if (quest.CheckCompletion()) CompleteQuest(quest.questId);
            }
        }

        public void ReportEnemyKill(string enemyType)
        {
            if (enemyType == "Beetle") enemyType = nameof(Gameplay.Characters.Enemies.BeetleEnemy);
            foreach (var quest in _activeQuests.Where(quest =>
                         quest.type == QuestType.KillEnemies && quest.enemyType == enemyType).ToArray())
            {
                quest.currentKills++;
                OnQuestsUpdated?.Invoke();

                if (quest.currentKills >= quest.requiredKills)
                {
                    CompleteQuest(quest.questId);
                }
            }
        }

        private void RefreshQuests()
        {
            // Удаляем старые неактивные квесты
            _availableQuests.Clear();

            // Генерируем новые случайные квесты
            GenerateRandomQuests();

            OnQuestsUpdated?.Invoke();
        }

        private void GenerateRandomQuests()
        {
            // Здесь можно добавить логику генерации случайных квестов
            // на основе прогресса игрока, доступных ресурсов и т.д.
            GenerateInitialQuests();
        }

        public void ApplySaveData(QuestSaveData saveData)
        {
            if (saveData == null) return;
            journal = saveData.journal ?? new NTO.Frontier.VillageJournal();
            _activeQuests.Clear();
            _completedQuests.Clear();
            GenerateInitialQuests();
            MigrateFromOldSave(saveData.activeQuests, saveData.completedQuests, saveData.questProgress);
        }

        private Quest FindQuestById(string questId)
        {
            // Ищем в активных квестах
            var quest = _activeQuests.Find(q => q.questId == questId);
            if (quest != null) return quest;

            // Ищем в завершенных квестах
            quest = _completedQuests.Find(q => q.questId == questId);
            if (quest != null) return quest;

            // Ищем в доступных квестах
            quest = _availableQuests.Find(q => q.questId == questId);
            if (quest != null) return quest;

            // Пытаемся создать квест по ID
            return CreateQuestById(questId);
        }

        private Quest CreateQuestById(string questId)
        {
            // Здесь можно добавить логику создания квестов по их ID
            // Например, из базы данных квестов или по шаблонам

            // Временно создаем базовый квест
            var quest = new Quest
            {
                questId = questId,
                type = QuestType.GatherResources, // По умолчанию
                requirements = new List<ResourceCost>(),
                rewards = new List<ResourceCost>(),
                isCompleted = false,
                isActive = false
            };

            return quest;
        }

        private List<string> GetAllQuestIds()
        {
            var allIds = new List<string>();

            // Собираем ID из всех списков
            allIds.AddRange(_activeQuests.Select(q => q.questId));
            allIds.AddRange(_completedQuests.Select(q => q.questId));
            allIds.AddRange(_availableQuests.Select(q => q.questId));

            // Добавляем ID из сохраненных данных чтобы не потерять квесты
            if (_availableQuests.Count == 0 && _activeQuests.Count == 0 && _completedQuests.Count == 0)
            {
                // Если все списки пустые, возвращаем стандартный набор
                return new List<string> { "gather_wood_1", "kill_beetles_1" };
            }

            return allIds.Distinct().ToList();
        }

        private void ApplyQuestResourceProgress(Quest quest, Dictionary<string, int> gatheredResources)
        {
            if (quest.type != QuestType.GatherResources || gatheredResources == null) return;

            // Восстанавливаем прогресс сбора ресурсов для квестов на сбор
            // Здесь можно добавить логику для восстановления конкретного прогресса
            // Например, если у нас есть отдельная система отслеживания собранных ресурсов для квестов
            Debug.Log($"Restored resource progress for quest {quest.questId}");
        }

        public QuestProgressSaveData GetQuestProgressData(string questId)
        {
            var quest = FindQuestById(questId);
            if (quest == null) return null;

            var progressData = new QuestProgressSaveData
            {
                currentKills = quest.currentKills,
                gatheredResources = new Data.Game.StringIntDictionary()
            };

            // Преобразуем обычный Dictionary в StringIntDictionary
            if (quest.currentResources != null)
            {
                progressData.gatheredResources.FromDictionary(quest.currentResources);
            }

            return progressData;
        }

        public void ResetQuests()
        {
            journal = new NTO.Frontier.VillageJournal();
            _activeQuests.Clear();
            _completedQuests.Clear();
            _availableQuests.Clear();

            GenerateInitialQuests();
            OnQuestsUpdated?.Invoke();
        }

        public void MigrateFromOldSave(List<string> oldActiveQuests, List<string> oldCompletedQuests,
            StringQuestProgressDictionary progress = null)
        {
            foreach (var id in (oldCompletedQuests ?? new List<string>()).Distinct())
            {
                if (_completedQuests.Any(q => q.questId == id)) continue;
                OfferJobs();
                var quest = FindQuestById(id);
                quest.isCompleted = true;
                quest.isActive = false;
                _completedQuests.Add(quest);
                _activeQuests.RemoveAll(q => q.questId == id);
                _availableQuests.RemoveAll(q => q.questId == id);
            }

            OfferJobs();
            foreach (var id in (oldActiveQuests ?? new List<string>()).Distinct())
            {
                if (_completedQuests.Any(q => q.questId == id) || _activeQuests.Any(q => q.questId == id))
                    continue;

                var quest = FindQuestById(id);
                quest.isActive = true;
                if (progress != null && progress.TryGetValue(id, out var data) && data != null)
                {
                    quest.currentKills = data.currentKills;
                    if (data.gatheredResources != null)
                        quest.currentResources = data.gatheredResources.ToDictionary();
                }
                _activeQuests.Add(quest);
                _availableQuests.RemoveAll(q => q.questId == id);
            }

            OnQuestsUpdated?.Invoke();
        }

        public QuestSaveData GetQuestSaveData()
        {
            var saveData = new QuestSaveData { journal = journal };

            saveData.activeQuests = new List<string>(_activeQuests.Select(q => q.questId));
            saveData.completedQuests = new List<string>(_completedQuests.Select(q => q.questId));

            // Сохраняем прогресс квестов
            saveData.questProgress = new StringQuestProgressDictionary();
            foreach (var quest in _activeQuests)
            {
                var progressData = new QuestProgressSaveData
                {
                    currentKills = quest.currentKills
                };

                // Сохраняем прогресс ресурсов если нужно
                if (quest.currentResources != null)
                {
                    progressData.gatheredResources = new Data.Game.StringIntDictionary();
                    progressData.gatheredResources.FromDictionary(quest.currentResources);
                }

                saveData.questProgress[quest.questId] = progressData;
            }

            return saveData;
        }

        public void ApplyQuestSaveData(QuestSaveData saveData) => ApplySaveData(saveData);

        public List<Quest> GetAvailableQuests() => new List<Quest>(_availableQuests);
        public IReadOnlyList<Quest> ActiveQuests => _activeQuests;
        public List<Quest> GetActiveQuests() => new List<Quest>(_activeQuests);
        public List<Quest> GetCompletedQuests() => new List<Quest>(_completedQuests);
    }
}