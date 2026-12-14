using System.Collections;
using Core;
using Gameplay.Characters.NPC;
using TMPro;
using UI;
using NTO.Frontier;
using UnityEngine;
using UnityEngine.UI;

namespace Gameplay.Dialogue
{
    public class DialogueUI : MonoBehaviour
    {
        public static DialogueUI Instance;
    
        [Header("Main References")]
        [SerializeField] private GameObject dialoguePanel;
        [SerializeField] private TextMeshProUGUI npcNameText;
        [SerializeField] private TextMeshProUGUI dialogueText;
        [SerializeField] private Button[] responses;
        [SerializeField] private TMP_Text bondText;
        [SerializeField] private TMP_Text outcomes;
        [SerializeField] private float choiceDelay = .24f;
        private DialogueOption[] choices;
        private float acceptAfter;
        private Coroutine fade;
        [SerializeField] private Image npcPortrait;
        [SerializeField] private Image emotionIcon;
    
        [Header("Animation Settings")]
        [SerializeField] private float typeWriterSpeed = 0.05f;
        [SerializeField] private float fadeDuration = 0.3f;
    
        [Header("Emotion Icons")]
        [SerializeField] private Sprite neutralIcon;
        [SerializeField] private Sprite happyIcon;
        [SerializeField] private Sprite sadIcon;
        [SerializeField] private Sprite angryIcon;
        [SerializeField] private Sprite surprisedIcon;
        [SerializeField] private Sprite confusedIcon;
        [SerializeField] private Sprite thoughtfulIcon;
    
        [Header("Audio")]
        [SerializeField] private AudioSource voiceSource;
    
        private CanvasGroup _canvasGroup;
        private bool _isTyping;
        private Coroutine _typingCoroutine;
    
        private void Start()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
            }
        
            for(int i=0;i<responses.Length;i++)
            {
                int slot = i;
                responses[i].onClick.AddListener(() => SelectResponse(slot));
            }
            _canvasGroup = dialoguePanel.GetComponent<CanvasGroup>();

            
            dialoguePanel.SetActive(false);

