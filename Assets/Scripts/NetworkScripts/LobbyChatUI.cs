
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// UI local para el chat persistente (UGUI)
/// y la lista de jugadores (UI Toolkit).
/// </summary>
public class LobbyChatUI : MonoBehaviour
{
    private static LobbyChatUI _instance;

    // ---------------- UGUI: CHAT ----------------

    [Header("Chat - UGUI")]
    [SerializeField] private TMP_InputField _chatInput;
    [SerializeField] private TMP_Text _messageLog;
    [SerializeField] private UnityEngine.UI.ScrollRect _chatScrollRect;

    [SerializeField, Min(1)]
    private int _maxVisibleMessages = 40;

    // ---------------- UI TOOLKIT: JUGADORES ----------------

    [Header("Jugadores - UI Toolkit")]
    [SerializeField] private UIDocument _connectedPlayersDocument;

    private Label _playerListLabel;

    private const string PlayerListElementName = "ConectedC";

    // ---------------- ESTADO ----------------

    private readonly Queue<string> _messages = new();

    private bool _isTyping;
    private float _nextPlayerRefresh;

    private PlayerInput _localPlayerInput;

    // ---------------------------------------------------------
    // UNITY
    // ---------------------------------------------------------

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;

        if (transform.localScale == Vector3.zero)
            transform.localScale = Vector3.one;

        Canvas rootCanvas = GetComponent<Canvas>();

        if (rootCanvas != null)
            rootCanvas.sortingOrder = 100;

        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded += OnSceneLoaded;

        if (_chatInput == null)
            _chatInput = GetComponentInChildren<TMP_InputField>(true);

        if (_messageLog == null)
        {
            TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);

