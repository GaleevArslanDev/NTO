using System.Collections;
using Data.Inventory;
using Gameplay.Characters.Player;
using Gameplay.Systems;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace Gameplay.Items
{
    public class CollectableItem : MonoBehaviour
    {
        public ItemData data;
    
        [Header("UI References")]
        [SerializeField] private GameObject breakProgressUI;
        [SerializeField] private CollectableSlider breakProgressSlider;
        [SerializeField] private Canvas breakCanvas;
        
        [Header("Persistence")]
        [SerializeField] private string resourceId; // Уникальный ID для сохранения
        
        private bool _isCollected;
        private bool _isBeingBroken;
        private float _currentBreakProgress;
        private Rigidbody _rb;
        private Collider _coll;
        private Vector3 _originalPosition;
        private bool _hasCheckedCollection = false;
        private AudioSource _audioSource;

        private void Start()
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
                _audioSource = gameObject.AddComponent<AudioSource>();
            
            if (string.IsNullOrEmpty(resourceId))
            {
                resourceId = $"{transform.position.x}_{transform.position.y}_{transform.position.z}";
            }
            
            _rb = GetComponent<Rigidbody>();
            _coll = GetComponent<Collider>();
            _originalPosition = transform.position;
            
            if (breakCanvas != null)
            {
                breakCanvas.worldCamera = Camera.main;
                breakProgressUI.SetActive(false);
            }

            // Подписываемся на событие применения данных
            if (ResourceManager.Instance != null)
            {
                ResourceManager.Instance.OnDataApplied += OnResourceDataApplied;
            }

            // Проверяем статус сразу или ждем применения данных
            CheckResourceStatus();
        }

        private void Update()
        {
            if (_isBeingBroken && !_isCollected)
            {
                UpdateBreakingEffects();
            }
        }
    
        private NTO.Frontier.FrontierWorld _world;
        private int _siteId, _bonus, _units;

        public void BindSite(NTO.Frontier.FrontierWorld world, int id)
        {
            _world = world;
            _siteId = id;
            resourceId = "frontier-" + id;
            _hasCheckedCollection = true;
        }

        public void BeginDrill(float progress)
        {
            if (_isCollected || _isBeingBroken) return;
            StopAllCoroutines();
            transform.position = _originalPosition;
            StartBreaking(1, true);
            _currentBreakProgress = progress;
        }

        public void AdvanceDrill(float progress, int bonus)
        {
            if (!_isBeingBroken || _isCollected) return;
            _currentBreakProgress = Mathf.Clamp01(progress);
            if (breakProgressSlider) breakProgressSlider.UpdateSlider(_currentBreakProgress);
            if (_currentBreakProgress < 1) return;
            _bonus = bonus;
            CompleteBreaking();
        }

        public void StartBreaking(float vacuumSpeedMultiplier, bool manual = false)
        {
            if (_isCollected || _isBeingBroken) return;
        
            _isBeingBroken = true;
            _currentBreakProgress = 0f;
        
            if (_rb != null) 
            {
                _rb.isKinematic = true;
                _rb.velocity = Vector3.zero;
            }
        
            if (breakProgressUI != null)
            {
                breakProgressUI.SetActive(true);
                breakProgressSlider.UpdateSlider(0);
            }
            
            if (!manual) PlayBreakingSound();
        
            if (!manual) StartCoroutine(BreakingRoutine(vacuumSpeedMultiplier));
        }
        
        private void PlayBreakingSound()
        {
            AudioClip clip = data.soundData?.breakingSound != null ? data.soundData.breakingSound : null;
    
            if (clip != null)
            {
                float volume = data.soundData?.breakingVolume ?? 1f;
                _audioSource.PlayOneShot(clip, volume * Gameplay.Systems.SoundManager.EffectsLevel);
            }
        }
    
        public void StopBreaking(float time)
        {
            if (!_isBeingBroken) return;
        
            _isBeingBroken = false;
            _currentBreakProgress = 0f;
        
            if (breakProgressUI != null)
            {
                breakProgressUI.SetActive(false);
            }
        
            StopAllCoroutines();
            StartCoroutine(ReturnToOriginalPosition(time));
        }
    
        private IEnumerator BreakingRoutine(float vacuumSpeedMultiplier)
        {
            var timer = 0f;
            
            var breakTime = data.breakTime * (1 / vacuumSpeedMultiplier);
        
            while (timer < breakTime && _isBeingBroken)
            {
                timer += Time.deltaTime;
                _currentBreakProgress = timer / breakTime;
            
                if (breakProgressSlider != null)
                {
                    breakProgressSlider.UpdateSlider(_currentBreakProgress);
                }
            
                yield return null;
            }
        
            if (_isBeingBroken && _currentBreakProgress >= 1f)
            {
                CompleteBreaking();
            }
        }
    
        private void UpdateBreakingEffects()
        {
            var shakeProgress = _currentBreakProgress;
            var shakeIntensity = shakeProgress * data.shakeIntensity;
        
            var shakeOffset = new Vector3(
                Mathf.PerlinNoise(Time.time * 10f, 0) * 2f - 1f,
                Mathf.PerlinNoise(0, Time.time * 10f) * 2f - 1f,
                Mathf.PerlinNoise(Time.time * 10f, Time.time * 10f) * 2f - 1f
            ) * shakeIntensity;
        
            var floatProgress = Mathf.Pow(_currentBreakProgress, 2f); // Квадрат для более плавного подъема
            var currentFloatHeight = floatProgress * data.floatHeight;
        
            transform.position = _originalPosition + 
                                 Vector3.up * currentFloatHeight + 
                                 shakeOffset * 0.1f; // Уменьшаем тряску для позиции
        }
    
        private IEnumerator ReturnToOriginalPosition(float returnTime)
        {
            Debug.Log("Returning to original position in " + returnTime + " seconds");
            var startPos = transform.position;
            var timer = 0f;
        
            while (timer < returnTime)
            {
                timer += Time.deltaTime;
                var progress = timer / returnTime;
                transform.position = Vector3.Lerp(startPos, _originalPosition, progress);
                yield return null;
            }
        
            transform.position = _originalPosition;
        }
    
        private void CompleteBreaking()
        {
            _isBeingBroken = false;

            if (breakProgressUI != null)
            {
                breakProgressUI.SetActive(false);
            }
            
            _units = _world ? _world.Collect(_siteId) : NTO.Frontier.Expedition.Yield(data.type, Random.value);
            var expedition = NTO.Frontier.FrontierWorld.Instance;
            if (expedition)
            {
                expedition.state.pendingType = data.type;
                expedition.state.pendingUnits = (_units + _bonus) * PlayerProgression.Instance.collectedAmountMultiplier;
            }
            if (!_world && ResourceManager.Instance != null)
            {
                ResourceManager.Instance.MarkResourceCollected(resourceId);
            }
        
            if (AIAssistant.Instance != null && data != null)
            {
                AIAssistant.Instance.OnResourceCollected(data.type, 1);
            }

            if (Mtb.Instance != null)
            {
                Mtb.Instance.StartVacuuming(this);
            }
            
            if (!Mtb.Instance) PlayCollectSound();
        }
        
        private void PlayCollectSound()
        {
            if (data.soundData?.collectSound != null)
            {
                float volume = data.soundData.collectVolume;
                SoundManager.Instance.PlayOneShot(data.soundData.collectSound, volume);
            }
        }
    
        public void StartCollection(Transform target, float vacuumSpeedMultiplier)
        {
            if (_isCollected) return;
            _isCollected = true;
        
            if (_coll != null) _coll.enabled = false;
        
            StartCoroutine(CollectionRoutine(target, data.vacuumTime * (1 / vacuumSpeedMultiplier)));
        }
    
        private IEnumerator CollectionRoutine(Transform target, float duration)
        {
            var time = 0f;
            var startPos = transform.position;
            var startScale = transform.localScale;
    
            var randomOffset = Random.insideUnitSphere * 0.1f;
    
            while (time < duration)
            {
                var progress = time / duration;
                var targetPos = target.position + randomOffset;
                transform.position = Vector3.Lerp(startPos, targetPos, progress * progress);
        
                var scaleFactor = Mathf.SmoothStep(1f, 0f, progress);
                transform.localScale = startScale * scaleFactor;
        
                transform.Rotate(0, 180 * Time.deltaTime, 0);
        
                time += Time.deltaTime;
                yield return null;
            }
    
            if (EnemySpawnManager.Instance != null && data != null)
            {
                EnemySpawnManager.Instance.TrySpawnEnemy(data, startPos);
            }
    
            if (Inventory.Instance != null)
            {
                Debug.Log($"Adding {data.type} x{_units}");
                var expedition = NTO.Frontier.FrontierWorld.Instance;
                if (expedition) expedition.state.pendingUnits = 0;
                Inventory.Instance.AddItem(data.type, (_units + _bonus) * PlayerProgression.Instance.collectedAmountMultiplier);
            }
            else
            {
                Debug.LogWarning("Inventory instance not found!");
            }
    
            Destroy(gameObject);
        }
        
        private void CheckResourceStatus()
        {
            if (_hasCheckedCollection) return;

            if (ResourceManager.Instance == null)
            {
                Debug.LogWarning("ResourceManager not found, cannot check resource status");
                return;
            }

            // Если данные уже применены, проверяем сразу
            if (ResourceManager.Instance.IsDataApplied)
            {
                CheckIfCollected();
            }
            // Иначе ждем события OnDataApplied
        }
        
        private void OnResourceDataApplied()
        {
            CheckIfCollected();
        }
        
        private void CheckIfCollected()
        {
            if (_hasCheckedCollection) return;

            if (ResourceManager.Instance != null && 
                ResourceManager.Instance.IsResourceCollected(resourceId))
            {
                // Ресурс уже собран - уничтожаем
                Debug.Log($"Resource {resourceId} was already collected, destroying");
                Destroy(gameObject);
            }
            else
            {
                // Ресурс не собран - активируем
                _hasCheckedCollection = true;
            }
        }
        
        private void OnDestroy()
        {
            if (ResourceManager.Instance != null)
            {
                ResourceManager.Instance.OnDataApplied -= OnResourceDataApplied;
            }
        }
    
        public bool CanBeCollected => _currentBreakProgress >= 1f;
        public bool IsBeingBroken => _isBeingBroken;
        public string GetResourceId() => resourceId;
    }
}