using System.Collections.Generic;
using Data.Game;
using Gameplay.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public class SettingsUI : MonoBehaviour
    {
        public static SettingsUI Instance;
        public event System.Action Closed;

        [Header("Main References")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button applyButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private TMP_Text titleText;

        [Header("General Settings")]
        [SerializeField] private TMP_Dropdown languageDropdown;
        [SerializeField] private Toggle fullscreenToggle;

        [Header("Audio Settings")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private TMP_Text masterVolumeText;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private TMP_Text musicVolumeText;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private TMP_Text sfxVolumeText;

        [Header("Graphics Settings")]
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private TMP_Dropdown qualityDropdown;
        [SerializeField] private Toggle vsyncToggle;
        [SerializeField] private TMP_Dropdown textureQualityDropdown;
        [SerializeField] private TMP_Dropdown shadowQualityDropdown;
        [SerializeField] private TMP_Dropdown antiAliasingDropdown;

        [Header("Controls Settings")]
        [SerializeField] private Slider mouseSensitivitySlider;
        [SerializeField] private TMP_Text mouseSensitivityText;
        [SerializeField] private Toggle invertMouseYToggle;

        [Header("Saves Settings")]
        [SerializeField] private Slider autoSaveSlider;
        [SerializeField] private TMP_Text autoSaveText;
        [SerializeField] private Toggle screenshotsToggle;
        [SerializeField] private Toggle checksumToggle;
        [SerializeField] private Toggle backupsToggle;

        private Resolution[] _availableResolutions;
        [SerializeField] private AudioClip effectsPreview;
        private float _nextPreview;

        private static readonly int[] Samples = { 0, 2, 4, 8 };
        private SettingsSaveData _currentSettings;
        private bool _updating;
        private PauseMenuController _pause;

        private TMP_Dropdown[] _dropdowns;

        private void Awake()
        {
            Instance = this;
            _dropdowns = new[] { languageDropdown, resolutionDropdown, qualityDropdown,
                textureQualityDropdown, shadowQualityDropdown, antiAliasingDropdown };
            closeButton.onClick.AddListener(CloseSettings);
            applyButton.onClick.AddListener(ApplySettings);
            resetButton.onClick.AddListener(() => Display(GameSettings.Instance.GetDefaultSettings()));
            masterVolumeSlider.onValueChanged.AddListener(PreviewVolume);
            musicVolumeSlider.onValueChanged.AddListener(PreviewVolume);
            sfxVolumeSlider.onValueChanged.AddListener(PreviewVolume);
            sfxVolumeSlider.onValueChanged.AddListener(_ =>
            {
                if (_updating || effectsPreview == null || Time.unscaledTime < _nextPreview) return;
                _nextPreview = Time.unscaledTime + 0.25f;
                GameSettings.Instance.PlaySfx(effectsPreview);
            });
            mouseSensitivitySlider.onValueChanged.AddListener(value => mouseSensitivityText.text = $"{value:F0}");
            autoSaveSlider.onValueChanged.AddListener(value => autoSaveText.text = FormatInterval(value));
        }

        private static string FormatInterval(float value) =>
            $"{(int)value / 60}:{(int)value % 60:00}";

        private void PreviewVolume(float unused)
        {
            if (_updating) return;
            UpdateVolumeText(masterVolumeText, masterVolumeSlider.value);
            UpdateVolumeText(musicVolumeText, musicVolumeSlider.value);
            UpdateVolumeText(sfxVolumeText, sfxVolumeSlider.value);
            GameSettings.Instance.PreviewAudio(masterVolumeSlider.value, musicVolumeSlider.value, sfxVolumeSlider.value);
        }

        private void InitializeLanguageDropdown()
        {
            languageDropdown.ClearOptions();
            var languages = LocalizationManager.LocalizationManager.Instance.GetAvailableLanguages();
            var options = new List<TMP_Dropdown.OptionData>();

            foreach (var lang in languages)
            {
                options.Add(new TMP_Dropdown.OptionData(
                    LocalizationManager.LocalizationManager.GetLanguageDisplayName(lang.localizationCode)
                ));
            }

            languageDropdown.options = options;
        }

        private void InitializeResolutionDropdown()
        {
            resolutionDropdown.ClearOptions();
            _availableResolutions = Screen.resolutions;
            if (_availableResolutions.Length == 0) _availableResolutions = new[] { Screen.currentResolution };
            var labels = new List<string>();
            foreach (var mode in _availableResolutions)
                labels.Add($"{mode.width} x {mode.height}   {mode.refreshRateRatio.value:0.##} Hz");
            resolutionDropdown.AddOptions(labels);
        }

        private void InitializeQualityDropdowns()
        {
            // Качество графики
            qualityDropdown.ClearOptions();
            var qualityNames = QualitySettings.names;
            foreach (var name in qualityNames)
            {
                qualityDropdown.options.Add(new TMP_Dropdown.OptionData(name));
            }
            qualityDropdown.value = QualitySettings.GetQualityLevel();

            // Качество текстур
            textureQualityDropdown.ClearOptions();
            textureQualityDropdown.options.Add(new TMP_Dropdown.OptionData(LocalizationManager.LocalizationManager.Instance.GetString("settings_texture-quality_full")));
            textureQualityDropdown.options.Add(new TMP_Dropdown.OptionData(LocalizationManager.LocalizationManager.Instance.GetString("settings_texture-quality_half")));
            textureQualityDropdown.options.Add(new TMP_Dropdown.OptionData(LocalizationManager.LocalizationManager.Instance.GetString("settings_texture-quality_quarter")));
            textureQualityDropdown.options.Add(new TMP_Dropdown.OptionData(LocalizationManager.LocalizationManager.Instance.GetString("settings_texture-quality_eighth")));

            // Качество теней
            shadowQualityDropdown.ClearOptions();
            shadowQualityDropdown.options.Add(new TMP_Dropdown.OptionData(LocalizationManager.LocalizationManager.Instance.GetString("settings_shadow-quality_off")));
            shadowQualityDropdown.options.Add(new TMP_Dropdown.OptionData(LocalizationManager.LocalizationManager.Instance.GetString("settings_shadow-quality_hard")));
            shadowQualityDropdown.options.Add(new TMP_Dropdown.OptionData(LocalizationManager.LocalizationManager.Instance.GetString("settings_shadow-quality_all")));

            // Сглаживание
            antiAliasingDropdown.ClearOptions();
            antiAliasingDropdown.options.Add(new TMP_Dropdown.OptionData(LocalizationManager.LocalizationManager.Instance.GetString("settings_anti-aliasing_off")));
            antiAliasingDropdown.options.Add(new TMP_Dropdown.OptionData(LocalizationManager.LocalizationManager.Instance.GetString("settings_anti-aliasing_2x")));
            antiAliasingDropdown.options.Add(new TMP_Dropdown.OptionData(LocalizationManager.LocalizationManager.Instance.GetString("settings_anti-aliasing_4x")));
            antiAliasingDropdown.options.Add(new TMP_Dropdown.OptionData(LocalizationManager.LocalizationManager.Instance.GetString("settings_anti-aliasing_8x")));
        }

        private void UpdateVolumeText(TMP_Text text, float value)
        {
            text.text = $"{Mathf.RoundToInt(value * 100)}%";
        }

        public void ShowSettings(PauseMenuController owner = null)
        {
            settingsPanel.SetActive(true);
            _pause = owner;
            InitializeLanguageDropdown();
            InitializeResolutionDropdown();
            Display(GameSettings.Instance.GetCurrentSettings());
        }

        public void CloseSettings()
        {
            settingsPanel.SetActive(false);
            if (_pause != null) _pause.CloseSubMenu();
            Closed?.Invoke();
        }

        private void OnDisable()
        {
            var settings = GameSettings.Instance;
            if (settings != null) settings.PreviewAudio(settings.MasterVolume, settings.MusicVolume, settings.SfxVolume);
        }

        private void Display(SettingsSaveData settings)
        {
            _currentSettings = settings;
            _updating = true;
            InitializeQualityDropdowns();
            // Общие
            var languages = LocalizationManager.LocalizationManager.Instance.GetAvailableLanguages();
            var languageIndex = languages.FindIndex(l => l.localizationCode == _currentSettings.language);
            if (languageIndex >= 0) languageDropdown.value = languageIndex;
            fullscreenToggle.isOn = _currentSettings.fullscreen;

            // Аудио
            masterVolumeSlider.value = _currentSettings.masterVolume;
            musicVolumeSlider.value = _currentSettings.musicVolume;
            sfxVolumeSlider.value = _currentSettings.sfxVolume;
            UpdateVolumeText(masterVolumeText, _currentSettings.masterVolume);
            UpdateVolumeText(musicVolumeText, _currentSettings.musicVolume);
            UpdateVolumeText(sfxVolumeText, _currentSettings.sfxVolume);

            // Графика
            resolutionDropdown.value = GameSettings.FindDisplayMode(_availableResolutions, settings);
            qualityDropdown.value = _currentSettings.qualityLevel;
            vsyncToggle.isOn = _currentSettings.vsyncEnabled;
            textureQualityDropdown.value = _currentSettings.textureQuality;
            shadowQualityDropdown.value = _currentSettings.shadowQuality;
            antiAliasingDropdown.value = Mathf.Max(0, System.Array.IndexOf(Samples, settings.antiAliasing));

            // Управление
            mouseSensitivitySlider.value = _currentSettings.mouseSensitivity;
            mouseSensitivityText.text = $"{_currentSettings.mouseSensitivity:F0}";
            invertMouseYToggle.isOn = _currentSettings.invertMouseY;

            // Сохранения
            autoSaveSlider.value = _currentSettings.autoSaveInterval;
            autoSaveText.text = FormatInterval(settings.autoSaveInterval);
            screenshotsToggle.isOn = _currentSettings.enableScreenshots;
            checksumToggle.isOn = _currentSettings.enableChecksum;
            backupsToggle.isOn = _currentSettings.backupSaves;
            foreach (var dropdown in _dropdowns) dropdown.RefreshShownValue();
            _updating = false;
            PreviewVolume(0);
        }

        private void ApplySettings()
        {
            if (GameSettings.Instance == null) return;

            // Собираем настройки из UI
            var newSettings = new SettingsSaveData
            {
                // Общие
                language = GetSelectedLanguageCode(),
                fullscreen = fullscreenToggle.isOn,

                // Аудио
                masterVolume = masterVolumeSlider.value,
                musicVolume = musicVolumeSlider.value,
                sfxVolume = sfxVolumeSlider.value,

                // Графика
                resolutionWidth = _availableResolutions[resolutionDropdown.value].width,
                resolutionHeight = _availableResolutions[resolutionDropdown.value].height,
                refreshNumerator = _availableResolutions[resolutionDropdown.value].refreshRateRatio.numerator,
                refreshDenominator = _availableResolutions[resolutionDropdown.value].refreshRateRatio.denominator,
                screenshotQuality = _currentSettings.screenshotQuality,
                qualityLevel = qualityDropdown.value,
                vsyncEnabled = vsyncToggle.isOn,
                textureQuality = textureQualityDropdown.value,
                shadowQuality = shadowQualityDropdown.value,
                antiAliasing = Samples[antiAliasingDropdown.value],

                // Управление
                mouseSensitivity = mouseSensitivitySlider.value,
                invertMouseY = invertMouseYToggle.isOn,

                // Сохранения
                autoSaveInterval = autoSaveSlider.value,
                enableScreenshots = screenshotsToggle.isOn,
                enableChecksum = checksumToggle.isOn,
                backupSaves = backupsToggle.isOn
            };

            // Применяем настройки
            GameSettings.Instance.SetCurrentSettings(newSettings);
            GameSettings.Instance.ApplySettings();
            GameSettings.Instance.SaveSettings();
            Display(newSettings);
        }

        private string GetSelectedLanguageCode()
        {
            var languages = LocalizationManager.LocalizationManager.Instance.GetAvailableLanguages();
            if (languageDropdown.value < languages.Count)
            {
                return languages[languageDropdown.value].localizationCode;
            }
            return "ru-RU";
        }

        private void LateUpdate()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            foreach (var dropdown in _dropdowns)
                if (dropdown.IsExpanded) return;
            CloseSettings();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
