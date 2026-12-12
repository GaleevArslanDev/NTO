using Gameplay.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace UI
{
    public class MainMenuSaveEntryUI : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private TMP_Text saveNameText;
        [SerializeField] private TMP_Text timestampText;
        [SerializeField] private TMP_Text detailsText;
        [SerializeField] private Button selectButton;
        [SerializeField] private RawImage screenshotImage;
        [SerializeField] private GameObject corruptedIndicator;
        
        [SerializeField] private GameObject previewPlaceholder;
        private Texture2D _preview;

        public void Initialize(SaveGameInfo saveInfo, UnityAction onSelectCall)
        {
            saveNameText.text = GetDisplayName(saveInfo.saveName);
            timestampText.text = System.DateTime.TryParseExact(saveInfo.timestamp, "yyyy-MM-dd HH:mm:ss",
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None,
                out var date) ? date.ToString("dd.MM.yyyy   HH:mm") : saveInfo.timestamp;

            detailsText.text = LocalizationManager.LocalizationManager.Instance
                .GetString("save-entry_player-level-label", saveInfo.playerLevel.ToString());
            detailsText.gameObject.SetActive(!saveInfo.isCorrupted);
            corruptedIndicator.SetActive(saveInfo.isCorrupted);
            selectButton.interactable = !saveInfo.isCorrupted;
            selectButton.onClick.AddListener(onSelectCall);

            if (!string.IsNullOrEmpty(saveInfo.screenshotData))
                _preview = SaveManager.Instance.LoadScreenshotFromBase64(saveInfo.screenshotData);

            screenshotImage.texture = _preview;
            screenshotImage.gameObject.SetActive(_preview != null);
            previewPlaceholder.SetActive(_preview == null);
        }

        private void OnDestroy()
        {
            if (_preview != null) Destroy(_preview);
        }

        internal static string GetDisplayName(string saveName)
        {
            if (saveName == "autosave") return LocalizationManager.LocalizationManager.Instance.GetString("save_autosave");
            if (saveName == "quicksave") return LocalizationManager.LocalizationManager.Instance.GetString("save_quicksave");
            if (saveName.StartsWith("manual_"))
            {
                // Manual files end with a timestamp that is already displayed separately.
                var label = System.Text.RegularExpressions.Regex.Replace(
                    saveName.Substring("manual_".Length), @"^\d{8}_\d{6}$|_\d{8}_\d{6}$", "");
                return string.IsNullOrWhiteSpace(label)
                    ? LocalizationManager.LocalizationManager.Instance.GetString("save_manual")
                    : label.Replace('_', ' ');
            }
            return saveName;
        }
    }
}