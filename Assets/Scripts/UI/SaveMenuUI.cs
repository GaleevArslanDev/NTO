using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using Gameplay.Systems;
using System;

namespace UI
{
    public class SaveMenuUI : MonoBehaviour
    {
        [Header("Элементы UI")]
        [SerializeField] private TMP_InputField saveNameInput;
        [SerializeField] private Button createSaveButton;
        [SerializeField] private Button backButton;
        [SerializeField] private Transform savesContainer;
        [SerializeField] private GameObject saveEntryPrefab;
        [SerializeField] private GameObject noSavesText;
        [SerializeField] private TextMeshProUGUI saveCountText;
        [SerializeField] private Button quickSaveButton;
        
        [Header("Настройки")]
        [SerializeField] private int maxDisplaySaves = 10;
        [SerializeField] private string defaultSaveName = "Ручное сохранение";
        
        private List<GameObject> _saveEntries = new List<GameObject>();
        private PauseMenuController _pauseMenu;
        
        [SerializeField] private TMP_Text saveStatus;
        [SerializeField] private ScrollRect saveScroll;
        private int lastSaveFrame = -1;

        private void Awake()
        {
            InitializeButtons();
            _pauseMenu = FindObjectOfType<PauseMenuController>();
            
            // Автозаполнение имени сохранения по умолчанию
            if (saveNameInput != null)
            {
                saveNameInput.text = $"{defaultSaveName} {DateTime.Now:HH-mm}";
                saveNameInput.onEndEdit.AddListener(OnSaveNameChanged);
                saveNameInput.onSubmit.AddListener(SubmitName);
            }
        }
        
        private void OnEnable()
        {
            if (saveStatus) saveStatus.text = "";
            if (SaveManager.Instance != null) SaveManager.Instance.OnGameSaved += RefreshSaveList;
            RefreshSaveList();
        }

        private void OnDisable()
        {
            if (SaveManager.Instance != null) SaveManager.Instance.OnGameSaved -= RefreshSaveList;
            ClearSaveEntries();
        }
        
        private void InitializeButtons()
        {
            if (createSaveButton != null)
                createSaveButton.onClick.AddListener(CreateManualSave);
            
            if (backButton != null)
                backButton.onClick.AddListener(ReturnToPauseMenu);
            
            if (quickSaveButton != null)
                quickSaveButton.onClick.AddListener(QuickSave);
        }
        
        public void RefreshSaveList()
        {
            ClearSaveEntries();
            
            if (SaveManager.Instance == null)
            {
                Debug.LogError("SaveManager не найден!");
                return;
            }
            
            var saves = SaveManager.Instance.GetSaveGames();
            
            // Фильтруем только ручные сохранения
            var manualSaves = new List<SaveGameInfo>();
            var otherSaves = new List<SaveGameInfo>();
            
            foreach (var save in saves)
            {
                if (save.saveName.StartsWith("manual_"))
                    manualSaves.Add(save);
                else if (save.saveName == "quicksave")
                    otherSaves.Add(save);
            }
            
            // Сортируем ручные сохранения по времени (новые сначала)
            // Keep the stable ordering from GetSaveGames, including saves made in the same second.
            
            // Показываем количество сохранений
            if (saveCountText != null)
            {
                saveCountText.text = LocalizationManager.LocalizationManager.Instance.GetString("game-ui_count",
                    manualSaves.Count.ToString(), SaveManager.Instance.maxManualSaves.ToString());
            }
            
            // Отображаем сохранения
            int displayCount = Mathf.Min(manualSaves.Count, maxDisplaySaves);
            
            for (int i = 0; i < displayCount; i++)
            {
                CreateSaveEntry(manualSaves[i]);
            }
            
            // Показываем текст если нет сохранений
            if (noSavesText != null)
            {
                noSavesText.SetActive(manualSaves.Count == 0);
            }
        }
        
        private void CreateSaveEntry(SaveGameInfo saveInfo)
        {
            if (saveEntryPrefab == null || savesContainer == null) return;
            
            var entryObj = Instantiate(saveEntryPrefab, savesContainer);
            _saveEntries.Add(entryObj);
            
            var entry = entryObj.GetComponent<SaveMenuEntryUI>();
            if (entry != null)
            {
                entry.Initialize(saveInfo, OnSaveSelected, OnSaveDeleted);
            }
        }
        
        private void ClearSaveEntries()
        {
            foreach (var entry in _saveEntries)
            {
                entry.SetActive(false);
                Destroy(entry);
            }
            _saveEntries.Clear();
        }
        
        private void OnSaveSelected(SaveGameInfo saveInfo)
        {
            saveNameInput.text = MainMenuSaveEntryUI.GetDisplayName(saveInfo.saveName);
            saveNameInput.ActivateInputField();
        }

        private void OnSaveDeleted(SaveGameInfo saveInfo)
        {
            // Подтверждение удаления
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.DeleteSave(saveInfo.saveName);
                RefreshSaveList();
            }
        }
        
        private void SubmitName(string _) => CreateManualSave();

        private void CreateManualSave()
        {
            if (lastSaveFrame == Time.frameCount) return;
            lastSaveFrame = Time.frameCount;
            bool ru = NTO.Frontier.VillageJournal.Russian;
            if (!SaveManager.Instance)
            {
                if (saveStatus) saveStatus.text = ru ? "Система сохранений недоступна" : "Saving unavailable";
                return;
            }
            
            string saveName = saveNameInput?.text;
            if (string.IsNullOrWhiteSpace(saveName))
            {
                saveName = $"{defaultSaveName} {DateTime.Now:HH-mm-ss}";
            }
            
            var result = SaveManager.Instance.TryCreateManualSave(saveName);
            if (saveStatus) saveStatus.text = result.Success
                ? (ru ? "Сохранено" : "Saved")
                : (ru ? "Ошибка сохранения • " : "Save failed • ") + result.ErrorType;
            if (!result.Success) return;
            if (saveScroll)
            {
                Canvas.ForceUpdateCanvases();
                saveScroll.StopMovement();
                saveScroll.verticalNormalizedPosition = 1;
            }
            
            // Очищаем поле ввода
            if (saveNameInput != null)
            {
                saveNameInput.text = "";
            }
            
        }

        private void QuickSave()
        {
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.QuickSave();
                ShowSaveNotification("Быстрое сохранение выполнено");
                RefreshSaveList();
            }
        }
        
        private void ShowSaveNotification(string message)
        {
            Debug.Log(message);
            // Здесь можно добавить всплывающее уведомление
        }
        
        private void OnSaveNameChanged(string newName)
        {
            // Можно добавить валидацию имени сохранения
            if (string.IsNullOrWhiteSpace(newName))
            {
                if (saveNameInput != null)
                    saveNameInput.text = $"{defaultSaveName} {DateTime.Now:HH-mm}";
            }
        }
        
        private void ReturnToPauseMenu()
        {
            if (_pauseMenu != null)
            {
                _pauseMenu.CloseSubMenu();
            }
        }
        
        private void OnDestroy()
        {
            if (createSaveButton != null)
                createSaveButton.onClick.RemoveListener(CreateManualSave);
            
            if (backButton != null)
                backButton.onClick.RemoveListener(ReturnToPauseMenu);
            
            if (quickSaveButton != null)
                quickSaveButton.onClick.RemoveListener(QuickSave);
            
            if (saveNameInput != null)
            {
                saveNameInput.onEndEdit.RemoveListener(OnSaveNameChanged);
                saveNameInput.onSubmit.RemoveListener(SubmitName);
            }
        }
    }
}