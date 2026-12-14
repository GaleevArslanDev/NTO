using System.Collections;
using Gameplay.Characters.Enemies;
using Gameplay.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace Gameplay.Items
{
    public class Mtb : MonoBehaviour
    {
        public static Mtb Instance;
        [SerializeField] private NTO.Frontier.Drill drill;
        public bool CollectionPending => _isVacuuming;
    
        [Header("Vacuum Settings")]
        [SerializeField] private float vacuumRadius = 5f;
        [SerializeField] private LayerMask itemLayer = 1;
        [SerializeField] private ParticleSystem vacuumParticles;
        [SerializeField] private float vacuumSpeedMultiplier = 1f;
        [SerializeField] private float vacuumSpeed = 1f;
    
        [Header("Weapon Settings")]
        [SerializeField] private float weaponRange = 50f;
        [SerializeField] private float fireRate = 0.5f;
        [SerializeField] private float weaponDamage = 10f;
        [SerializeField] private LayerMask enemyLayer = 1;
    
        [Header("Laser Beam Settings")]
        [SerializeField] private LineRenderer laserBeam;
        [SerializeField] private float laserDuration = 0.1f;
        [SerializeField] private Color laserColor = Color.red;
        [SerializeField] private float laserWidth = 0.025f;
    
        [Header("UI References")]
        [SerializeField] private Slider reloadSlider;
        [SerializeField] private Image reloadFill;
        [SerializeField] private Color reloadingColor = Color.red;
        [SerializeField] private Color readyColor = Color.green;
        
        [Header("Audio")]
        [SerializeField] private AudioClip shootSound;
        
        [Header("Vacuum Sound")]
        [SerializeField] private AudioClip vacuumSound;
        [SerializeField] private float vacuumVolume = 0.7f;
        
        private bool _isVacuuming;
        private CollectableItem _currentTargetItem;
        private float _nextFireTime;
        private bool _isReloading;
        private float _baseWeaponDamage;
        private float _baseVacuumRadius;
        private float _baseWeaponFireRate;
        private float _baseVacuumSpeedMultiplier;
        private float _baseVacuumSpeed;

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
            _baseWeaponDamage = weaponDamage;
            _baseWeaponFireRate = fireRate;
            _baseVacuumRadius = vacuumRadius;
            _baseVacuumSpeedMultiplier = vacuumSpeedMultiplier;
        
            _baseVacuumSpeed = vacuumSpeed;
        }

        private void Start()
        {
            // Настройка лазерного луча
            if (laserBeam != null)
            {
                laserBeam.startColor = laserColor;
                laserBeam.endColor = laserColor;
                laserBeam.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
                laserBeam.widthMultiplier = laserWidth;
                laserBeam.positionCount = 3;
                laserBeam.enabled = false;
            }

            if (reloadSlider == null) return;
            reloadSlider.gameObject.SetActive(true);
            reloadSlider.value = 1f;
            UpdateReloadUI(1f);
        }

        private void Update()
        {
            if (!drill && NTO.Frontier.FrontierWorld.Instance)
                drill=NTO.Frontier.FrontierWorld.Instance.drill;
            if (laserBeam && laserBeam.enabled && Time.time >= pulseUntil) laserBeam.enabled = false;
            UpdateReloadIndicator();
            bool gameplay = Cursor.lockState == CursorLockMode.Locked && Time.timeScale > 0;
            if (drill && drill.isActiveAndEnabled)
                drill.Tick(vacuumRadius, itemLayer, vacuumSpeedMultiplier, gameplay && !_isVacuuming);
            else if (gameplay) HandleItemTargeting();
            if (!gameplay || (drill && Input.GetMouseButton(1))) return;
            HandleWeapon();
        }
    
        private void UpdateReloadIndicator()
        {
            if (reloadSlider == null) return;
        
            float reloadProgress;
        
            if (Time.time < _nextFireTime)
            {
                var timeSinceLastShot = Time.time - (_nextFireTime - fireRate);
                reloadProgress = timeSinceLastShot / fireRate;
                _isReloading = true;
            }
            else
            {
                reloadProgress = 1f;
                _isReloading = false;
            }
        
            reloadSlider.value = reloadProgress;
            UpdateReloadUI(reloadProgress);
        }
    
        private void UpdateReloadUI(float progress)
        {
            if (reloadFill != null)
            {
                reloadFill.color = Color.Lerp(reloadingColor, readyColor, progress);
            }
        }
    
        private void HandleItemTargeting()
        {
            if (Camera.main != null)
            {
                var ray = Camera.main.ScreenPointToRay(Input.mousePosition);

                CollectableItem newTarget = null;
        
                if (Physics.Raycast(ray, out var hit, vacuumRadius, itemLayer))
                {
                    newTarget = hit.collider.gameObject.GetComponent<CollectableItem>();
                }
        
                if (newTarget != _currentTargetItem)
                {
                    if (_currentTargetItem != null)
                    {
                        _currentTargetItem.StopBreaking(_currentTargetItem.data.vacuumTime * (1f / vacuumSpeedMultiplier));
                    }
            
                    _currentTargetItem = newTarget;
                }
            }

            if (_currentTargetItem == null || _currentTargetItem.CanBeCollected) return;
            
            if (Input.GetMouseButton(1))
            {
                if (!_currentTargetItem.IsBeingBroken)
                {
                    _currentTargetItem.StartBreaking(vacuumSpeedMultiplier);
                }
            }
            else if (Input.GetMouseButtonUp(1))
            {
                _currentTargetItem.StopBreaking(_currentTargetItem.data.vacuumTime * (1f / vacuumSpeedMultiplier));
            }
        }
    
        private void HandleWeapon()
        {
            if (!Input.GetMouseButtonDown(0) || !(Time.time >= _nextFireTime) || _isReloading) return;
            if (!Camera.main || (drill && drill.Locked)) return;
            if (drill) drill.Pulse();
            Shoot();
            _nextFireTime = Time.time + fireRate;
        }
    
        private void Shoot()
        {
            SoundManager.Instance.PlayOneShot(shootSound, 0.7f);
            if (Camera.main == null) return;
            var ray = Camera.main.ScreenPointToRay(Input.mousePosition);

            bool hasHit = Physics.Raycast(ray, out var hit, weaponRange, enemyLayer);
            ShowLaserBeam(hasHit ? hit.point : ray.GetPoint(weaponRange));
            if (hasHit)
            {
                var enemy = hit.collider.GetComponent<Enemy>();
                if (enemy != null) enemy.TakeDamage(weaponDamage, hit.point);
            }
        }

        private float pulseUntil;

        private void OnDisable()
        {
            pulseUntil = 0;
            if (laserBeam) laserBeam.enabled = false;
        }

        private void ShowLaserBeam(Vector3 target)
        {
            if (!laserBeam || !drill || !drill.pulseSocket) return;
            if (drill.beam) laserBeam.sharedMaterial = drill.beam.sharedMaterial;
            // Sample all world-space vertices once. Turning afterwards leaves the pulse in place.
            NTO.Frontier.Drill.DrawBeam(laserBeam, drill.pulseSocket, target);
            pulseUntil = Time.time + laserDuration;
        }

        public void UpdateStats(float damageMult, float miningSpeedMult, float collectionRangeMult, float weaponFireRateMult)
        {
            weaponDamage = _baseWeaponDamage * damageMult;
            fireRate = _baseWeaponFireRate * weaponFireRateMult;
            vacuumRadius = _baseVacuumRadius * collectionRangeMult;
            vacuumSpeedMultiplier = _baseVacuumSpeedMultiplier * miningSpeedMult;
        }
    
        private IEnumerator VacuumRoutine(CollectableItem item)
        {
            _isVacuuming = true;
    
            SetParticleColor(item.data.particleColor);
            vacuumParticles.Play();
            
            item.StartCollection(drill && drill.miningSocket ? drill.miningSocket : transform, vacuumSpeedMultiplier);
            
            yield return new WaitForSeconds(item.data.vacuumTime * (1f / vacuumSpeedMultiplier));
    
            while (item) yield return null;
            _isVacuuming = false;
        }
    
        public void StartVacuuming(CollectableItem item)
        {
            if (!_isVacuuming)
            {
                SoundManager.Instance.PlayOneShot(vacuumSound, vacuumVolume);
                StartCoroutine(VacuumRoutine(item));
            }
        }
    
        private void SetParticleColor(Color color)
        {
            var main = vacuumParticles.main;
            main.startColor = color;
        }
    }
}