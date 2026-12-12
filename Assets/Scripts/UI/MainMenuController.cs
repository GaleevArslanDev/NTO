using Gameplay.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace UI
{
    public class MainMenuController : MonoBehaviour
    {
        [Header("Scene Names")]
        [SerializeField] private string gameSceneName = "GameScene";
        
        [Header("UI References")]
        [SerializeField] private GameObject menuContent;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button loadGameButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button exitButton;
        [SerializeField] private GameObject noSavesText;
        
        [Header("Save Selection")]
        [SerializeField] private GameObject saveSelectionPanel;
        [SerializeField] private Transform savesContainer;
        [SerializeField] private ScrollRect saveScroll;
        [SerializeField] private TMP_Text saveCount;
        [SerializeField] private Button backButton;
        [SerializeField] private GameObject saveEntryPrefab;
        [SerializeField] private Button closeSaveSelectionButton;
        
        [Header("Settings")]
        [SerializeField] private GameObject settingsPanel;
        
        [SerializeField] private AudioClip menuMusic;

        private SettingsUI _settings;

        private void OnDestroy()
        {
            if (_settings != null) _settings.Closed -= RestoreMenu;
            if (menuMusic != null && GameSettings.Instance != null) GameSettings.Instance.StopMusic();
        }

        private void Start()
        {
            // Настройка кнопок
            newGameButton.onClick.AddListener(StartNewGame);
            loadGameButton.onClick.AddListener(ShowSaveSelection);
            settingsButton.onClick.AddListener(ShowSettings);
            exitButton.onClick.AddListener(ExitGame);
            closeSaveSelectionButton.onClick.AddListener(HideSaveSelection);
            backButton.onClick.AddListener(HideSaveSelection);
            _settings = settingsPanel.GetComponent<SettingsUI>();
            _settings.Closed += RestoreMenu;
            
            // Инициализация
            saveSelectionPanel.SetActive(false);
            
            // Создаем SaveManager если его нет
            EnsureSaveManagerExists();
            if (SoundManager.Instance != null) SoundManager.Instance.StopMusic();
            if (menuMusic != null && GameSettings.Instance != null) GameSettings.Instance.PlayMusic(menuMusic);
        }
        
        private void EnsureSaveManagerExists()
        {
            if (SaveManager.Instance == null)
            {
                GameObject saveManagerObj = new GameObject("SaveManager");
                saveManagerObj.AddComponent<SaveManager>();
                // Настройки по умолчанию можно установить здесь
            }
        }
        
        private void StartNewGame()
        {
            // Очищаем данные о загрузке сохранения
            Core.StaticSaveData.Clear();
            
            // Загружаем игровую сцену
            SceneManager.LoadScene(gameSceneName);
        }
        
        private void Update()
        {
            if (saveSelectionPanel.activeSelf && Input.GetKeyDown(KeyCode.Escape))
                HideSaveSelection();
        }

        private void RestoreMenu() => menuContent.SetActive(true);

        private void ShowSaveSelection()
        {
            menuContent.SetActive(false);
            saveSelectionPanel.SetActive(true);

            var saves = SaveManager.Instance.GetSaveGames();
            noSavesText.SetActive(saves.Count == 0);
            saveCount.text = LocalizationManager.LocalizationManager.Instance
                .GetString("saves-panel_count", saves.Count.ToString());

            foreach (var save in saves)
            {
                var row = Instantiate(saveEntryPrefab, savesContainer);
                row.GetComponent<MainMenuSaveEntryUI>().Initialize(save, () => SelectSaveForLoad(save.saveName));
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)savesContainer);
            saveScroll.StopMovement();
            saveScroll.verticalNormalizedPosition = 1f;
        }

        private void HideSaveSelection()
        {
            saveSelectionPanel.SetActive(false);
            foreach (Transform child in savesContainer)
                Destroy(child.gameObject);
            RestoreMenu();
        }

        private void SelectSaveForLoad(string saveName)
        {
            // Сохраняем имя сохранения для загрузки
            Core.StaticSaveData.SaveToLoad = saveName;
            
            // Скрываем панель выбора
            HideSaveSelection();
            
            // Загружаем игровую сцену
            SceneManager.LoadScene(gameSceneName);
            
            Debug.Log($"Save selected for load: {saveName}");
        }
        
        private void ShowSettings()
        {
            menuContent.SetActive(false);
            _settings.ShowSettings();
        }

        private void ExitGame()
        {
            Application.Quit();
            
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}