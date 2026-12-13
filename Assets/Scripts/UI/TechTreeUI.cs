using System.Collections.Generic;
using System.Linq;
using Data.Tech;
using Gameplay.Characters.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public class TechTreeUI : MonoBehaviour
    {
        public static TechTreeUI Instance;

        [Header("UI References")]
        public GameObject techTreePanel;
        public Transform nodesContainer;
        [SerializeField] private ScrollRect graphScroll;
        public Transform connectionsContainer;
        public GameObject nodePrefab;
        public GameObject connectionPrefab;

        [Header("Tech Trees")]
        public TechTree forgeTree;
        public TechTree farmTree;
        public TechTree generalTree;

        [Header("UI Elements")]
        public TMP_Text treeNameText;
        public TMP_Text treeDescriptionText;
        public Button forgeTab;
        public Button farmTab;
        public Button generalTab;

        [Header("Connection Settings")]
        public Color defaultConnectionColor = new(0.29f, 0.56f, 0.89f);
        public Color unlockedConnectionColor = Color.green;
        public Color lockedConnectionColor = Color.gray;
        public float connectionThickness = 6f;

        [Header("Mode Settings")]
        public GameObject upgradeModePanel;
        public TMP_Text upgradeModeText;
        public Button unlockButton;

        [Header("Input Settings")]
        public KeyCode toggleKey = KeyCode.T;

        [SerializeField] private GameObject emptyTreeMessage;
        private TechTree _vendorTree;
        private string _vendorName;
        private Coroutine _pendingConnections;

        [Header("Details Panel")]
        [SerializeField] private TechNodeDetailsPanel detailsPanel;

        private TechTree _currentTree;
        private Dictionary<string, GameObject> _nodeObjects = new();
        private Dictionary<string, UILineConnection> _connectionObjects = new();
        public bool isUIOpen;
        public bool CanPurchase(TechTree tree)
        {
            return isUIOpen && tree != null && tree == _currentTree && tree == _vendorTree;
        }
        private TechNode _selectedNode;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            techTreePanel.SetActive(false);
        }

        private void Start()
        {
            // Проверяем необходимые ссылки
            if (techTreePanel == null) Debug.LogError("TechTreePanel is not assigned!");
            if (nodesContainer == null) Debug.LogError("NodesContainer is not assigned!");
            if (connectionsContainer == null) Debug.LogError("ConnectionsContainer is not assigned!");
            if (nodePrefab == null) Debug.LogError("NodePrefab is not assigned!");
            if (connectionPrefab == null) Debug.LogError("ConnectionPrefab is not assigned!");

            // Tab events are assigned on the three scene Buttons.
        }

        public void SelectForge() => ShowTechTree(forgeTree);
        public void SelectFarm() => ShowTechTree(farmTree);
        public void SelectGeneral() => ShowTechTree(generalTree);

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey) && !isUIOpen)
            {
                ShowTechTreeForViewing();
            }

            if (isUIOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                CloseTechTree();
            }
        }

        private void ShowTechTree(TechTree tree)
        {
            if (tree == null) return;
            ClearTree();
            _currentTree = tree;
            _selectedNode = null;
            detailsPanel?.HideDetails();

            if (!isUIOpen && UIManager.Instance != null)
                UIManager.Instance.RegisterUIOpen();
            isUIOpen = true;
            techTreePanel.SetActive(true);

            // The active tab uses its own Inspector-configured disabled tint.
            forgeTab.interactable = tree != forgeTree;
            farmTab.interactable = tree != farmTree;
            generalTab.interactable = tree != generalTree;
            if (emptyTreeMessage != null)
                emptyTreeMessage.SetActive(tree.nodes == null || tree.nodes.Count == 0);

            if (upgradeModePanel != null)
                upgradeModePanel.SetActive(true);
            if (upgradeModeText != null)
            {
                var localization = LocalizationManager.LocalizationManager.Instance;
                upgradeModeText.text = CanPurchase(tree)
                    ? localization.GetString("tech-tree_upgrade-mode", _vendorName)
                    : localization.GetString("tech-tree_view-only");
            }

            if (graphScroll)
            {
                graphScroll.StopMovement();
                graphScroll.content.anchoredPosition = Vector2.zero;
                float bottom = tree.nodes.Count == 0 ? 0 : tree.nodes.Min(n => n.graphPosition.y);
                graphScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    Mathf.Max(graphScroll.viewport.rect.height, 130 - bottom));
            }
            GenerateTreeUI();
        }

        public void ShowTechTreeForViewing()
        {
            _vendorTree = null;
            _vendorName = null;
            ShowTechTree(_currentTree ?? forgeTree);
        }

        public void ShowTechTreeForNpc(TechTree tree, string npcName)
        {
            if (tree == null) return;
            _vendorTree = tree;
            _vendorName = npcName;
            ShowTechTree(tree);
        }

        private void GenerateTreeUI()
        {
            if (_currentTree == null || _currentTree.nodes == null) return;

            // Создаем узлы
            foreach (var node in _currentTree.nodes)
            {
                CreateNodeUI(node);
            }

            // Даем кадр для инициализации RectTransform узлов
            _pendingConnections = StartCoroutine(DelayedCreateConnections());
        }

        private System.Collections.IEnumerator DelayedCreateConnections()
        {
            // Ждем один кадр чтобы все узлы инициализировали свои RectTransform
            yield return null;
            _pendingConnections = null;

            // Создаем соединения
            foreach (var node in _currentTree.nodes)
            {
                CreateConnections(node);
            }

            UpdateConnectionColors();
        }

        private void CreateNodeUI(TechNode node)
        {
            if (node == null || nodePrefab == null) return;

            var nodeObj = Instantiate(nodePrefab, nodesContainer);
            if (nodeObj == null) return;

            _nodeObjects[node.nodeId] = nodeObj;

            var rect = nodeObj.GetComponent<RectTransform>();
            if (rect == null) return;

            rect.anchorMin = rect.anchorMax = new Vector2(.5f,1);
            rect.anchoredPosition = node.graphPosition;

            var nodeUI = nodeObj.GetComponent<TechNodeUI>();
            if (nodeUI == null) return;
            nodeUI.Initialize(node, _currentTree);
            nodeUI.OnNodeUnlocked += OnNodeUnlocked;
            nodeUI.OnNodeSelected += ShowNodeDetails;

            if (!CanPurchase(_currentTree))
            {
                nodeUI.SetViewMode();
            }
        }

        private void CreateConnections(TechNode node)
        {
            if (node == null || connectionPrefab == null) return;

            foreach (var prereqId in node.prerequisiteNodes.Where(prereqId => !string.IsNullOrEmpty(prereqId)))
            {
                if (_nodeObjects.ContainsKey(prereqId) && _nodeObjects.TryGetValue(node.nodeId, out var endNode))
                {
                    var startNode = _nodeObjects[prereqId];

                    if (startNode == null || endNode == null)
                    {
                        Debug.LogWarning($"Start or end node is null for connection {prereqId} -> {node.nodeId}");
                        continue;
                    }

                    var startRect = startNode.GetComponent<RectTransform>();
                    var endRect = endNode.GetComponent<RectTransform>();

                    if (startRect == null || endRect == null)
                    {
                        Debug.LogWarning($"Start or end RectTransform is null for connection {prereqId} -> {node.nodeId}");
                        continue;
                    }

                    // Создаем соединение
                    var connectionObj = Instantiate(connectionPrefab, connectionsContainer);
                    if (connectionObj == null)
                    {
                        Debug.LogError("Failed to instantiate connection prefab");
                        continue;
                    }

                    var connectionRect = connectionObj.GetComponent<RectTransform>();
                    connectionRect.anchorMin = connectionRect.anchorMax = new Vector2(.5f,1);
                    var connection = connectionObj.GetComponent<UILineConnection>();
                    if (connection == null)
                    {
                        Debug.LogError("Connection prefab doesn't have UILineConnection component");
                        Destroy(connectionObj);
                        continue;
                    }

                    connection.SetConnection(startRect, endRect, defaultConnectionColor);
                    connection.SetThickness(connectionThickness);

                    var connectionId = $"{prereqId}_{node.nodeId}";
                    _connectionObjects[connectionId] = connection;
                }
                else
                {
                    Debug.LogWarning($"Cannot find nodes for connection: {prereqId} -> {node.nodeId}");
                }
            }
        }

        private void UpdateConnectionColors()
        {
            foreach (var (connectionId, connection) in _connectionObjects)
            {
                if (connection == null || !connection.IsValid()) continue;

                var nodeIds = connectionId.Split('_');
                if (nodeIds.Length < 2) continue;
                var startNodeId = nodeIds[0];
                var endNodeId = nodeIds[1];

                var startUnlocked = IsNodeUnlocked(startNodeId);
                var endUnlocked = IsNodeUnlocked(endNodeId);

                var connectionColor = startUnlocked switch
                {
                    true when endUnlocked => unlockedConnectionColor,
                    _ => defaultConnectionColor,
                };

                connection.SetColor(connectionColor);
            }
        }

        private bool IsNodeUnlocked(string nodeId)
        {
            if (!_nodeObjects.ContainsKey(nodeId)) return false;
            var nodeUI = _nodeObjects[nodeId].GetComponent<TechNodeUI>();
            return nodeUI != null && nodeUI.IsUnlocked();
        }

        private void OnNodeUnlocked()
        {
            UpdateConnectionColors();
        }

        private void ClearTree()
        {
            if (_pendingConnections != null)
            {
                StopCoroutine(_pendingConnections);
                _pendingConnections = null;
            }

            // Отписываемся от событий
            foreach (var nodeObj in _nodeObjects.Values)
            {
                if (nodeObj == null) continue;
                var nodeUI = nodeObj.GetComponent<TechNodeUI>();
                if (nodeUI != null)
                {
                    nodeUI.OnNodeUnlocked -= OnNodeUnlocked;
                    nodeUI.OnNodeSelected -= ShowNodeDetails;
                }
                Destroy(nodeObj);
            }
            _nodeObjects.Clear();

            foreach (var connection in _connectionObjects.Values.Where(connection => connection != null && connection.gameObject != null))
            {
                Destroy(connection.gameObject);
            }
            _connectionObjects.Clear();
        }

        public void RefreshTreeUI()
        {
            ClearTree();
            GenerateTreeUI();

            // Если панель деталей открыта, обновляем её
            if (detailsPanel != null && detailsPanel.IsVisible && _currentTree != null && _selectedNode != null)
            {
                // Находим текущий узел в обновленном дереве
                var currentNode = _currentTree.nodes.Find(n => n.nodeId == _selectedNode.nodeId);
                if (currentNode != null)
                {
                    detailsPanel.ShowDetails(currentNode, _currentTree, CanPurchase(_currentTree));
                }
            }
        }

        public void ToggleTechTree()
        {
            if (isUIOpen)
            {
                CloseTechTree();
            }
            else
            {
                OpenTechTree();
            }
        }

        public void OpenTechTree()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ShowTechTreeForViewing();
        }

        public void CloseTechTree()
        {
            if (!isUIOpen) return;
            ClearTree();
            isUIOpen = false;
            _vendorTree = null;
            _vendorName = null;
            _selectedNode = null;
            techTreePanel.SetActive(false);

            if (UIManager.Instance != null)
                UIManager.Instance.RegisterUIClose();

            detailsPanel?.HideDetails();
        }

        public void ShowNodeDetails(TechNode node)
        {
            _selectedNode = node;
            if (detailsPanel != null)
            {
                detailsPanel.ShowDetails(node, _currentTree, CanPurchase(_currentTree));
            }
        }
    }
}