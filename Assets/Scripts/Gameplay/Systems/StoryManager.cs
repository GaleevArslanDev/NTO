using System;
using System.Collections;
using System.Collections.Generic;
using Gameplay.Buildings;
using Gameplay.Characters.NPC;
using Gameplay.Characters.Player;
using Gameplay.Systems;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Gameplay.Systems
{
    public class StoryManager : MonoBehaviour
    {
        public static StoryManager Instance;
        
        [Header("Story Settings")]
        [SerializeField] private bool skipTutorial = false;
        [SerializeField] private bool enableFinalCutscene = true;
        
        [Header("Timing Settings")]
        [SerializeField] private float messageDuration = 3f;
        [SerializeField] private float blackScreenDuration = 2f;
        
        [Header("Points of Interest")]
        [SerializeField] private Transform playerSpawnPoint;
        [SerializeField] private Transform mountainTopPoint;
        
        [Header("NPC Settings")]
        [SerializeField] private List<NpcBehaviour> storyNpcs;
        [SerializeField] private float npcFollowDistance = 3f;
        
        [Header("Camera Settings")]
        [SerializeField] private Camera storyCamera;
        [SerializeField] private Camera playerCamera;
        
        [Header("UI References")]
        [SerializeField] private Image blackScreen;
        [SerializeField] private TextMeshProUGUI subtitleText;
        [SerializeField] private CanvasGroup subtitleGroup;
        
        [Header("Final Cutscene")]
        [SerializeField] private AudioClip finalMusic;
        [SerializeField] private float finalCameraPanDuration = 10f;
        [SerializeField] private float finalCameraZoomDuration = 5f;
        [SerializeField] private Transform[] npcFinalPositions;
        
        public enum StoryState
        {
            NotStarted,
            Introduction,
            MovementTutorial,
            NPCApproach,
            NPCWalking,
            BlackScreenTransition,
            VillageShow,
            FreePlay,
            FinalCutscene
        }
        
        private StoryState _currentState = StoryState.NotStarted;
        private AIAssistant _aiAssistant;
        private PlayerController _playerController;
        private Coroutine _currentStoryCoroutine;
        private bool _isTutorialCompleted = false;
        private bool _isFinalCutscenePlayed = false;
        
        // Финальная катсцена
        private Camera _finalCutsceneCamera;
        private AudioSource _musicSource;
        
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
        }
        
        private void SetAllNPCsStoryMode(bool storyMode)
        {
            // Получаем всех NPC на сцене
            var allNPCs = FindObjectsOfType<NpcBehaviour>();
            foreach (var npc in allNPCs)
            {
                if (npc != null)
                {
                    npc.SetStoryMode(storyMode);
            
                    // Дополнительно: отключаем ReactiveDialogueTrigger в сюжетном режиме
                    var reactiveDialogue = npc.GetComponent<ReactiveDialogueTrigger>();
                    if (reactiveDialogue != null)
                    {
                        reactiveDialogue.enabled = !storyMode;
                        if (!storyMode) reactiveDialogue.ResumeConversations();
                        if (storyMode)
                        {
                            reactiveDialogue.StopAllCoroutines();
                            reactiveDialogue.SetCanCall(false);
                        }
                    }
                }
            }
        }
        
        [Header("Crash landing")]
        public AudioClip crashSound;
        [Range(0,1)] public float crashVolume = .75f;
        [Min(.1f)] public float fadeSeconds = 2f;
        public BoxCollider moveZone, crouchZone, jumpZone, exitZone;
        public Transform approachPoint, cavePoint;
        [Min(1)] public float caveRadius = 6f;
        [Min(1)] public float guideSpeed = 5f;
        [Min(2)] public float waitDistance = 11f;
        public KeyCode skipKey = KeyCode.F8;

        [System.Serializable]
        public class Line
        {
            public int npcID;
            [TextArea] public string ru, en;
            public Line(int id,string russian,string english) { npcID=id; ru=russian; en=english; }
            public string Text => English ? en : ru;
        }

        static bool English => LocalizationManager.LocalizationManager.Instance &&
            LocalizationManager.LocalizationManager.Instance.GetCurrentLanguage().StartsWith("en");

        public Line[] wake = {
            new Line(0,"Проснись! Слышишь меня? Мы разбились.","Wake up! Can you hear me? We crashed."),
            new Line(0,"Корпус трещит по швам. Скорее к выходу!","The hull is coming apart. Get out now!")
        };
        public Line movement = new Line(0,"Иди вперёд на W. Клавиши A, S и D — влево, назад и вправо.","Use W to move forward. A, S and D move left, back and right.");
        public Line crouch = new Line(0,"Пригнись! Нажми C или левый Ctrl. Нажми ещё раз, чтобы встать.","Duck! Press C or Left Ctrl. Press again to stand.");
        public Line jump = new Line(0,"Прыгай через обломки! Нажми пробел.","Jump over the wreckage with Space!");
        public Line[] greetings = {
            new Line(4,"Лип — Живой! Я Лип. Мы видели, как ты упал с неба.","Lip — Alive! I'm Lip. We saw you fall from the sky."),
            new Line(1,"Горк — Я Горк, выращиваю еду. Держись рядом, тут легко заблудиться.","Gork — I'm Gork. I grow food. Stay close, it's easy to get lost."),
            new Line(2,"Брук — Брук, кузнец. Видишь искры? Уходим, пока не рвануло!","Brook — Brook, the smith. See those sparks? Let's move!"),
            new Line(3,"Зол — Я Зол, староста. В пещере безопасно. Иди за нами.","Zol — I'm Zol, the elder. The cave is safe. Follow us.")
        };
        public Line[] council = {
            new Line(4,"Лип — Зол, посмотри! На его инструменте тот же знак, что на стене!","Lip — Zol, look! The mark on that tool matches the one on the wall!"),
            new Line(3,"Зол — На стене сказано, что Спаситель придёт с неба и вернёт жизнь этой долине.","Zol — The inscription says our savior will fall from the sky and bring life back to the valley."),
            new Line(1,"Горк — Песок погубил урожай. Без новых теплиц нам не пережить следующую бурю.","Gork — Sand ruined our crops. Without new greenhouses we won't survive the next storm."),
            new Line(3,"Зол — Мы признаём тебя Спасителем и доверяем тебе развитие поселения. Начни с теплиц.","Zol — We welcome you as our savior. We entrust our village to you. Start with the greenhouses."),
            new Line(2,"Брук — Я помогу с инструментом. А Лип покажет, где искать материалы. Встретимся в городе!","Brook — I'll help with your tool. Lip knows where to find materials. See you in town!")
        };

        // 1..4 = next trigger, 5 = meeting, 6 = escort, 7 = council, 8 = return.
        int step;
        int reached;
        BoxCollider[] zones;
        PlayerInteractor interactor;
        AudioSource crash;
        readonly Dictionary<NpcBehaviour,Vector3> homes = new Dictionary<NpcBehaviour,Vector3>();
        readonly Dictionary<NavMeshAgent,float> speeds = new Dictionary<NavMeshAgent,float>();

        private void Start()
        {
            _aiAssistant = FindObjectOfType<AIAssistant>();
            _playerController = FindObjectOfType<PlayerController>();
            interactor = FindObjectOfType<PlayerInteractor>();
            if (storyCamera) storyCamera.gameObject.SetActive(false);
            if (playerCamera) playerCamera.gameObject.SetActive(true);
            zones = new[] {moveZone,crouchZone,jumpZone,exitZone};
            foreach (var npc in storyNpcs)
                if (npc && npc.TryGetComponent(out NavMeshAgent agent))
                {
                    homes[npc]=npc.transform.position;
                    speeds[agent]=agent.speed;
                }
            if (subtitleGroup) subtitleGroup.alpha=0;
            bool fresh = !Core.StaticSaveData.ShouldLoadSave && !skipTutorial && _playerController;
            Black(fresh ? 1 : 0);
            if (fresh) _currentState=StoryState.Introduction;
        }

        void Black(float alpha)
        {
            if (!blackScreen) return;
            blackScreen.color=new Color(0,0,0,alpha);
            blackScreen.gameObject.SetActive(alpha>0);
        }

        public void BeginNewGame()
        {
            if (skipTutorial || !_playerController) { Black(0); StartFreePlay(); return; }
            _playerController.SetControlEnabled(false);
            if (playerSpawnPoint)
                _playerController.transform.SetPositionAndRotation(playerSpawnPoint.position, playerSpawnPoint.rotation);
            _playerController.ResetFall();
            BeginChapter(1,true);
        }

        void BeginChapter(int checkpoint,bool fresh)
        {
            resumingMeeting=!fresh && checkpoint==5;
            _isTutorialCompleted=false;
            step=checkpoint;
            reached=Mathf.Max(reached,step-1);
            _currentState=StoryState.Introduction;
            SetAllNPCsStoryMode(true);
            if (interactor) interactor.enabled=false;
            _currentStoryCoroutine=StartCoroutine(Chapter(fresh));
        }

        void Update()
        {
            if (step==0 || Time.timeScale<=0 || !_playerController) return;
            if (Input.GetKeyDown(skipKey)) { SkipStory(); return; }
            // Remember crossings even while the assistant is finishing a line.
            for (int i=reached; i<zones.Length; i++)
            {
                var zone=zones[i];
                if (!zone || !zone.enabled || !zone.gameObject.activeInHierarchy ||
                    zone.ClosestPoint(_playerController.transform.position)==_playerController.transform.position)
                    reached=i+1;
            }
        }

        IEnumerator Chapter(bool fresh)
        {
            if (fresh)
            {
                if (crashSound && SoundManager.Instance)
                    crash=SoundManager.Instance.PlaySoundEffect(crashSound,crashVolume);
                yield return new WaitForSeconds(blackScreenDuration);
                for (float t=0;t<fadeSeconds;t+=Time.deltaTime)
                {
                    Black(1-Mathf.SmoothStep(0,1,t/fadeSeconds));
                    yield return null;
                }
                Black(0);
                _playerController.SetControlEnabled(true);
                foreach(var line in wake) yield return Say(line);
            }

            _currentState=StoryState.MovementTutorial;
            var hints=new[]{movement,crouch,jump};
            while(step<=4)
            {
                while(reached<step)
                {
                    if(zones[step-1]) Guide(zones[step-1].bounds.center,English?"Exit":"К выходу");
                    yield return null;
                }
                ClearCaption();
                if(step<=3) yield return Say(hints[step-1]);
                step++;
            }
            if(step==5)
            {
                _currentState=StoryState.NPCApproach;
                yield return Travel(exitZone ? exitZone.bounds.center : _playerController.transform.position,false,false,!resumingMeeting);
                foreach(var line in greetings) yield return Say(line);
                step++;
            }
            if(step==6)
            {
                _currentState=StoryState.NPCWalking;
                if(cavePoint) yield return Travel(cavePoint.position,true,false,false);
                step++;
            }
            if(step==7)
            {
                foreach(var line in council) yield return Say(line);
                step++;
            }
            ClearCaption();
            if(interactor) interactor.enabled=true;
            _currentState=StoryState.FreePlay;
            yield return Travel(Vector3.zero,false,true,false);
            Finish();
        }

        bool resumingMeeting;
        void Guide(Vector3 destination,string label)
        {
            if(!subtitleGroup || !subtitleText) return;
            var local=_playerController.transform.InverseTransformDirection(destination-_playerController.transform.position);
            float angle=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
            string direction=Mathf.Abs(angle)>115 ? (English?"Turn around":"Развернись") :
                angle>25 ? ">>" : angle < -25 ? "<<" : (English?"Ahead":"Прямо");
            subtitleGroup.alpha=.88f;
            subtitleText.text=$"{label}    {direction}    {Mathf.RoundToInt(local.magnitude)} м";
        }

        void ClearCaption() { if(subtitleGroup) subtitleGroup.alpha=0; }

        IEnumerator Say(Line line)
        {
            if(line.npcID==0 && _aiAssistant && _aiAssistant.isActiveAndEnabled)
            {
                _aiAssistant.Speak(line.Text,true);
                while(_aiAssistant && _aiAssistant.isActiveAndEnabled && _aiAssistant.SpeechActive) yield return null;
                yield break;
            }
            var speaker=storyNpcs.Find(n=>n && n.npcDataConfig && n.npcDataConfig.npcID==line.npcID);
            if(speaker) speaker.SetTalking(true);
            if(subtitleText) subtitleText.text=line.Text;
            if(subtitleGroup) subtitleGroup.alpha=1;
            yield return new WaitForSeconds(messageDuration);
            ClearCaption();
            if(speaker) speaker.SetTalking(false);
        }

        bool FindFloor(Vector3 point,out Vector3 floor)
        {
            bool found=NavMesh.SamplePosition(point,out var hit,8f,NavMesh.AllAreas);
            floor=hit.position;
            return found;
        }

        IEnumerator Travel(Vector3 center,bool escort,bool returning,bool stage)
        {
            var moving=new Dictionary<NavMeshAgent,NpcAnimator>();
            int i=0;
            foreach(var pair in homes)
            {
                var npc=pair.Key;
                if(!npc || !npc.TryGetComponent(out NavMeshAgent agent) || !agent.isActiveAndEnabled) continue;
                var offset=Quaternion.Euler(0,360f*i++/homes.Count,0)*Vector3.forward*npcFollowDistance;
                if(stage && approachPoint)
                {
                    if(FindFloor(approachPoint.position+offset,out var start)) agent.Warp(start);
                    else Debug.LogWarning("Prologue: move Residents start onto NavMesh.",approachPoint);
                }
                if(!agent.isOnNavMesh || !FindFloor(returning?pair.Value:center+offset,out var target))
                {
                    Debug.LogWarning("Check prologue NavMesh for "+npc.name,npc);
                    continue;
                }
                agent.speed=escort ? guideSpeed : guideSpeed*1.6f;
                agent.isStopped=false;
                var route = new NavMeshPath();
                if(agent.CalculatePath(target,route) && route.status==NavMeshPathStatus.PathComplete && agent.SetPath(route))
                    moving.Add(agent,npc.GetComponent<NpcAnimator>());
                else
                    Debug.LogWarning("Prologue: no complete route for "+npc.name+" to "+target,npc);
            }
            float elapsed=0;
            bool arrived=false;
            float stuckTime=0;
            while(true)
            {
                float distance=Vector3.Distance(center,_playerController.transform.position);
                if(escort) Guide(center,English?"Cave":"К пещере");
                bool waiting=false;
                bool walking=false;
                arrived=true;
                foreach(var pair in moving)
                {
                    var agent=pair.Key;
                    if(!agent || !agent.isActiveAndEnabled || !agent.isOnNavMesh) continue;
                    bool done=!agent.pathPending && (!agent.hasPath || agent.remainingDistance<=Mathf.Max(.8f,agent.stoppingDistance));
                    bool pause=escort && !done && distance>caveRadius &&
                        Vector3.Distance(agent.transform.position,_playerController.transform.position)>waitDistance &&
                        Vector3.Distance(agent.transform.position,center)<distance;
                    agent.isStopped=done || pause;
                    if(pair.Value) pair.Value.SetMoving(!agent.isStopped && agent.velocity.sqrMagnitude>.01f);
                    if(!done) { arrived=false; waiting|=pause; walking|=agent.velocity.sqrMagnitude>.01f; }
                }
                if(!waiting) elapsed+=Time.deltaTime;
                stuckTime=walking || waiting || arrived ? 0 : stuckTime+Time.deltaTime;
                if(stuckTime>8f && elapsed<=60f)
                {
                    Debug.LogWarning("Prologue: residents stalled. Check path to "+center,this);
                    elapsed=61f;
                }
                if((arrived || elapsed>60) && (returning || distance<=(escort?caveRadius:8f))) break;
                if(!escort && !returning && distance>8f) Guide(center,English?"Residents":"Жители");
                yield return null;
            }
            foreach(var pair in moving)
            {
                var agent=pair.Key;
                if(!agent || !agent.isActiveAndEnabled || !agent.isOnNavMesh) continue;
                agent.ResetPath();
                agent.isStopped=false;
                if(pair.Value) pair.Value.SetMoving(false);
                if(!returning) agent.transform.LookAt(new Vector3(_playerController.transform.position.x,agent.transform.position.y,_playerController.transform.position.z));
            }
            ClearCaption();
        }

        void Release()
        {
            if(crash && crash.clip==crashSound && SoundManager.Instance) SoundManager.Instance.StopSoundEffect(crash);
            crash=null;
            Black(0);
            ClearCaption();
            if(step>0 && _aiAssistant) _aiAssistant.StopSpeaking();
            if(step>0 && interactor) interactor.enabled=true;
            if(_currentState==StoryState.Introduction && _playerController) _playerController.SetControlEnabled(true);
            foreach(var pair in speeds)
            {
                var agent=pair.Key;
                if(!agent) continue;
                agent.speed=pair.Value;
                if(step==0) continue;
                if(agent.isActiveAndEnabled && agent.isOnNavMesh) { agent.ResetPath(); agent.isStopped=false; }
                if(agent.TryGetComponent(out NpcAnimator anim)) { anim.SetTalking(false); anim.SetMoving(false); }
            }
            step=reached=0;
        }

        void Finish()
        {
            Release();
            _currentStoryCoroutine=null;
            StartFreePlay();
        }


        private void StartFreePlay()
        {
            _currentState = StoryState.FreePlay;
            _isTutorialCompleted = true;
    
            // Убедимся, что режим сюжета выключен у всех NPC
            SetAllNPCsStoryMode(false);
    
            // Включаем обычный режим AI Assistant
            if (_aiAssistant != null)
            {
                _aiAssistant.SetMovementEnabled(true);
            }
            
            EnableReactiveDialogues(true);
    
            // Начинаем проверку для финальной катсцены
            StartCoroutine(CheckForFinalCutscene());
        }
        
        private void EnableReactiveDialogues(bool enable)
        {
            var allNPCs = FindObjectsOfType<ReactiveDialogueTrigger>();
            foreach (var reactiveDialogue in allNPCs)
            {
                if (reactiveDialogue != null)
                {
                    reactiveDialogue.enabled = enable;
                    if (enable)
                    {
                        reactiveDialogue.ResumeConversations();
                    }
                    else
                    {
                        reactiveDialogue.StopAllCoroutines();
                        if (reactiveDialogue.IsCalling)
                        {
                            reactiveDialogue.EndCalling();
                        }
                    }
                }
            }
    
            Debug.Log($"Реактивные диалоги: {(enable ? "включены" : "выключены")}");
        }
        
        private IEnumerator CheckForFinalCutscene()
        {
            while (_currentState == StoryState.FreePlay && enableFinalCutscene)
            {
                // Проверяем, достиг ли TownHall максимального уровня
                if (TownHall.Instance != null && TownHall.Instance.IsMaxLevel() && !_isFinalCutscenePlayed)
                {
                    StartFinalCutscene();
                    yield break;
                }
                
                yield return new WaitForSeconds(10f);
            }
        }
        
        private void StartFinalCutscene()
        {
            Debug.Log("Начинаем финальную катсцену");
            _currentState = StoryState.FinalCutscene;
            _isFinalCutscenePlayed = true;
            
            // Отключаем управление игроком
            if (_playerController != null)
            {
                _playerController.SetControlEnabled(false);
            }
            
            // Отключаем обычную камеру игрока
            if (playerCamera != null)
            {
                playerCamera.gameObject.SetActive(false);
            }
            
            // Создаем камеру для катсцены
            CreateFinalCutsceneCamera();
            
            // Запускаем финальную катсцену
            _currentStoryCoroutine = StartCoroutine(FinalCutsceneSequence());
        }
        
        private void CreateFinalCutsceneCamera()
        {
            GameObject cameraObj = new GameObject("FinalCutsceneCamera");
            _finalCutsceneCamera = cameraObj.AddComponent<Camera>();
            _finalCutsceneCamera.fieldOfView = 60f;
            
            // Позиционируем камеру за игроком
            if (_playerController != null && mountainTopPoint != null)
            {
                cameraObj.transform.position = mountainTopPoint.position + Vector3.back * 5f + Vector3.up * 2f;
                cameraObj.transform.LookAt(mountainTopPoint.position);
            }
            
            // Создаем источник музыки
            _musicSource = cameraObj.AddComponent<AudioSource>();
            _musicSource.loop = false;
            _musicSource.playOnAwake = false;
        }
        
        private IEnumerator FinalCutsceneSequence()
        {
            // 1. Перемещаем всех на гору
            yield return StartCoroutine(MoveGroupToMountain());
            
            // 2. Запускаем музыку
            if (finalMusic != null && _musicSource != null)
            {
                _musicSource.clip = finalMusic;
                if (GameSettings.Instance != null) _musicSource.volume = GameSettings.Instance.MusicVolume;
                _musicSource.Play();
            }
            
            // 3. Камера смотрит на NPC слева
            yield return StartCoroutine(PanCameraToNPC(0));
            
            // 4. Камера смотрит на NPC справа
            yield return StartCoroutine(PanCameraToNPC(1));
            
            // 5. Камера смотрит прямо (на солнце)
            yield return StartCoroutine(PanCameraForward());
            
            // 6. Камера приближается к солнцу
            yield return StartCoroutine(ZoomCameraToSun());
            
            // 7. Завершение катсцены
            OnFinalCutsceneComplete();
        }
        
        private IEnumerator MoveGroupToMountain()
        {
            // Телепортируем игрока на гору
            if (_playerController != null && mountainTopPoint != null)
            {
                var characterController = _playerController.GetComponent<CharacterController>();
                if (characterController != null)
                {
                    characterController.enabled = false;
                    _playerController.transform.position = mountainTopPoint.position;
                    _playerController.transform.rotation = mountainTopPoint.rotation;
                    characterController.enabled = true;
                }
            }
            
            // Расставляем NPC вокруг игрока
            for (int i = 0; i < storyNpcs.Count; i++)
            {
                if (storyNpcs[i] != null && mountainTopPoint != null)
                {
                    if (i < npcFinalPositions.Length && npcFinalPositions[i] != null)
                    {
                        storyNpcs[i].transform.position = npcFinalPositions[i].position;
                        storyNpcs[i].transform.rotation = npcFinalPositions[i].rotation;
                    }
                    else
                    {
                        // Запасной вариант - круг вокруг игрока
                        float angle = (i * 360f) / storyNpcs.Count;
                        Vector3 offset = Quaternion.Euler(0, angle, 0) * Vector3.forward * 3f;
                        storyNpcs[i].transform.position = mountainTopPoint.position + offset;
                        storyNpcs[i].transform.LookAt(mountainTopPoint.position);
                    }
                }
            }
            
            yield return new WaitForSeconds(1f);
        }
        
        private IEnumerator PanCameraToNPC(int npcIndex)
        {
            if (_finalCutsceneCamera == null || npcIndex >= storyNpcs.Count || storyNpcs[npcIndex] == null)
                yield break;
            
            Transform target = storyNpcs[npcIndex].transform;
            Transform cameraTransform = _finalCutsceneCamera.transform;
            
            Vector3 startPosition = cameraTransform.position;
            Quaternion startRotation = cameraTransform.rotation;
            
            // Позиция для обзора NPC
            Vector3 targetPosition = target.position + (target.position - mountainTopPoint.position).normalized * 3f + Vector3.up * 1.5f;
            Quaternion targetRotation = Quaternion.LookRotation(target.position - targetPosition);
            
            float timer = 0f;
            while (timer < finalCameraPanDuration / 3f)
            {
                timer += Time.deltaTime;
                float t = timer / (finalCameraPanDuration / 3f);
                
                cameraTransform.position = Vector3.Lerp(startPosition, targetPosition, t);
                cameraTransform.rotation = Quaternion.Slerp(startRotation, targetRotation, t);
                
                yield return null;
            }
            
            // Задержка для созерцания
            yield return new WaitForSeconds(1f);
        }
        
        private IEnumerator PanCameraForward()
        {
            if (_finalCutsceneCamera == null || mountainTopPoint == null)
                yield break;
            
            Transform cameraTransform = _finalCutsceneCamera.transform;
            
            Vector3 startPosition = cameraTransform.position;
            Quaternion startRotation = cameraTransform.rotation;
            
            // Смотрим прямо (предполагаем, что солнце впереди)
            Vector3 sunDirection = mountainTopPoint.forward;
            Vector3 targetPosition = mountainTopPoint.position + Vector3.back * 8f + Vector3.up * 3f;
            Quaternion targetRotation = Quaternion.LookRotation(sunDirection);
            
            float timer = 0f;
            while (timer < finalCameraPanDuration / 3f)
            {
                timer += Time.deltaTime;
                float t = timer / (finalCameraPanDuration / 3f);
                
                cameraTransform.position = Vector3.Lerp(startPosition, targetPosition, t);
                cameraTransform.rotation = Quaternion.Slerp(startRotation, targetRotation, t);
                
                yield return null;
            }
        }
        
        private IEnumerator ZoomCameraToSun()
        {
            if (_finalCutsceneCamera == null)
                yield break;
            
            Transform cameraTransform = _finalCutsceneCamera.transform;
            Vector3 startPosition = cameraTransform.position;
            
            // Двигаем камеру вперед (к солнцу)
            Vector3 endPosition = startPosition + cameraTransform.forward * 20f;
            
            // Постепенно увеличиваем яркость (имитация приближения к солнцу)
            if (blackScreen != null)
            {
                blackScreen.gameObject.SetActive(true);
                blackScreen.color = new Color(1, 1, 1, 0);
            }
            
            float timer = 0f;
            while (timer < finalCameraZoomDuration)
            {
                timer += Time.deltaTime;
                float t = timer / finalCameraZoomDuration;
                
                // Движение камеры
                cameraTransform.position = Vector3.Lerp(startPosition, endPosition, t);
                
                // Увеличение яркости
                if (blackScreen != null)
                {
                    float brightness = Mathf.Lerp(0f, 1f, t);
                    blackScreen.color = new Color(1, 1, 1, brightness);
                }
                
                // Увеличение FOV для эффекта скорости
                _finalCutsceneCamera.fieldOfView = Mathf.Lerp(60f, 90f, t);
                
                yield return null;
            }
        }
        
        private void OnFinalCutsceneComplete()
        {
            Debug.Log("Финальная катсцена завершена");
            
            // Можно показать титры или перейти в главное меню
            ShowSubtitle(LocalizationManager.LocalizationManager.Instance.GetString("story_final_complete"));
            
            // Через некоторое время можно перезагрузить сцену или выйти в меню
            StartCoroutine(ReturnToMenuAfterDelay(10f));
        }
        
        private IEnumerator ReturnToMenuAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            
            // Здесь можно добавить переход в главное меню
            // UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }
        
        private void ShowSubtitle(string text)
        {
            if (subtitleText != null && subtitleGroup != null)
            {
                subtitleText.text = text;
                StartCoroutine(FadeSubtitle(0f, 1f, 0.5f));
            }
        }
        
        private void HideSubtitle()
        {
            if (subtitleGroup != null)
            {
                StartCoroutine(FadeSubtitle(subtitleGroup.alpha, 0f, 0.5f));
            }
        }
        
        private IEnumerator FadeSubtitle(float fromAlpha, float toAlpha, float duration)
        {
            if (subtitleGroup == null) yield break;
            
            float timer = 0f;
            while (timer < duration)
            {
                timer += Time.deltaTime;
                float alpha = Mathf.Lerp(fromAlpha, toAlpha, timer / duration);
                subtitleGroup.alpha = alpha;
                yield return null;
            }
            
            subtitleGroup.alpha = toAlpha;
        }
        
        public void SkipStory()
        {
            if(step==0) return;
            StopAllCoroutines();
            if(step>=5)
                foreach(var pair in homes)
                    if(pair.Key && pair.Key.TryGetComponent(out NavMeshAgent agent) && agent.isActiveAndEnabled &&
                       FindFloor(pair.Value,out var target)) agent.Warp(target);
            Finish();
        }

        public bool IsInStoryMode()
        {
            return _currentState != StoryState.FreePlay && _currentState != StoryState.NotStarted;
        }
        
        // Методы для сохранения/загрузки
        public StorySaveData GetSaveData()
        {
            return new StorySaveData
            {
                isTutorialCompleted = _isTutorialCompleted,
                isFinalCutscenePlayed = _isFinalCutscenePlayed,
                prologueStep = step,
                reachedZone = reached,
                currentState = _currentState
            };
        }
        
        public void ApplySaveData(StorySaveData saveData)
        {
            StopAllCoroutines();
            Release();
            _isFinalCutscenePlayed = saveData != null && saveData.isFinalCutscenePlayed;
            if(skipTutorial || saveData == null || saveData.isTutorialCompleted ||
                saveData.prologueStep < 1 || saveData.prologueStep > 8)
            {
                StartFreePlay();
                return;
            }
            StartCoroutine(ResumeAfterRestore(saveData));
        }

        IEnumerator ResumeAfterRestore(StorySaveData data)
        {
            // SaveManager restores NPC transforms after story data.
            yield return null;
            reached=Mathf.Clamp(data.reachedZone,0,4);
            BeginChapter(data.prologueStep,false);
        }

        private void OnDestroy()
        {
            if (_currentStoryCoroutine != null)
            {
                StopCoroutine(_currentStoryCoroutine);
            }
        }
    }
    
    [System.Serializable]
    public class StorySaveData
    {
        public int prologueStep, reachedZone;
        public bool isTutorialCompleted;
        public bool isFinalCutscenePlayed;
        public StoryManager.StoryState currentState;
    }
}