            if (DialogueManager.Instance == null) return;
            DialogueManager.Instance.OnDialogueStarted += OnDialogueStarted;
            DialogueManager.Instance.OnDialogueNodeChanged += OnDialogueNodeChanged;
            DialogueManager.Instance.OnDialogueEnded += OnDialogueEnded;
        }
    
        private void OnDialogueStarted(DialogueNode node, string npcName)
        {
            ShowDialogue();
            UpdateDialogueUI(node, npcName);
        }
    
        private void OnDialogueNodeChanged(DialogueNode node)
        {
            UpdateDialogueUI(node, DialogueManager.Instance.CurrentNpcName);
        }
    
        private void OnDialogueEnded()
        {
            // Выключаем состояние ожидания при завершении диалога
            SetNpcWaitingForResponse(false);
    
            HideDialogue();
        }
    
        public void ShowDialogue()
        {
            dialoguePanel.SetActive(true);
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(FadeIn());
    
            // Используем UIManager
            if (UIManager.Instance != null)
                UIManager.Instance.RegisterUIOpen();
        }

        public void HideDialogue()
        {
            if (fade != null) StopCoroutine(fade);
            if (_typingCoroutine != null) StopCoroutine(_typingCoroutine);
            _isTyping = false;
            fade = StartCoroutine(FadeOut());
    
            // Используем UIManager
            if (UIManager.Instance != null)
                UIManager.Instance.RegisterUIClose();
        }
    
        private IEnumerator FadeIn()
        {
            if (_canvasGroup == null) yield break;
            _canvasGroup.alpha = 0;
            while (_canvasGroup.alpha < 1)
            {
                _canvasGroup.alpha += Time.unscaledDeltaTime / fadeDuration;
                yield return null;
            }
        }
    
        private IEnumerator FadeOut()
        {
            if (_canvasGroup != null)
            {
                while (_canvasGroup.alpha > 0)
                {
                    _canvasGroup.alpha -= Time.unscaledDeltaTime / fadeDuration;
                    yield return null;
                }
            }
            dialoguePanel.SetActive(false);
        }
    
        private void UpdateDialogueUI(DialogueNode node, string npcName)
        {
            if (node == null) return;
    
            // Локализуем имя NPC
            string localizedNpcName = LocalizationManager.LocalizationManager.Instance.GetString($"npc_{npcName.ToLower()}");
            npcNameText.text = string.IsNullOrEmpty(localizedNpcName) ? npcName : localizedNpcName;
    
            SetEmotionIcon(node.emotion);

            if (_typingCoroutine != null)
                StopCoroutine(_typingCoroutine);
        
            // Используем локализованный текст
            string textToDisplay = node.GetLocalizedText();
            _typingCoroutine = StartCoroutine(TypeText(textToDisplay, node.typingSpeed));

            if (node.voiceLine != null && voiceSource != null)
            {
                voiceSource.PlayOneShot(node.voiceLine, Gameplay.Systems.SoundManager.EffectsLevel);
            }
    
            UpdateOptions();
        }
    
        private IEnumerator TypeText(string text, float speed)
        {
            _isTyping = true;
            dialogueText.text = "";
    
            var actualSpeed = speed > 0 ? speed : typeWriterSpeed;
    
            foreach (var c in text)
            {
                dialogueText.text += c;
                yield return new WaitForSecondsRealtime(actualSpeed);
            }
    
            Ready();
        }

        private void SetNpcWaitingForResponse(bool waiting)
        {
            if (DialogueManager.Instance == null || 
                DialogueManager.Instance.CurrentNpc == null) return;
    
            var npcBehaviour = DialogueManager.Instance.CurrentNpc.GetComponent<NpcBehaviour>();
            npcBehaviour?.SetWaitingForResponse(waiting);
        }

        private void SkipTyping()
        {
            if (!_isTyping || _typingCoroutine == null) return;
            StopCoroutine(_typingCoroutine);
            if (DialogueManager.Instance.CurrentNode != null)
            {
                dialogueText.text = DialogueManager.Instance.CurrentNode.GetLocalizedText();
            }
            Ready();
        }
        
        private void SetEmotionIcon(Emotion emotion)
        {
            if (emotionIcon == null) return;

            var icon = emotion switch
            {
                Emotion.Happy => happyIcon,
                Emotion.Sad => sadIcon,
                Emotion.Angry => angryIcon,
                Emotion.Surprised => surprisedIcon,
                Emotion.Confused => confusedIcon,
                Emotion.Thoughtful => thoughtfulIcon,
                _ => neutralIcon
            };

            emotionIcon.sprite = icon;
            emotionIcon.gameObject.SetActive(icon != null);
        }
    
        private void Ready()
        {
            _isTyping = false;
            acceptAfter = Time.unscaledTime + choiceDelay;
            SetNpcWaitingForResponse(true);
        }

        private void UpdateOptions()
        {
            var dm = DialogueManager.Instance;
            choices = dm.GetCurrentOptions();
            for(int i=0;i<responses.Length;i++)
            {
                var button = responses[i];
                bool visible = i < Mathf.Max(1,choices.Length);
                button.gameObject.SetActive(visible);
                if (!visible) continue;
                button.interactable = false;
                var text = button.GetComponentInChildren<TMP_Text>(true);
                if (choices.Length == 0) text.text = VillageJournal.Text("say-goodbye");
                else
                {
                    var opt = choices[i];
                    var bonus = !string.IsNullOrEmpty(opt.requiredTech);
                    text.text = $"<color=#74E8DA>{i+1:00}</color>   " +
                        (bonus ? "<color=#FFD583>"+VillageJournal.Text("v_tech")+"</color>   " : "") + opt.GetLocalizedText();
                }
            }
            var book = VillageJournal.Current;
            if (book == null || !dm.CurrentNpc) return;
            var bond = book.For(dm.CurrentNpc.npcData.npcID);
            var labels = VillageJournal.Text("v_stats").Split('·');
            bondText.text = $"{labels[0].Trim()} {bond.sympathy:+0;-0;0}     {labels[1].Trim()} {bond.trust:+0;-0;0}"+
                $"\n{labels[2].Trim()} {bond.respect:+0;-0;0}     {labels[3].Trim()} {bond.mood:+0;-0;0}";
            outcomes.text = "";
            var last = dm.LastChoice;
            if (last == null || last.effects == null) return;
            foreach (var effect in last.effects)
            {
                var hex = effect.overall < 0 ? "FF9867" : "79EACA";
                outcomes.text += $"<color=#{hex}>{VillageJournal.Text("v_name_"+effect.npc)} {effect.overall:+0;-0;0}</color>    ";
            }
        }

        private void SelectResponse(int index)
        {
            var dm = DialogueManager.Instance;
            if (!dm || !dm.IsInDialogue || _isTyping || Time.unscaledTime < acceptAfter || choices == null) return;
            if (choices.Length == 0) { dm.EndDialogue(); return; }
            if (index >= choices.Length) return;
            SetNpcWaitingForResponse(false);
            dm.SelectOption(choices[index]);
        }

        private void Update()
        {
            var dm = DialogueManager.Instance;
            if (!dm || !dm.IsInDialogue) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { dm.EndDialogue(); return; }
            if (_isTyping)
            {
                if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space)) SkipTyping();
                return;
            }
            if (Time.unscaledTime < acceptAfter || choices == null) return;
            for (int i=0;i<responses.Length;i++)
            {
                if (!responses[i].gameObject.activeSelf) continue;
                if (!responses[i].interactable && !Input.GetMouseButton(0)) responses[i].interactable = true;
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))) { SelectResponse(i); return; }
            }
        }

        private void OnDestroy()
        {
            if (DialogueManager.Instance == null) return;
            DialogueManager.Instance.OnDialogueStarted -= OnDialogueStarted;
            DialogueManager.Instance.OnDialogueNodeChanged -= OnDialogueNodeChanged;
            DialogueManager.Instance.OnDialogueEnded -= OnDialogueEnded;
        }
    }
}