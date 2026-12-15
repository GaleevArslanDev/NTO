using System;
using Core;
using Gameplay.Characters.NPC;
using Gameplay.Characters.Player;
using Gameplay.Dialogue;
using Gameplay.Items;
using Gameplay.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static NTO.Frontier.VillageJournal;

namespace NTO.Frontier
{
    public sealed class VillageHud : MonoBehaviour
    {
        public RectTransform compass, panel;
        public TMP_Text heading, title, footer;
        public TMP_Text[] ticks, rows;
        [Tooltip("Gork, Brook, Zol, Lip")] public Image[] markers;
        public Image[] droneMarkers;
        public TMP_Text droneHint;
        private readonly float[] droneX = new float[6];
        public KeyCode toggle = KeyCode.H, deliver = KeyCode.J;
        [Min(.05f)] public float slideSeconds = .28f;
        [Range(4,40)] public float tabWidth = 16;
        [Range(1,6)] public float deliveryRadius = 3;
        private readonly ReactiveDialogueTrigger[] speakers = new ReactiveDialogueTrigger[4];
        private readonly float[] positions = new float[4];
        private static readonly string[] Ru = {"РЎ","РЎР’","Р’","Р®Р’","Р®","Р®Р—","Р—","РЎР—"};
        private static readonly string[] En = {"N","NE","E","SE","S","SW","W","NW"};
        private float slide, refresh;
        private Promise selected;
        private Vector2 open;
        private int lastTick = -100;
        private bool russian;
        private VillageJournal previous;

        private void Awake()
        {
            open = panel.anchoredPosition;
            panel.gameObject.SetActive(false);
            compass.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            var book = Current;
            var cam = Camera.main;
            var player = PlayerController.Instance;
            bool play = book != null && cam && player && Time.timeScale > 0 &&
                Cursor.lockState == CursorLockMode.Locked &&
                (!StoryManager.Instance || !StoryManager.Instance.IsInStoryMode()) &&
                (!DialogueManager.Instance || !DialogueManager.Instance.IsInDialogue);
            if (compass.gameObject.activeSelf != play) compass.gameObject.SetActive(play);
            if (!play) { panel.gameObject.SetActive(false); return; }
            if (previous != book)
            {
                previous = book;
                selected = null;
                slide = book.collapsed ? 1 : 0;
                refresh = 0;
            }
            var view = cam.transform;
            DrawCompass(view);
            var quests = QuestSystem.Instance.ActiveQuests;
            bool show = book.promises.Count > 0 || quests.Count > 0 || book.noticeTime > 0;
            if (show && !panel.gameObject.activeSelf) refresh = 0;
            if (panel.gameObject.activeSelf != show) panel.gameObject.SetActive(show);
            if (!show) return;
            if (Input.GetKeyDown(toggle)) book.collapsed = !book.collapsed;
            slide = Mathf.MoveTowards(slide,book.collapsed?1:0,Time.unscaledDeltaTime/slideSeconds);
            float distance = open.x + (1-panel.pivot.x)*panel.rect.width - tabWidth;
            panel.anchoredPosition = open - Vector2.right * distance * Mathf.SmoothStep(0,1,slide);
            if (slide >= 1) return;
            if (!book.collapsed && Input.GetKeyDown(deliver))
            {
                if (selected != null && Nearby(selected,player.transform.position))
                    book.Deliver(selected,Inventory.Instance);
                refresh = 0;
            }
            if ((refresh -= Time.deltaTime) > 0) return;
            refresh = .15f;
            DrawJobs(book,player.transform.position);
        }

        private bool Nearby(Promise job, Vector3 pos)
        {
            var npc = speakers[job.npc-1];
            return npc && (npc.transform.position-pos).sqrMagnitude <= deliveryRadius*deliveryRadius;
        }

        private void DrawJobs(VillageJournal book, Vector3 pos)
        {
            selected = null;
            var quests = QuestSystem.Instance.ActiveQuests;
            int n = book.promises.Count + quests.Count;
            int visible = Mathf.Clamp(n, 1, rows.Length);
            var last = rows[visible-1].rectTransform;
            float height = -last.anchoredPosition.y + last.rect.height * last.pivot.y
                + footer.rectTransform.rect.height + 16;
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(180, height));
            int pages = Mathf.Max(1,(n+rows.Length-1)/rows.Length);
            int page = (int)(Time.time/4)%pages;
            title.text = (Russian ? "ЗАДАНИЯ" : "TASKS")+"   "+n+"    ["+toggle+"]"+(pages>1 ? $"   {page+1}/{pages}" : "");
            for (int i=0;i<rows.Length;i++)
            {
                int index = page*rows.Length+i;
                var row = rows[i];
                row.text = "";
                if (index >= n) continue;
                if (index >= book.promises.Count)
                {
                    var quest = quests[index-book.promises.Count];
                    string lip = ColorUtility.ToHtmlStringRGB(markers[3].color);
                    row.text = $"<color=#{lip}>{Text("v_name_4")}</color>   {quest.GetLocalizedTitle()}\n{Objective(quest,book)}";
                    continue;
                }
                var job = book.promises[index];
                int have = Inventory.Instance ? Inventory.Instance.GetItemCount(job.resource) : 0;
                int t = Mathf.CeilToInt(job.seconds);
                string tint = ColorUtility.ToHtmlStringRGB(markers[job.npc-1].color);
                string timeColor = t < 60 ? "FF9867" : "DDF6FF";
                bool ready = selected == null && Nearby(job,pos) && book.CanDeliver(job,have);
                if (ready) selected = job;
                string action = ready ? $"   [{deliver}]" : "";
                row.text = $"<color=#{tint}>{Text("v_name_"+job.npc)}</color>    <color=#{timeColor}>{t/60:00}:{t%60:00}</color>{action}"+
                    $"\n{Text(job.resource.ToString())}   {Mathf.Min(have,job.amount)}/{job.amount}";
            }
            footer.text = book.noticeTime>0 ? book.notice :
                book.promises.Count == 0 ? (Russian ? "[Q] Журнал заданий" : "[Q] Quest log") :
                (Russian ? $"[{deliver}] РћС‚РґР°С‚СЊ СЂСЏРґРѕРј СЃ Р¶РёС‚РµР»РµРј" : $"[{deliver}] Hand over near villager");
        }

