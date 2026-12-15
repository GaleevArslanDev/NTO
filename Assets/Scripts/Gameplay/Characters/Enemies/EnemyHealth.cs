using System.Collections;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace Gameplay.Characters.Enemies
{
    public sealed class EnemyHealth : MonoBehaviour
    {
        [Header("Health Settings")]
        public float maxHealth = 30f;
        public float currentHealth;
    
        [Header("UI References")]
        public GameObject healthBarCanvas;
        public Slider healthSlider;
        public Image healthFill;
        public Color fullHealthColor = Color.green;
        public Color lowHealthColor = Color.red;
    
        [Header("Damage Effects")]
        public GameObject damageTextPrefab;
        public Transform damageTextSpawnPoint;
        public float textFloatHeight = 2f;
        public float textDuration = 1f;
    
        [Header("Hit Effects")]
        public Renderer enemyRenderer;
        public Color hitColor = Color.red;
        public float hitFlashDuration = 0.2f;
        public GameObject hitParticlePrefab;
    
        private Material[] _originalMaterials;
        private Color[] _originalColors;
        private bool _isDead;
        private EnemyDeath _enemyDeath;
    
        // Событие для уведомления о смерти
        public System.Action<EnemyHealth> OnEnemyDied;
        public System.Action<float> OnHealthChanged;

        private void Start()
        {
            _enemyDeath = GetComponent<EnemyDeath>();
    
            if (enemyRenderer != null)
            {
                _originalMaterials = enemyRenderer.materials;
                _originalColors = new Color[_originalMaterials.Length];
                for (var i = 0; i < _originalMaterials.Length; i++)
                {
                    _originalColors[i] = _originalMaterials[i].color;
                }
            }
    
            if (damageTextSpawnPoint == null)
            {
                damageTextSpawnPoint = transform;
            }
            
            if (healthBarCanvas != null && currentHealth == maxHealth)
            {
                healthBarCanvas.SetActive(false);
            }
    
            // Обновляем UI только если здоровье уже установлено
            if (currentHealth > 0)
            {
                UpdateHealthUI();
            }
        }
        
        public void SetInitialHealth(float health, bool isDead)
        {
            Debug.Log($"Setting initial health: {health}, isDead: {isDead}");

            // Устанавливаем здоровье
            currentHealth = health;

            // Обновляем maxHealth если текущее здоровье больше
            if (health > maxHealth)
            {
                maxHealth = health;
            }

            // Обновляем UI
            UpdateHealthUI();

            // Активируем полоску здоровья если здоровье не полное и враг жив
            if (healthBarCanvas != null)
            {
                bool shouldShowHealthBar = currentHealth < maxHealth && currentHealth > 0 && !isDead;
                healthBarCanvas.SetActive(shouldShowHealthBar);
                Debug.Log($"Health bar active: {shouldShowHealthBar} (health: {currentHealth}/{maxHealth}, isDead: {isDead})");
            }

            if (isDead)
            {
                ForceDeath();
            }
            else
            {
                // Сбрасываем флаг смерти
                _isDead = false;

                // Включаем компоненты если они были отключены
                if (enemyRenderer != null)
                    enemyRenderer.enabled = true;
        
                enabled = true;
            }
        }
        
        public void ForceDeath()
        {
            if (_isDead) return;
            _isDead = true;
    
            // Отключаем UI
            if (healthBarCanvas != null)
            {
                healthBarCanvas.SetActive(false);
            }
    
            // Уничтожаем объект
            Destroy(gameObject);
        }
    
        public void TakeDamage(float damage, Vector3 hitPoint = default(Vector3))
        {
            if (_isDead) return;
        
            damage = Mathf.Clamp(damage,0,currentHealth);
            currentHealth -= damage;
            currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        
            // Показываем полоску здоровья при получении урона
            if (healthBarCanvas != null)
            {
                healthBarCanvas.SetActive(true);
            }
        
            // Создаем текст урона
            ShowDamageText(damage, hitPoint);
        
            // Эффект мигания красным
            StartCoroutine(HitFlashEffect());
        
            // Партиклы попадания
            if (hitParticlePrefab != null && hitPoint != default(Vector3))
            {
                var hitParticle = Instantiate(hitParticlePrefab, hitPoint, Quaternion.identity);
                Destroy(hitParticle, 2f); // Уничтожаем через 2 секунды
            }
        
            // Обновляем UI
            UpdateHealthUI();
        
            // Уведомляем о изменении здоровья
            OnHealthChanged?.Invoke(currentHealth);
        
            if (currentHealth <= 0)
            {
                Die();
            }
        }
    
        public void UpdateHealthUI()
        {
            if (healthSlider == null) 
            {
                Debug.LogWarning("HealthSlider is null in EnemyHealth");
                return;
            }

            try
            {
                var healthPercent = currentHealth / maxHealth;
                healthSlider.value = healthPercent;
        
                // Плавное изменение цвета
                if (healthFill != null)
                {
                    if (healthFill is NTO.Frontier.CarapaceBar segments) segments.SetHealth(healthPercent);
                    healthFill.color = Color.Lerp(lowHealthColor, fullHealthColor, healthPercent);
                }

                Debug.Log($"Updated health UI: {currentHealth}/{maxHealth} ({healthPercent:P0})");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Error updating health UI: {e.Message}");
            }
        }
    
        private void ShowDamageText(float damage, Vector3 hitPoint)
        {
            if (damageTextPrefab == null) return;
        
            // Определяем позицию для текста
            var spawnPosition = damageTextSpawnPoint ? damageTextSpawnPoint.position : transform.position;
            spawnPosition += Vector3.up * textFloatHeight;
        
            // Создаем текст урона
            var damageText = Instantiate(damageTextPrefab, spawnPosition, Quaternion.identity);
        
            // Направляем текст к камере
            if (Camera.main != null)
                damageText.transform.LookAt(2 * damageText.transform.position - Camera.main.transform.position);

            var textComponent = damageText.GetComponent<DamageText>();
            if (textComponent != null)
            {
                textComponent.Initialize(damage, textDuration);
            }
            else
            {
                // Если нет компонента, просто уничтожаем через время
                Destroy(damageText, textDuration);
            }
        }
    
        private IEnumerator HitFlashEffect()
        {
            if (enemyRenderer == null) yield break;
        
            // Меняем цвет на красный
            foreach (var mat in enemyRenderer.materials)
            {
                mat.color = hitColor;
            }
        
            yield return new WaitForSeconds(hitFlashDuration);
        
            // Возвращаем оригинальные цвета
            for (var i = 0; i < enemyRenderer.materials.Length && i < _originalColors.Length; i++)
            {
                enemyRenderer.materials[i].color = _originalColors[i];
            }
        }
    
        private void Die()
        {
            if (_isDead) return;
            _isDead = true;
        
            // Отключаем UI
            if (healthBarCanvas != null)
            {
                healthBarCanvas.SetActive(false);
            }
        
            // Запускаем мгновенную смерть с партиклами
            if (OnEnemyDied != null)
            {
                // Enemy.Die owns the death effect and quest notification.
                OnEnemyDied.Invoke(this);
            }
            else if (_enemyDeath != null)
            {
                _enemyDeath.InstantDeathWithParticles();
            }
            else
            {
                // Резервный вариант - просто уничтожаем
                Destroy(gameObject);
            }
        
            // Уведомляем о смерти

        
            // Отключаем скрипт
            enabled = false;
        }
    
        public void Heal(float healAmount)
        {
            if (_isDead) return;
        
            currentHealth += healAmount;
            currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
            UpdateHealthUI();
        
            OnHealthChanged?.Invoke(currentHealth);
        }
    }
}