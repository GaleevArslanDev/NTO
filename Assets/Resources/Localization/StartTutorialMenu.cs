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

    System.Collections.IEnumerator Start()
    {
        // LocalizationManager initializes in Start, regardless of component order.
        yield return null;
        if (showOnlyOnce)
        {
            hasBeenShown = PlayerPrefs.GetInt("TutorialShown", 0) == 1;
        }

        if (!hasBeenShown || !showOnlyOnce)
        {
            ShowTutorial();
        }
        else
        {
            if (tutorialPanel != null)
                tutorialPanel.SetActive(false);
        }
    }

    void Update()
    {
        if (isActive && (Input.GetKeyDown(closeKey1) || Input.GetKeyDown(closeKey2)))
        {
            HideTutorial();
        }
    }

    void ShowTutorial()
    {
        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(true);
            isActive = true;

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
            isActive = false;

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
        if (isActive && pauseGameWhenOpen)
        {
            Time.timeScale = 1f;
        }
    }
}