            foreach (TMP_Text text in texts)
            {
                if (text.name == "MassageLog" ||
                    text.name == "MessageLog")
                {
                    _messageLog = text;
                    break;
                }
            }
        }

        if (_chatScrollRect == null)
            _chatScrollRect = GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);

        ConfigureHistoryLayout();

        if (_chatInput != null)
        {
            _chatInput.gameObject.SetActive(false);
            _chatInput.onSubmit.AddListener(SubmitMessage);
        }

        GetToolkitElements();

        RefreshSceneVisibility(SceneManager.GetActiveScene().name);
    }

    private void OnEnable()
    {
        PlayerSoul.OnChatMessageReceived += AddMessage;

        GetToolkitElements();
    }

    private void OnDisable()
    {
        PlayerSoul.OnChatMessageReceived -= AddMessage;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (_chatInput != null)
            _chatInput.onSubmit.RemoveListener(SubmitMessage);

        SetTyping(false);

        if (_instance == this)
            _instance = null;
    }

    private void Update()
    {
        if (Keyboard.current != null)
        {
            if (!_isTyping && Keyboard.current.tKey.wasPressedThisFrame)
            {
                SetTyping(true);
            }
            else if (_isTyping && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SetTyping(false);
            }
            else if (_isTyping && Keyboard.current.enterKey.wasPressedThisFrame)
            {
                SubmitMessage(_chatInput != null
                    ? _chatInput.text
                    : string.Empty);
            }
        }

        if (Time.unscaledTime >= _nextPlayerRefresh)
        {
            _nextPlayerRefresh = Time.unscaledTime + 0.25f;
            RefreshPlayerList();
        }
    }

    // ---------------------------------------------------------
    // UI TOOLKIT: JUGADORES
    // ---------------------------------------------------------

    private void GetToolkitElements()
    {
        if (_connectedPlayersDocument == null)
            return;

        VisualElement root =
            _connectedPlayersDocument.rootVisualElement;

        if (root == null)
            return;

        _playerListLabel = root.Q<Label>(PlayerListElementName);

        if (_playerListLabel == null)
        {
            Debug.LogWarning(
                "[LobbyChatUI] No se encontró el Label 'ConectedC' en el UIDocument."
            );
        }
    }

    private void RefreshPlayerList()
    {
        if (_playerListLabel == null)
            GetToolkitElements();

        if (_playerListLabel == null)
            return;

        NetworkManager manager = NetworkManager.Singleton;

        if (manager == null || !manager.IsListening)
        {
            _playerListLabel.text = string.Empty;
            return;
        }

        List<ulong> clientIds =
            new List<ulong>(manager.ConnectedClientsIds);

        clientIds.Sort();

        System.Text.StringBuilder lines =
            new System.Text.StringBuilder();

        foreach (ulong clientId in clientIds)
        {
            PlayerSoul soul = PlayerSoul.GetFor(clientId);

            string playerName =
                soul != null &&
                !string.IsNullOrWhiteSpace(soul.PlayerName)
                    ? soul.PlayerName
                    : $"Jugador {clientId + 1}";

            if (lines.Length > 0)
                lines.AppendLine();

            lines.Append(playerName);
        }

        _playerListLabel.text = lines.ToString();
    }

    // ---------------------------------------------------------
    // CHAT: UGUI
    // ---------------------------------------------------------

    private void SetTyping(bool typing)
    {
        if (_chatInput == null || _isTyping == typing)
            return;

        _isTyping = typing;

        _chatInput.gameObject.SetActive(typing);

        if (typing)
        {
            CacheLocalPlayerInput();

            if (_localPlayerInput != null)
                _localPlayerInput.enabled = false;

            _chatInput.text = string.Empty;
            _chatInput.ActivateInputField();
            _chatInput.Select();
        }
        else
        {
            if (_chatInput.gameObject.activeInHierarchy)
                _chatInput.DeactivateInputField();

            _chatInput.gameObject.SetActive(false);

            if (_localPlayerInput != null)
                _localPlayerInput.enabled = true;

            _localPlayerInput = null;
        }
    }

    private void CacheLocalPlayerInput()
    {
        _localPlayerInput = null;

        PlayerSoul localSoul = PlayerSoul.Local;

        if (localSoul != null &&
            localSoul.TryGetBody(out NetworkObject body) &&
            body != null)
        {
            _localPlayerInput = body.GetComponent<PlayerInput>();
        }
    }

    private void SubmitMessage(string rawMessage)
    {
        if (!_isTyping)
            return;

        string message = (rawMessage ?? string.Empty).Trim();

        if (message.Length > 0)
        {
            if (PlayerSoul.Local != null)
            {
                PlayerSoul.Local.SendChatMessage(message);
            }
            else
            {
                Debug.LogWarning(
                    "[Chat] No se pudo enviar: el jugador local todavía no tiene PlayerSoul."
                );
            }
        }

        if (_chatInput != null)
            _chatInput.text = string.Empty;

        SetTyping(false);
    }

    private void AddMessage(string message)
    {
        if (_messageLog == null)
            return;

        _messages.Enqueue(message);

        while (_messages.Count > _maxVisibleMessages)
            _messages.Dequeue();

        _messageLog.text = string.Join("\n", _messages);

        _messageLog.ForceMeshUpdate();

        if (_chatScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();

            if (_chatScrollRect.content != null)
            {
                UnityEngine.UI.LayoutRebuilder
                    .ForceRebuildLayoutImmediate(
                        _chatScrollRect.content
                    );
            }

            _chatScrollRect.verticalNormalizedPosition = 0f;
        }
    }

    private void ConfigureHistoryLayout()
    {
        if (_messageLog == null ||
            _chatScrollRect == null ||
            _chatScrollRect.content == null)
            return;

        _chatScrollRect.horizontal = false;
        _chatScrollRect.vertical = true;

        if (_chatScrollRect.viewport != null)
        {
            RectTransform viewport = _chatScrollRect.viewport;

            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;

            UnityEngine.UI.Image viewportImage =
                viewport.GetComponent<UnityEngine.UI.Image>();

            if (viewportImage != null)
            {
                Color maskColor = viewportImage.color;
                maskColor.a = 1f;
                viewportImage.color = maskColor;
            }
        }

        RectTransform content = _chatScrollRect.content;

        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, content.sizeDelta.y);

        UnityEngine.UI.VerticalLayoutGroup layout =
            content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();

        if (layout != null)
        {
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
        }

        RectTransform textRect = _messageLog.rectTransform;

        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.anchoredPosition = Vector2.zero;
        textRect.sizeDelta = new Vector2(0f, textRect.sizeDelta.y);

        _messageLog.textWrappingMode = TextWrappingModes.Normal;
    }

    // ---------------------------------------------------------
    // ESCENAS
    // ---------------------------------------------------------

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        GetToolkitElements();
        RefreshSceneVisibility(scene.name);
    }

    private void RefreshSceneVisibility(string sceneName)
    {
        bool inLobby = sceneName == "Lobby";

        if (_playerListLabel != null)
        {
            _playerListLabel.style.display = inLobby
                ? DisplayStyle.Flex
                : DisplayStyle.None;
        }

        if (!inLobby && _isTyping)
            SetTyping(false);

        if (sceneName == "MainMenu")
        {
            Destroy(gameObject);
            return;
        }

        RefreshPlayerList();
    }
}