        private static string Objective(QuestSystem.Quest quest, VillageJournal book)
        {
            switch (quest.type)
            {
                case QuestType.GatherResources when quest.requirements.Count > 0:
                    var cost = quest.requirements[0];
                    int have = Inventory.Instance ? Inventory.Instance.GetItemCount(cost.type) : 0;
                    return $"{Text(cost.type.ToString())}   {Mathf.Min(have,cost.amount)}/{cost.amount}";
                case QuestType.KillEnemies:
                    return (Russian ? "Жуки" : "Beetles") + $"   {quest.currentKills}/{quest.requiredKills}";
                case QuestType.KeepPromise:
                    return Text("v_promises") + $"   {book.delivered}/{quest.promisesRequired}";
                default:
                    return quest.GetLocalizedDescription();
            }
        }

        private void DrawDrones(Transform view,float yaw,float dx,bool ru)
        {
            if (!droneHint || droneMarkers == null) return;
            var world = FrontierWorld.Instance;
            int n=0;
            if (world)
            foreach (var drone in world.state.fleet)
            {
                if (!drone.grounded || n>=droneMarkers.Length || n>=droneX.Length) continue;
                var dir=drone.position-view.position;
                float angle=Mathf.DeltaAngle(yaw,Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg);
                float x=Mathf.Clamp(angle,-60,60)*dx;
                float step=x>0 ? -17 : 17;
                for (int j=0;j<n;j++)
                    if (Mathf.Abs(droneX[j]-x)<16) { x+=step; j=-1; }
                droneX[n]=x;
                var icon=droneMarkers[n++];
                icon.enabled=true;
                icon.color=drone.role==Role.Miner ? new Color(.2f,1,.92f) : new Color(1,.57f,.17f);
                icon.rectTransform.anchoredPosition=new Vector2(x,-39);
            }
            for (int i=n;i<droneMarkers.Length;i++) droneMarkers[i].enabled=false;
            droneHint.text=n==0 ? "" : world.NearbyDrone()!=null
                ? (ru ? "[E] Поднять дрон" : "[E] Recover drone")
                : (ru ? "Упавшие дроны   " : "Downed drones   ")+n;
        }

        private void DrawCompass(Transform view)
        {
            float yaw = view.eulerAngles.y;
            float dx = (compass.rect.width-64)/120f;
            heading.SetText("{0}В°",Mathf.RoundToInt(yaw)%360);
            int tick = Mathf.RoundToInt(yaw/15);
            bool ru = Russian;
            for (int i=0;i<ticks.Length;i++)
            {
                int j = tick+i-ticks.Length/2;
                float delta = j*15-yaw;
                var label = ticks[i];
                label.rectTransform.anchoredPosition = new Vector2(delta*dx,10);
                label.alpha = Mathf.Clamp01((60-Mathf.Abs(delta))/6);
                if (lastTick == tick && ru == russian) continue;
                int deg = (360+j*15)%360;
                label.text = deg%45==0 ? (ru?Ru:En)[deg/45] : deg.ToString();
                label.fontStyle = deg%45==0 ? FontStyles.Bold : FontStyles.Normal;
            }
            DrawDrones(view,yaw,dx,ru);
            lastTick=tick;
            russian=ru;
            for (int i=0;i<markers.Length;i++)
            {
                if (!speakers[i] && NpcManager.Instance)
                {
                    var npc = NpcManager.Instance.GetNpcByID(i+1);
                    if (npc) speakers[i] = npc.GetComponent<ReactiveDialogueTrigger>();
                }
                var trigger = speakers[i];
                var marker = markers[i];
                positions[i] = -999;
                bool ready = trigger && trigger.CanTalk;
                if (!ready) {marker.enabled=false; continue;}
                var dir = trigger.transform.position-view.position;
                float offset = Mathf.DeltaAngle(yaw,Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg);
                marker.enabled = Mathf.Abs(offset)<=60;
                if (!marker.enabled) continue;
                float x = offset*dx;
                float step = x > 0 ? -15 : 15;
                for(int j=0;j<i;j++)
                {
                    if (Mathf.Abs(positions[j]-x)>=14) continue;
                    x += step;
                    j = -1;
                }
                positions[i]=x;
                marker.rectTransform.anchoredPosition = new Vector2(x,-13);
            }
        }
    }
}
