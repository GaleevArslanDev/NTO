using UnityEngine;
using TMPro;

public class StartTutorialMenu : MonoBehaviour
{
    [SerializeField] private GameObject tutorialPanel;
    [SerializeField] private TextMeshProUGUI tutorialText;
    [SerializeField] private string localizationKey = "tutorial_controls";
    [SerializeField] private bool showOnlyOnce = true;
    [SerializeField] private KeyCode closeKey1 = KeyCode.Escape;
    [SerializeField] private KeyCode closeKey2 = KeyCode.E;

    [SerializeField] private bool pauseGameWhenOpen = true;

    private bool hasBeenShown = false;
    private bool isActive = false;

    public static bool IsOpen { get; private set; }
    public static int ClosedFrame { get; private set; } = -1;

    private void Awake()
    {
        if (tutorialPanel) tutorialPanel.SetActive(false);
    }

    public void ShowForNewGame()
    {
        hasBeenShown = showOnlyOnce && PlayerPrefs.GetInt("TutorialShown", 0) == 1;
        if (!hasBeenShown) ShowTutorial();
    }

    void Update()
    {
        if (isActive && (Input.GetKeyDown(closeKey1) || Input.GetKeyDown(closeKey2) || Input.GetKeyDown(KeyCode.Tab)))
        {
            HideTutorial();
        }
    }

    void ShowTutorial()
    {
        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(true);
            isActive = IsOpen = true;

            LoadTutorialText();

            if (pauseGameWhenOpen)
            {
                Time.timeScale = 0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (showOnlyOnce)
            {
                PlayerPrefs.SetInt("TutorialShown", 1);
                PlayerPrefs.Save();
            }
        }
    }

    private void LoadTutorialText()
    {
        if (tutorialText == null) return;
        var localization = LocalizationManager.LocalizationManager.Instance;
        if (localization == null) return;
        tutorialText.text = localization.GetString(localizationKey);
    }

    public void HideTutorial()
    {
        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(false);
            if (!isActive) return;
            ClosedFrame = Time.frameCount;
            isActive = IsOpen = false;

            if (pauseGameWhenOpen)
            {
                Time.timeScale = 1f;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }

    public void ForceShowTutorial()
    {
        ShowTutorial();
    }

    public void ResetTutorial()
    {
        PlayerPrefs.DeleteKey("TutorialShown");
        hasBeenShown = false;
    }

    void OnDestroy()
    {
        if (isActive) IsOpen = false;
        if (isActive && pauseGameWhenOpen)
        {
            Time.timeScale = 1f;
        }
    }
}