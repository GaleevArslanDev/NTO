using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Gameplay.Systems;
using System;

namespace UI
{
    public class LoadMenuEntryUI : MonoBehaviour
    {
        [Header("Элементы UI")]
        [SerializeField] private TextMeshProUGUI saveNameText;
        [SerializeField] private TextMeshProUGUI timestampText;
        [SerializeField] private TextMeshProUGUI playerLevelText;
        [SerializeField] private TextMeshProUGUI locationText;
        [SerializeField] private RawImage screenshotImage;
        [SerializeField] private Button loadButton;
        [SerializeField] private GameObject corruptedIndicator;
        [SerializeField] private GameObject autosaveIndicator;
        [SerializeField] private GameObject quicksaveIndicator;
        
        private Texture2D _preview;
        private SaveGameInfo _saveInfo;
        private Action<SaveGameInfo> _onLoadCallback;
        
        public void Initialize(SaveGameInfo saveInfo, Action<SaveGameInfo> onLoad)
        {
            _saveInfo = saveInfo;
            _onLoadCallback = onLoad;
            
            UpdateUI();
            
            if (loadButton != null)
                loadButton.onClick.AddListener(OnLoadClicked);
        }
        
        private void UpdateUI()
        {
            if (_saveInfo == null) return;
            
            // Отображаем имя сохранения
            if (saveNameText != null)
            {
                saveNameText.text = GetDisplayName(_saveInfo.saveName);
            }
            
            // Отображаем время сохранения
            if (timestampText != null)
            {
                timestampText.text = DateTime.TryParseExact(_saveInfo.timestamp, "yyyy-MM-dd HH:mm:ss",
                    System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None,
                    out var date) ? date.ToString("dd.MM.yyyy   HH:mm") : _saveInfo.timestamp;
            }
            
            // Отображаем уровень игрока
            if (playerLevelText != null)
            {
                playerLevelText.gameObject.SetActive(!_saveInfo.isCorrupted);
                playerLevelText.text = LocalizationManager.LocalizationManager.Instance
                    .GetString("save-entry_player-level-label", _saveInfo.playerLevel.ToString());
            }
            
            // Отображаем локацию
            if (locationText != null)
            {
                locationText.text = _saveInfo.location ?? "Неизвестно";
            }
            
            // Загружаем и отображаем скриншот
            if (screenshotImage != null && SaveManager.Instance != null)
            {
                _preview = SaveManager.Instance.LoadScreenshotFromBase64(_saveInfo.screenshotData);
                screenshotImage.texture = _preview;
                screenshotImage.gameObject.SetActive(_preview != null);
            }
            
            // Показываем специальные индикаторы
            if (autosaveIndicator != null)
            {
                autosaveIndicator.SetActive(_saveInfo.saveName == "autosave");
            }
            
            if (quicksaveIndicator != null)
            {
                quicksaveIndicator.SetActive(_saveInfo.saveName == "quicksave");
            }
            
            if (corruptedIndicator != null)
            {
                corruptedIndicator.SetActive(_saveInfo.isCorrupted);
            }
            
            // Блокируем кнопку загрузки если сохранение повреждено
            if (loadButton != null)
            {
                loadButton.interactable = !_saveInfo.isCorrupted;
            }
        }
        
        private static string GetDisplayName(string name) => MainMenuSaveEntryUI.GetDisplayName(name);

        private void OnLoadClicked()
        {
            _onLoadCallback?.Invoke(_saveInfo);
        }
        
        private void OnDestroy()
        {
            if (_preview != null) Destroy(_preview);
            if (loadButton != null)
                loadButton.onClick.RemoveListener(OnLoadClicked);
        }
    }
}