using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Gameplay.Systems;
using System;

namespace UI
{
    public class SaveMenuEntryUI : MonoBehaviour
    {
        [Header("Элементы UI")]
        [SerializeField] private TextMeshProUGUI saveNameText;
        [SerializeField] private TextMeshProUGUI timestampText;
        [SerializeField] private TextMeshProUGUI playerLevelText;
        [SerializeField] private TextMeshProUGUI locationText;
        [SerializeField] private RawImage screenshotImage;
        [SerializeField] private Button selectButton;
        [SerializeField] private Button deleteButton;
        [SerializeField] private GameObject corruptedIndicator;
        
        private Texture2D _preview;
        private SaveGameInfo _saveInfo;
        private Action<SaveGameInfo> _onSelectCallback;
        private Action<SaveGameInfo> _onDeleteCallback;
        
        public void Initialize(SaveGameInfo saveInfo, Action<SaveGameInfo> onSelect, Action<SaveGameInfo> onDelete)
        {
            _saveInfo = saveInfo;
            _onSelectCallback = onSelect;
            _onDeleteCallback = onDelete;
            
            UpdateUI();
            
            if (selectButton != null)
                selectButton.onClick.AddListener(OnSelectClicked);
            
            if (deleteButton != null)
                deleteButton.onClick.AddListener(OnDeleteClicked);
        }
        
        private void OnEnable()
        {
            if (SaveManager.Instance) SaveManager.Instance.OnPreviewReady += PreviewReady;
        }

        private void OnDisable()
        {
            if (SaveManager.Instance) SaveManager.Instance.OnPreviewReady -= PreviewReady;
        }

        private void PreviewReady(string name, string preview)
        {
            if (_saveInfo == null || _saveInfo.saveName != name || !screenshotImage) return;
            if (_preview) Destroy(_preview);
            _preview = SaveManager.Instance.LoadScreenshotFromBase64(preview);
            screenshotImage.texture = _preview;
            screenshotImage.gameObject.SetActive(_preview != null);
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
            
            // Показываем индикатор повреждения
            if (corruptedIndicator != null)
            {
                corruptedIndicator.SetActive(_saveInfo.isCorrupted);
            }
        }
        
        private static string GetDisplayName(string name) => MainMenuSaveEntryUI.GetDisplayName(name);

        private void OnSelectClicked()
        {
            _onSelectCallback?.Invoke(_saveInfo);
        }
        
        private Coroutine _pendingDelete;

        private void OnDeleteClicked()
        {
            if (_pendingDelete == null)
            {
                _pendingDelete = StartCoroutine(ConfirmDelete());
                return;
            }
            StopCoroutine(_pendingDelete);
            _pendingDelete = null;
            _onDeleteCallback?.Invoke(_saveInfo);
        }

        private System.Collections.IEnumerator ConfirmDelete()
        {
            var label = deleteButton.GetComponentInChildren<TextMeshProUGUI>();
            label.text = LocalizationManager.LocalizationManager.Instance.GetString("game-ui_confirm");
            yield return new WaitForSecondsRealtime(3f);
            label.text = LocalizationManager.LocalizationManager.Instance.GetString("game-ui_delete");
            _pendingDelete = null;
        }
        
        private void OnDestroy()
        {
            if (_preview != null) Destroy(_preview);
            if (selectButton != null)
                selectButton.onClick.RemoveListener(OnSelectClicked);
            
            if (deleteButton != null)
                deleteButton.onClick.RemoveListener(OnDeleteClicked);
        }
    }
}