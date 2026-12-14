using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Core;
using Gameplay.Items;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Gameplay.Buildings
{
    public class FarmManager : MonoBehaviour
    {
        public static FarmManager Instance;
    
        [System.Serializable]
        public class FarmPlot
        {
            public string plotId;
            public ItemType resourceType;
            public float productionRate;
            public bool isActive;
            public float timer;
            public FarmPlotVisual visual;
            public int accumulatedAmount; // Новое поле для накопленных ресурсов
        
            public FarmPlot(string id, ItemType type, float rate)
            {
                plotId = id;
                resourceType = type;
                productionRate = rate;
                isActive = false;
                timer = 0f;
                accumulatedAmount = 0;
            }
        }
    
        private Dictionary<string, FarmPlot> _farmPlots = new();
        private Coroutine _productionCoroutine;
        private Dictionary<string, FarmPlotVisual> _farmPlotVisuals = new();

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

        // ProgressionSystem persists across scenes, but its plot models do not.
        private void OnEnable()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded += BindScene;
            BindScene(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= BindScene;
        }

        private void Start()
        {
            _productionCoroutine = StartCoroutine(ProductionRoutine());
        }

        private void BindScene(Scene scene, LoadSceneMode mode)
        {
            if (!scene.isLoaded) return;
            if (mode == LoadSceneMode.Single)
            {
                _farmPlotVisuals.Clear();
                foreach (var plot in _farmPlots.Values) plot.visual = null;
            }

            foreach (var root in scene.GetRootGameObjects())
            foreach (var visual in root.GetComponentsInChildren<FarmPlotVisual>(true))
            {
                visual.SetVisible(false);
                var id = visual.GetPlotId();
                if (string.IsNullOrEmpty(id)) continue;
                _farmPlotVisuals[id] = visual;
                if (!_farmPlots.TryGetValue(id, out var plot)) continue;
                plot.visual = visual;
                UpdatePlotVisual(plot);
            }
        }

        public void UnlockFarmPlot(string plotId, ItemType resourceType, float productionRate)
        {
            if (!_farmPlots.ContainsKey(plotId))
            {
                _farmPlots[plotId] = new FarmPlot(plotId, resourceType, productionRate);
            }
            
            _farmPlots[plotId].isActive = true;
            _farmPlots[plotId].resourceType = resourceType;
            _farmPlots[plotId].productionRate = productionRate;
            
            UpdatePlotVisual(_farmPlots[plotId]);
        }

        public void DeactivateFarmPlot(string plotId)
        {
            if (_farmPlots.ContainsKey(plotId))
            {
                _farmPlots[plotId].isActive = false;
                
                if (_farmPlots[plotId].visual != null)
                {
                    _farmPlots[plotId].visual.SetVisible(false);
                }
            }
        }

        public void ChangePlotResource(string plotId, ItemType newResourceType)
        {
            if (_farmPlots.TryGetValue(plotId, out var plot) && plot.isActive)
            {
                plot.resourceType = newResourceType;
                UpdatePlotVisual(plot);
            }
        }

        // Новый метод для сбора всех накопленных ресурсов
        public Dictionary<ItemType, int> CollectAllAccumulatedResources()
        {
            Dictionary<ItemType, int> collectedResources = new Dictionary<ItemType, int>();
            
            foreach (var plot in _farmPlots.Values.Where(plot => plot.isActive && plot.accumulatedAmount > 0))
            {
                if (collectedResources.ContainsKey(plot.resourceType))
                {
                    collectedResources[plot.resourceType] += plot.accumulatedAmount;
                }
                else
                {
                    collectedResources[plot.resourceType] = plot.accumulatedAmount;
                }
                
                plot.accumulatedAmount = 0;
                UpdatePlotVisual(plot); // Обновляем визуал
            }
            
            return collectedResources;
        }

        // Получение информации о доступных ресурсах
        public Dictionary<ItemType, int> GetAvailableResources()
        {
            Dictionary<ItemType, int> availableResources = new Dictionary<ItemType, int>();
            
            foreach (var plot in _farmPlots.Values.Where(plot => plot.isActive && plot.accumulatedAmount > 0))
            {
                if (availableResources.ContainsKey(plot.resourceType))
                {
                    availableResources[plot.resourceType] += plot.accumulatedAmount;
                }
                else
                {
                    availableResources[plot.resourceType] = plot.accumulatedAmount;
                }
            }
            
            return availableResources;
        }

        private void UpdatePlotVisual(FarmPlot plot)
        {
            if (plot.visual == null && _farmPlotVisuals.ContainsKey(plot.plotId))
            {
                plot.visual = _farmPlotVisuals[plot.plotId];
            }
            
            if (plot.visual != null)
            {
                if (plot.isActive)
                {
                    int productionLevel = CalculateProductionLevel(plot.productionRate);
                    int currentEra = GetCurrentEra();
                    
                    plot.visual.SetVisible(true);
                    plot.visual.UpdateVisuals(plot.resourceType, productionLevel, currentEra);
                    
                    // Обновляем отображение количества накопленных ресурсов
                    plot.visual.UpdateAccumulatedAmount(plot.accumulatedAmount);
                }
                else
                {
                    plot.visual.SetVisible(false);
                }
            }
        }

        private int CalculateProductionLevel(float productionRate)
        {
            if (productionRate <= 2) return 1;
            if (productionRate <= 4) return 2;
            return 3;
        }

        private int GetCurrentEra()
        {
            if (TownHall.Instance != null)
            {
                return TownHall.Instance.GetCurrentLevel();
            }
            return 1;
        }

        public void OnEraChanged()
        {
            foreach (var plot in _farmPlots.Values.Where(plot => plot.isActive))
            {
                UpdatePlotVisual(plot);
            }
        }
    
        public void ActivatePassiveIncome(string resourceTypeStr, float productionRate)
        {
            var resourceType = (ItemType)System.Enum.Parse(typeof(ItemType), resourceTypeStr);
            var plotId = $"passive_{resourceType}";
            
            Debug.Log(plotId);
        
            UnlockFarmPlot(plotId, resourceType, productionRate);
        }
    
        public void DeactivatePassiveIncome(string resourceTypeStr)
        {
            var resourceType = (ItemType)System.Enum.Parse(typeof(ItemType), resourceTypeStr);
            var plotId = $"passive_{resourceType}";
            
            DeactivateFarmPlot(plotId);
        }
    
        private IEnumerator ProductionRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(1f);

                foreach (var plot in _farmPlots.Values.Where(plot => plot.isActive))
                {
                    plot.timer += 1f;

                    if (!(plot.timer >= 60f / plot.productionRate)) continue;
                    
                    // Вместо добавления в инвентарь, накапливаем ресурсы
                    plot.accumulatedAmount++;
                    plot.timer = 0f;
                    
                    // Обновляем визуал
                    UpdatePlotVisual(plot);
                }
            }
        }
    
        public Dictionary<string, FarmPlot> GetFarmPlots()
        {
            return new Dictionary<string, FarmPlot>(_farmPlots);
        }

        private void OnDestroy()
        {
            if (_productionCoroutine != null)
                StopCoroutine(_productionCoroutine);
        }

        public void SetPlotTimer(string plotId, float time)
        {
            if (_farmPlots.ContainsKey(plotId))
                _farmPlots[plotId].timer = time;
        }

        public bool IsPlotActive(string plotId)
        {
            return _farmPlots.ContainsKey(plotId) && _farmPlots[plotId].isActive;
        }
        
        // Новый метод для получения сохраненных данных
        public FarmManagerSaveData GetSaveData()
        {
            var saveData = new FarmManagerSaveData { hasSnapshot = true };
            
            foreach (var plot in _farmPlots)
            {
                var plotData = new FarmPlotSaveData
                {
                    plotId = plot.Value.plotId,
                    resourceType = plot.Value.resourceType,
                    productionRate = plot.Value.productionRate,
                    isActive = plot.Value.isActive,
                    timer = plot.Value.timer,
                    accumulatedAmount = plot.Value.accumulatedAmount
                };
                
                saveData.farmPlots.Add(plotData);
            }
            
            return saveData;
        }
        
        // Новый метод для применения сохраненных данных
        public void ApplySaveData(FarmManagerSaveData saveData)
        {
            // Older saves only stored plots in buildingData, already applied by SaveManager.
            if (saveData == null || !saveData.hasSnapshot) return;

            var restored = new Dictionary<string, FarmPlot>();
            foreach (var data in saveData.farmPlots)
            {
                restored.Add(data.plotId, new FarmPlot(data.plotId, data.resourceType, data.productionRate)
                {
                    isActive = data.isActive,
                    timer = data.timer,
                    accumulatedAmount = data.accumulatedAmount
                });
            }

            foreach (var visual in _farmPlotVisuals.Values)
                if (visual != null) visual.SetVisible(false);

            _farmPlots = restored;
            foreach (var plot in _farmPlots.Values) UpdatePlotVisual(plot);
        }
    }

    [System.Serializable]
    public class FarmManagerSaveData
    {
        public bool hasSnapshot;
        public List<FarmPlotSaveData> farmPlots = new List<FarmPlotSaveData>();
    }

    [System.Serializable]
    public class FarmPlotSaveData
    {
        public string plotId;
        public ItemType resourceType;
        public float productionRate;
        public bool isActive;
        public float timer;
        public int accumulatedAmount;
    }
}