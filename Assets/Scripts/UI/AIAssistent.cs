using System;
using System.Collections;
using System.Collections.Generic;
using Core;
using Gameplay.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace UI
{
    public class AIAssistant : MonoBehaviour
    {
        public static AIAssistant Instance;
        private static readonly int IsMoving = Animator.StringToHash("IsMoving");
        private static readonly int Roll = Animator.StringToHash("Roll");
        private static readonly int Jump = Animator.StringToHash("Jump");
        private static readonly int Mood = Animator.StringToHash("Mood");
        private static readonly int IsSpeaking = Animator.StringToHash("IsSpeaking");

        [Header("UI References")]
        [SerializeField] private RectTransform assistantVisual;
        [SerializeField] private TextMeshProUGUI speechText;
        [SerializeField] private CanvasGroup speechBubble;
        [SerializeField] private RectTransform assistantRectTransform;
    
        [Header("Movement Settings")]
        [SerializeField] private float moveSpeed = 100f;
        [SerializeField] private float bounceHeight = 10f;
        [SerializeField] private float bounceSpeed = 2f;
        [SerializeField] private Vector2 movementAreaSize = new Vector2(300f, 200f);
        [SerializeField] private Vector2 bottomRightOffset = new Vector2(-100f, 100f);
        [SerializeField] private float jumpHeight = 3f;
        [SerializeField] private float jumpDuration = 0.5f;
    
        [Header("Animation Settings")]
        [SerializeField] private float fadeDuration = 0.3f;
        [SerializeField] private float showDuration = 3f;
        [SerializeField] private float typeSpeed = 0.05f;
    
        [Header("Comment Settings")]
        [SerializeField] private float minCommentDelay = 10f;
        [SerializeField] private float maxCommentDelay = 30f;
    
        [Header("Chances")]
        [SerializeField] private float combatCommentChance = 0.3f;
        [SerializeField] private float resourceCommentChance = 0.5f;
        [SerializeField] private float jumpChance = 0.1f;
        [SerializeField] private float rollChance = 0.1f;
        [SerializeField] private float quickStopCommentChance = 0.1f;
        [SerializeField] private float quickTurnCommentChance = 0.1f;
        [SerializeField] private float quickMoveCommentChance = 0.1f;
        [SerializeField] private float npcShoutCommentChance = 0.5f;
        [SerializeField] private float npcIgnoredCommentChance = 0.25f;
    
        [Header("Inertia Settings")]
        [SerializeField] private float inertiaForce = 80f;
        [SerializeField] private float inertiaDecay = 0.93f;
        [SerializeField] private float maxInertiaSpeed = 200f;
        [SerializeField] private float cameraTurnThreshold = 45f;
        [SerializeField] private float playerAccelThreshold = 5f;
        [SerializeField] private float playerStopThreshold = 3f;
        
        [Header("Story Mode")]
        [SerializeField] private List<string> storyCommentCategories = new List<string> { "StoryIntroduction", "StoryTutorial", "StoryGuide", "StoryVillage", "StoryFinal" };

        [Header("Facial animation")]
        [SerializeField] private Image portrait;
        [Tooltip("Response speed of the mouth and eyebrows.")]
        [Range(5, 50)] [SerializeField] private float faceResponse = 24;
        [Tooltip("Strength of vowel articulation.")]
        [Range(0, 1)] [SerializeField] private float mouthOpening = 0.94f;

        private static readonly int ExpressionId = Shader.PropertyToID("_Expression");
        private static readonly int MouthId = Shader.PropertyToID("_Mouth");
        private Material _face;
        private Vector4 _expression = new Vector4(0.8f, 0, 0, 0);
        private Vector4 _mouth;
        private Vector4 _articulation;
        private AssistantMood _currentMood = AssistantMood.Neutral;
        private StoryManager _storyManager;
        
        [System.Serializable]
        public class CommentCategory
        {
            public string categoryName;
            public List<string> localizationKeys; // Ключи вместо готовых фраз
            [NonSerialized] public List<string> availableKeys; // Доступные ключи после фильтрации
        }
        
        private LocalizationManager.LocalizationManager _localizationManager;
        
        private Dictionary<string, Queue<string>> _recentlySpokenCategories = new Dictionary<string, Queue<string>>();
        private const int CATEGORY_MEMORY_SIZE = 7; 
    
        [Header("Comment Database")]
        public List<CommentCategory> commentCategories;
    
        // Components
        private Animator _animator;
        private Canvas _parentCanvas;
        private Camera _mainCamera;
    
        // Movement
        private Vector2 _movementDirection;
        private float _currentBounceOffset;
        private bool _isSpeaking;
        public bool SpeechActive => _isSpeaking;
        private bool _shouldMove = true;

        // Speech
        private Dictionary<string, CommentCategory> _commentsDict = new();
        private const int MemorySize = 5;
        private Coroutine _currentSpeechCoroutine;
        private Coroutine _bounceCoroutine;
        private Coroutine _movementCoroutine;
    
        // Инерция
        private Vector2 _currentInertia;
        private Vector3 _lastCameraForward;
        private Vector3 _lastPlayerVelocity;
    
        // Player tracking
        private CharacterController _playerController;
    
        // События для комментариев
        public Action<string> OnAssistantSpeak;

        // Границы для правого нижнего угла
        private Rect _movementBounds;
        private Vector2 _assistantSize;
        private Vector2 _defaultPosition;
        private Vector2 _currentPixelOffset;

        // Флаги инициализации
        private bool _isInitialized = false;
        private bool _isCalculatingBounds = false;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(gameObject);
                return;
            }
        
            _animator = GetComponent<Animator>();
            if (portrait && portrait.sprite && portrait.material.HasProperty(ExpressionId))
            {
                _face = new Material(portrait.material);
                _face.SetVector("_SpriteRect", UnityEngine.Sprites.DataUtility.GetOuterUV(portrait.sprite));
                portrait.material = _face;
            }
            _parentCanvas = GetComponentInParent<Canvas>();
            _mainCamera = Camera.main;
        
            if (assistantRectTransform == null)
                assistantRectTransform = GetComponent<RectTransform>();
        
            FindPlayerController();
            _localizationManager = LocalizationManager.LocalizationManager.Instance;
        }

        private void Start()
        {
            speechBubble.alpha = 0;
    
            if (_mainCamera != null)
                _lastCameraForward = _mainCamera.transform.forward;
            
            _storyManager = FindObjectOfType<StoryManager>();
    
            // Запускаем полную инициализацию
            StartCoroutine(FullInitialization());
            InitializeLocalizedComments();
    
            // Инициализируем словарь категорий
            foreach (var category in commentCategories)
            {
                _commentsDict[category.categoryName] = category;
            }
    
            if (_localizationManager != null)
            {
                _localizationManager.OnLanguageChanged += OnLanguageChanged;
            }
        }
        
        private void OnLanguageChanged(string languageCode)
        {
            // Переинициализируем комментарии при смене языка
            InitializeLocalizedComments();
        }

        private void InitializeLocalizedComments()
        {
            _commentsDict.Clear(); // Очищаем словарь
    
            // Инициализируем систему вариативности для каждой категории
            foreach (var category in commentCategories)
            {
                category.availableKeys = new List<string>(category.localizationKeys);
                _recentlySpokenCategories[category.categoryName] = new Queue<string>();
                _commentsDict[category.categoryName] = category; // Добавляем в словарь
            }
        }

        private IEnumerator FullInitialization()
        {
            // Ждем пока Canvas полностью инициализируется
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame(); // Двойное ожидание для надежности
            
            // Инициализируем границы и позицию
            CalculateMovementBounds();
            SetToDefaultPosition();
            
            _isInitialized = true;
            
            // Запускаем основные корутины
            StartCoroutine(RandomCommentsRoutine());
            _movementCoroutine = StartCoroutine(MovementRoutine());
            StartCoroutine(IdleActionsRoutine());
            StartCoroutine(PlayerTrackingRoutine());
        }
        
        private string GetUniqueLocalizedComment(string categoryName)
        {
            if (!_commentsDict.TryGetValue(categoryName, out var category))
                return GetFallbackText(categoryName);

            // Если нет доступных ключей, сбрасываем память
            if (category.availableKeys.Count == 0)
            {
                ResetCategoryMemory(categoryName);
            }

            // Выбираем случайный доступный ключ
            var randomIndex = Random.Range(0, category.availableKeys.Count);
            var selectedKey = category.availableKeys[randomIndex];
            
            // Убираем выбранный ключ из доступных
            category.availableKeys.RemoveAt(randomIndex);
            
            // Добавляем в историю произнесенных
            var spokenQueue = _recentlySpokenCategories[categoryName];
            spokenQueue.Enqueue(selectedKey);
            
            // Ограничиваем размер памяти
            if (spokenQueue.Count > CATEGORY_MEMORY_SIZE)
            {
                var oldestKey = spokenQueue.Dequeue();
                // Возвращаем старый ключ в доступные, если он еще существует
                if (category.localizationKeys.Contains(oldestKey) && !category.availableKeys.Contains(oldestKey))
                {
                    category.availableKeys.Add(oldestKey);
                }
            }

            // Получаем локализованный текст
            return GetLocalizedText(selectedKey);
        }
        
        private void ResetCategoryMemory(string categoryName)
        {
            if (_commentsDict.TryGetValue(categoryName, out var category))
            {
                category.availableKeys = new List<string>(category.localizationKeys);
                _recentlySpokenCategories[categoryName].Clear();
            }
        }
        
        private string GetLocalizedText(string key)
        {
            if (_localizationManager != null)
            {
                var localizedText = _localizationManager.GetString(key);
                if (!localizedText.StartsWith("[") && !localizedText.EndsWith("]"))
                {
                    return localizedText;
                }
            }

            return "Localized text not found";
        }
        
        private string GetFallbackText(string category)
        {
            return category switch
            {
                "Combat" => "Отличный бой!",
                "ResourceCollection" => "Ресурсы собраны!",
                "Technology" => "Технология исследована!",
                "Construction" => "Строительство завершено!",
                "LowHealth" => "Внимание! Низкое здоровье!",
                _ => "Интересно..."
            };
        }
        
        public void SpeakStoryLine(string category, params object[] args)
        {
            if (_localizationManager != null)
            {
                string key = $"assistant_story_{category}";
                string text = _localizationManager.GetString(key, args);
                BeginSpeech(text, MoodFor(category), CommentPriority.Normal, true);
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!_isInitialized || _isCalculatingBounds) return;

            StartCoroutine(DelayedBoundsRecalculation());
        }
    
        private IEnumerator DelayedBoundsRecalculation()
        {
            yield return new WaitForEndOfFrame();
            CalculateMovementBounds();
            
            if (!_isSpeaking)
            {
                // Плавно перемещаем к текущей позиции с учетом новых границ
                var currentPos = assistantRectTransform.anchoredPosition;
                var clampedPos = ClampToMovementBounds(currentPos);
                
                if (Vector2.Distance(currentPos, clampedPos) > 10f)
                {
                    if (_movementCoroutine != null)
                        StopCoroutine(_movementCoroutine);
                    _movementCoroutine = StartCoroutine(SmoothReposition(currentPos, clampedPos));
                }
            }
        }
    
        private IEnumerator SmoothReposition(Vector2 from, Vector2 to)
        {
            var duration = 0.5f;
            var elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                var t = elapsed / duration;
                assistantRectTransform.anchoredPosition = Vector2.Lerp(from, to, t);
                yield return null;
            }
            
            assistantRectTransform.anchoredPosition = to;
            _movementCoroutine = StartCoroutine(MovementRoutine());
        }
    
        private void CalculateMovementBounds()
        {
            if (_parentCanvas == null) 
            {
                Debug.LogWarning("Parent canvas not found!");
                return;
            }

            _isCalculatingBounds = true;

            try
            {
                // Получаем размер ассистента
                if (assistantRectTransform == null)
                    assistantRectTransform = GetComponent<RectTransform>();
                    
                _assistantSize = assistantRectTransform.rect.size;
            
                // Рассчитываем область движения в правом нижнем углу с учетом смещения
                var rightEdge = bottomRightOffset.x;
                var bottomEdge = bottomRightOffset.y;
            
                var leftEdge = rightEdge - movementAreaSize.x;

                // Гарантируем, что область движения имеет минимальный размер
                var boundsWidth = Mathf.Max(movementAreaSize.x, _assistantSize.x);
                var boundsHeight = Mathf.Max(movementAreaSize.y, _assistantSize.y);

                _movementBounds = new Rect(
                    leftEdge,
                    bottomEdge,
                    boundsWidth,
                    boundsHeight
                );

                // Позиция по умолчанию - центр нижней части области движения
                _defaultPosition = new Vector2(
                    leftEdge + _movementBounds.width * 0.5f,
                    bottomEdge
                );
            }
            finally
            {
                _isCalculatingBounds = false;
            }
        }
    
        private void SetToDefaultPosition()
        {
            if (assistantRectTransform != null)
            {
                assistantRectTransform.anchoredPosition = _defaultPosition;
                _currentPixelOffset = Vector2.zero;
            }
        }
    
        private void FindPlayerController()
        {
            _playerController = FindObjectOfType<CharacterController>();
            if (_playerController == null)
            {
                Debug.LogWarning("Player CharacterController not found! Inertia effects will be disabled.");
            }
            else
            {
                _lastPlayerVelocity = _playerController.velocity;
            }
        }
    
        private IEnumerator PlayerTrackingRoutine()
        {
            while (true)
            {
                if (_playerController != null)
                {
                    TrackPlayerMovement();
                }
                yield return new WaitForSeconds(0.1f);
            }
        }
    
        private void TrackPlayerMovement()
        {
            var currentVelocity = _playerController.velocity;
            var currentCameraForward = _mainCamera != null ? _mainCamera.transform.forward : Vector3.forward;
        
            // Отслеживаем поворот камеры
            var cameraTurnSpeed = CalculateCameraTurnSpeed(currentCameraForward);
            if (cameraTurnSpeed > cameraTurnThreshold)
            {
                OnCameraTurnedQuickly(currentCameraForward, cameraTurnSpeed);
            }
        
            // Отслеживаем ускорение игрока
            var playerAcceleration = CalculatePlayerAcceleration(currentVelocity);
            if (playerAcceleration.magnitude > playerAccelThreshold)
            {
                OnPlayerQuickMovement(playerAcceleration);
            }
        
            // Отслеживаем резкую остановку
            if (_lastPlayerVelocity.magnitude > playerStopThreshold && currentVelocity.magnitude < 1f)
            {
                OnPlayerStoppedQuickly(_lastPlayerVelocity);
            }
        
            _lastCameraForward = currentCameraForward;
            _lastPlayerVelocity = currentVelocity;
        }
    
        private float CalculateCameraTurnSpeed(Vector3 currentCameraForward)
        {
            var angle = Vector3.Angle(_lastCameraForward, currentCameraForward);
            return angle / Time.deltaTime;
        }
    
        private Vector3 CalculatePlayerAcceleration(Vector3 currentVelocity)
        {
            return (currentVelocity - _lastPlayerVelocity) / Time.deltaTime;
        }
        
        public void OnNpcCalling(string npcName)
        {
            if (_isSpeaking) return;
    
            if (Random.value < npcShoutCommentChance)
            {
                SpeakLocalized("NpcCalling");
            }
        }

        public void OnNpcIgnored(string npcName)
        {
            if (_isSpeaking) return;
    
            if (Random.value < npcIgnoredCommentChance)
            {
                SpeakLocalized("NpcIgnored");
            }
        }
    
        private IEnumerator MovementRoutine()
        {
            while (true)
            {
                if (!_isSpeaking && _shouldMove)
                {
                    _movementDirection = new Vector2(Random.Range(-1f, 1f), 0).normalized;
                }
            
                yield return new WaitForSeconds(Random.Range(1f, 3f));
            }
        }
    
        private IEnumerator IdleActionsRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(5f, 15f));

                if (_isSpeaking || !_shouldMove) continue;
                if (Random.value < rollChance)
                {
                    _animator.SetTrigger(Roll);
                }
                else if (Random.value < jumpChance)
                {
                    _animator.SetTrigger(Jump);
                    StartCoroutine(JumpRoutine());
                }
            }
        }

        private void Update()
        {
            if (!_isInitialized) return;
    
            // В режиме сюжета ограничиваем движение и комментарии
            if (_storyManager != null && _storyManager.IsInStoryMode())
            {
                _shouldMove = false;
                return;
            }
    
            HandleInertiaForces();
            HandleMovement();
            HandleBounceAnimation();
        }
    
        private void HandleMovement()
        {
            if (!_shouldMove || _isSpeaking) return;
        
            var totalMovement = _movementDirection * moveSpeed + _currentInertia;
            var newPosition = assistantRectTransform.anchoredPosition + totalMovement * Time.deltaTime;
        
            // Ограничиваем движение областью в правом нижнем углу
            newPosition = ClampToMovementBounds(newPosition);
        
            assistantRectTransform.anchoredPosition = newPosition;
            
            // Сохраняем смещение от позиции по умолчанию
            _currentPixelOffset = newPosition - _defaultPosition;

            // The bubble is a sibling. Only the character should face the movement direction.
            if (assistantVisual && Mathf.Abs(totalMovement.x) > 0.1f)
            {
                var scale = assistantVisual.localScale;
                scale.x = Mathf.Sign(totalMovement.x) * Mathf.Abs(scale.x);
                assistantVisual.localScale = scale;
            }

            _animator.SetBool(IsMoving, totalMovement.magnitude > 10f);
        }

        private Vector2 ClampToMovementBounds(Vector2 position)
        {
            position.x = Mathf.Clamp(position.x, _movementBounds.x, _movementBounds.x + _movementBounds.width);
            position.y = Mathf.Clamp(position.y, _movementBounds.y, _movementBounds.y + _movementBounds.height);

            // Если достигли границы, меняем направление и уменьшаем инерцию
            if (position.x <= _movementBounds.x || position.x >= _movementBounds.x + _movementBounds.width)
            {
                _movementDirection.x *= -1;
                _currentInertia.x *= 0.3f;
            }

            return position;
        }
    
        private void HandleInertiaForces()
        {
            _currentInertia *= inertiaDecay;
            _currentInertia = Vector2.ClampMagnitude(_currentInertia, maxInertiaSpeed);
        }
    
        private void HandleBounceAnimation()
        {
            switch (_isSpeaking)
            {
                case true when _bounceCoroutine == null:
                    _bounceCoroutine = StartCoroutine(BounceRoutine());
                    break;
                case false when _bounceCoroutine != null:
                {
                    StopCoroutine(_bounceCoroutine);
                    _bounceCoroutine = null;
                    var currentPos = assistantRectTransform.anchoredPosition;
                    assistantRectTransform.anchoredPosition = new Vector2(currentPos.x, currentPos.y - _currentBounceOffset);
                    _currentBounceOffset = 0f;
                    break;
                }
            }
        }
    
        private IEnumerator BounceRoutine()
        {
            var startPos = assistantRectTransform.anchoredPosition;
            var time = 0f;
        
            while (_isSpeaking)
            {
                _currentBounceOffset = Mathf.Sin(time * bounceSpeed) * bounceHeight;
                assistantRectTransform.anchoredPosition = new Vector2(startPos.x, startPos.y + _currentBounceOffset);
                time += Time.deltaTime;
                yield return null;
            }
        }
    
        private IEnumerator JumpRoutine()
        {
            var startPos = assistantRectTransform.anchoredPosition;

            float elapsed = 0f;
            while (elapsed < jumpDuration / 2)
            {
                elapsed += Time.deltaTime;
                float progress = elapsed / (jumpDuration / 2);
                float yOffset = Mathf.Sin(progress * Mathf.PI) * jumpHeight;
                assistantRectTransform.anchoredPosition = new Vector2(startPos.x, startPos.y + yOffset);
                yield return null;
            }
        
            elapsed = 0f;
            while (elapsed < jumpDuration / 2)
            {
                elapsed += Time.deltaTime;
                float progress = elapsed / (jumpDuration / 2);
                float yOffset = Mathf.Sin((1 - progress) * Mathf.PI) * jumpHeight;
                assistantRectTransform.anchoredPosition = new Vector2(startPos.x, startPos.y + yOffset);
                yield return null;
            }
        
            assistantRectTransform.anchoredPosition = startPos;
        }
    
        private void OnCameraTurnedQuickly(Vector3 currentCameraForward, float turnSpeed)
        {
            if (!(turnSpeed > cameraTurnThreshold) || _isSpeaking) return;
            var turnDirection = (currentCameraForward - _lastCameraForward).normalized;
            var inertia = new Vector2(turnDirection.x, 0f).normalized * (turnSpeed * 0.1f);
            _currentInertia += inertia;
            
            if (Random.value < quickTurnCommentChance)
            {
                SpeakLocalized("CameraQuickTurn");
            }
        }

        private void OnPlayerQuickMovement(Vector3 acceleration)
        {
            if (!(acceleration.magnitude > playerAccelThreshold) || _isSpeaking) return;
            var inertia = new Vector2(-acceleration.x, 0f).normalized * (acceleration.magnitude * 0.2f);
            _currentInertia += inertia;

            if (!(Random.value < quickMoveCommentChance)) return;
            if (!(acceleration.magnitude > playerAccelThreshold * 2f)) return;
            SpeakLocalized("QuickMovement");
        }

        private void OnPlayerStoppedQuickly(Vector3 previousVelocity)
        {
            if (!(previousVelocity.magnitude > playerStopThreshold) || _isSpeaking) return;
            var stopInertia = new Vector2(previousVelocity.x, 0f).normalized * (previousVelocity.magnitude * 0.3f);
            _currentInertia += stopInertia;
            
            if (Random.value < quickStopCommentChance)
            {
                SpeakLocalized("QuickStop");
            }
        }
    
        public void AddInertia(Vector2 force)
        {
            _currentInertia += force;
        }
    
        public void AddScreenShakeInertia(float intensity = 1f)
        {
            var randomInertia = Random.insideUnitCircle * inertiaForce * intensity;
            _currentInertia += randomInertia;
        }
    
        private void SetMood(AssistantMood newMood)
        {
            _currentMood = newMood;
            _animator.SetInteger(Mood, (int)newMood);
        }

        private static AssistantMood MoodFor(string category) => category switch
        {
            "Combat" or "NpcIgnored" or "movement_reminder" => AssistantMood.Angry,
            "LowHealth" or "QuickStop" or "intro" or "npc_approaching" or "npc_approach" => AssistantMood.Worried,
            "CameraQuickTurn" => AssistantMood.Sarcastic,
            "Technology" or "NewArea" or "QuickMovement" or "CrystalCollection" or "village_comment" => AssistantMood.Excited,
            "Construction" or "MetalCollection" or "StoneCollection" or "WoodCollection" or
                "movement_success_with_npc" or "npc_comment" or "npc_introduction_complete" => AssistantMood.Happy,
            _ => AssistantMood.Neutral
        };

        // Smile curvature, brow slope, cheek colour and one-sided brow lift.
        private static Vector4 ExpressionFor(AssistantMood mood) => mood switch
        {
            AssistantMood.Happy => new Vector4(1.25f, 0, 1, 0),
            AssistantMood.Excited => new Vector4(1.1f, -0.22f, 0.65f, 0),
            AssistantMood.Worried => new Vector4(-0.75f, -0.55f, 0, 0),
            AssistantMood.Angry => new Vector4(-1, 0.68f, 0.35f, 0),
            AssistantMood.Sarcastic => new Vector4(0.35f, 0.14f, 0, 0.048f),
            _ => new Vector4(0.8f, 0, 0, 0)
        };

        private void LateUpdate()
        {
            if (!_face) return;
            Vector4 target = ExpressionFor(_currentMood);
            if (_mouth == _articulation && _expression == target) return;
            float blend = 1 - Mathf.Exp(-faceResponse * Time.deltaTime);
            _mouth = Vector4.Lerp(_mouth, _articulation, blend);
            _expression = Vector4.Lerp(_expression, target, blend * 0.6f);
            _face.SetVector(MouthId, _mouth);
            _face.SetVector(ExpressionId, _expression);
        }

        private Vector4 Articulate(char c)
        {
            c = char.ToLowerInvariant(c);
            if (!char.IsLetterOrDigit(c) || "мбпmbp".IndexOf(c) >= 0) return Vector4.zero;
            if ("оуёюou".IndexOf(c) >= 0) return new Vector4(mouthOpening * 0.9f, 1, 0, 0);
            if ("аяэae".IndexOf(c) >= 0) return new Vector4(mouthOpening, 0, 0, 0);
            if ("иеыiy".IndexOf(c) >= 0) return new Vector4(mouthOpening * 0.55f, 0, 0, 0);
            return new Vector4(mouthOpening * 0.19f, 0.3f, 0, 0);
        }

        private IEnumerator RandomCommentsRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(minCommentDelay, maxCommentDelay));
            
                if (!_isSpeaking && !IsAnyImportantUIOpen())
                {
                    SpeakLocalized("Random");
                }
            }
        }
        
        private void SpeakLocalized(string category, CommentPriority priority = CommentPriority.Normal)
        {
            BeginSpeech(GetUniqueLocalizedComment(category), MoodFor(category), priority, false);
        }

        public void Speak(string text, bool forceStoryMode = false)
        {
            BeginSpeech(text, AssistantMood.Neutral, CommentPriority.Normal, forceStoryMode);
        }

        private void BeginSpeech(string text, AssistantMood mood, CommentPriority priority, bool story)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (!story && priority == CommentPriority.Normal && _storyManager && _storyManager.IsInStoryMode()) return;
            if (_isSpeaking)
            {
                if (priority <= CommentPriority.Normal && !story) return;
                StopSpeaking();
            }

            SetMood(priority == CommentPriority.Critical ? AssistantMood.Worried : mood);
            bool critical = priority == CommentPriority.Critical;
            _currentSpeechCoroutine = StartCoroutine(SpeechRoutine(text,
                critical ? 5f : story ? 1.8f : showDuration, critical ? 0.02f : story ? 0.025f : typeSpeed));
        }

        private IEnumerator SpeechRoutine(string text, float duration, float speed)
        {
            _isSpeaking = true;
            _shouldMove = false;
        
            _animator.SetBool(IsMoving, false);
            _animator.SetBool(IsSpeaking, true);
        
            // Lay out the entire localized line before revealing it, so words never jump rows.
            speechText.maxVisibleCharacters = 0;
            speechText.text = text;
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)speechBubble.transform);
            speechText.ForceMeshUpdate();
            int count = speechText.textInfo.characterCount;
            yield return FadeSpeechBubble(0f, 1f, fadeDuration);

            var delay = new WaitForSeconds(speed);
            for (int i = 1; i <= count; i++)
            {
                _articulation = Articulate(speechText.textInfo.characterInfo[i - 1].character);
                speechText.maxVisibleCharacters = i;
                yield return delay;
            }
        
            _articulation = Vector4.zero;
            yield return new WaitForSeconds(duration);

            yield return FadeSpeechBubble(1f, 0f, fadeDuration);
        
            _animator.SetBool(IsSpeaking, false);
            _isSpeaking = false;
            _shouldMove = true;
        
            _currentSpeechCoroutine = null;
            SetMood(AssistantMood.Neutral);
            OnAssistantSpeak?.Invoke(text);
        }
    
        private IEnumerator FadeSpeechBubble(float from, float to, float duration)
        {
            var elapsed = 0f;
            while (elapsed < duration)
            {
                speechBubble.alpha = Mathf.Lerp(from, to, elapsed / duration);
                elapsed += Time.deltaTime;
                yield return null;
            }
            speechBubble.alpha = to;
        }
    
        public void OnResourceCollected(ItemType itemType, int amount)
        {
            if (_isSpeaking) return;

            if (!(Random.value < resourceCommentChance)) return;
            switch (itemType)
            {
                case ItemType.CrystalRed:
                case ItemType.CrystalBlue:
                    SpeakLocalized("CrystalCollection");
                    break;
                case ItemType.Metal:
                    SpeakLocalized("MetalCollection");
                    break;
                case ItemType.Wood:
                    SpeakLocalized("WoodCollection");
                    break;
                case ItemType.Stone:
                    SpeakLocalized("StoneCollection");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(itemType), itemType, null);
            }
        }
    
        public void OnEnemyKilled(string enemyType)
        {
            if (_isSpeaking) return;
        
            if (Random.value < combatCommentChance)
            {
                SpeakLocalized("Combat");
            }
        }
    
        public void OnTechUnlocked(string techName)
        {
            if (_isSpeaking) return;
        
            SpeakLocalized("Technology");
        }
    
        public void OnBuildingUpgraded(string buildingName)
        {
            if (_isSpeaking) return;
        
            SpeakLocalized("Construction");
        }
    
        public void OnPlayerLowHealth()
        {
            if (_isSpeaking) return;
        
            SpeakLocalized("LowHealth", CommentPriority.High);
        }
    
        public void OnPlayerEnterNewArea(string areaName)
        {
            if (_isSpeaking) return;
            SpeakLocalized("NewArea");
        }
    
        private static bool IsAnyImportantUIOpen()
        {
            return false;
        }

        public void StopSpeaking()
        {
            if (_currentSpeechCoroutine == null) return;
            StopCoroutine(_currentSpeechCoroutine);
            _currentSpeechCoroutine = null;
            speechBubble.alpha = 0;
            _articulation = Vector4.zero;
            SetMood(AssistantMood.Neutral);
            _isSpeaking = false;
            _shouldMove = true;
            _animator.SetBool(IsSpeaking, false);

            if (_bounceCoroutine == null) return;
            StopCoroutine(_bounceCoroutine);
            _bounceCoroutine = null;
        }
    
        public void SetMovementEnabled(bool value)
        {
            _shouldMove = value;
            if (!value)
            {
                _animator.SetBool(IsMoving, false);
            }
        }
    
        [Serializable]
        public class AssistantData
        {
            public AssistantMood currentMood;
            public List<string> spokenComments;
            public Vector2 position;
        }
        
        private void OnDestroy()
        {
            if (_face) Destroy(_face);
            if (_localizationManager != null)
            {
                _localizationManager.OnLanguageChanged -= OnLanguageChanged;
            }
        }
    }
}