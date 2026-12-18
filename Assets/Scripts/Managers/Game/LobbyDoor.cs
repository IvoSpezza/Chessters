
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(Collider))]
public class LobbyDoor : NetworkBehaviour
{
    [Header("UI")]
    [SerializeField] private UIDocument _uiDocument;

    private Button _readyButton;
    private Button _startGameButton;
    private Button _copyButton;
    private Label _codeText;

    [Header("Aparición de jugadores")]
    [SerializeField] private Transform[] _spawnPoints;

    private NetworkList<ulong> _ready;

    // Solo servidor
    private readonly HashSet<ulong> _inside = new();
    private readonly List<ulong> _toRemove = new();

    // Estado local
    private bool _localInside;
    private bool _started;

    private void Awake()
    {
        _ready = new NetworkList<ulong>(
            null,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        if (!GetComponent<Collider>().isTrigger)
            Debug.LogWarning("[LobbyDoor] El Collider debe tener Is Trigger activado.", this);
    }

    private void OnEnable()
    {
        GetUiElements();
    }

    private void GetUiElements()
    {
        if (_uiDocument == null) return;

        VisualElement root = _uiDocument.rootVisualElement;

        _readyButton = root.Q<Button>("ReadyB");
        _startGameButton = root.Q<Button>("StartB");
        _copyButton = root.Q<Button>("CoppyB");
        _codeText = root.Q<Label>("SteamIdeText");
    }

    private void Start()
    {
        if (_spawnPoints == null || _spawnPoints.Length == 0)
        {
            Debug.LogWarning("[LobbyDoor] Asigná puntos de aparición.", this);
        }
        else if (SessionManager.instance != null &&
                 _spawnPoints.Length < SessionManager.instance.MaxPlayers)
        {
            Debug.LogWarning("[LobbyDoor] Hay menos puntos de aparición que plazas.", this);
        }

        UpdateCodeText();
    }

    public override void OnNetworkSpawn()
    {
        GetUiElements();

        _ready.OnListChanged += HandleReadyChanged;

        NetworkManager.OnClientConnectedCallback += HandleClientConnected;
        NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;

        _started = false;
        _localInside = false;

        SetButtons();
        RefreshUI();
        UpdateCodeText();
        if (!IsHost)
        {
            _startGameButton.style.display = DisplayStyle.None;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (_ready != null)
            _ready.OnListChanged -= HandleReadyChanged;

        if (NetworkManager != null)
        {
            NetworkManager.OnClientConnectedCallback -= HandleClientConnected;
            NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
        }

        UnsetButtons();
    }

    // ---------------------------------------------------------
    // UI
    // ---------------------------------------------------------

    private void SetButtons()
    {
        if (_readyButton != null)
        {
            _readyButton.clicked -= OnReadyClicked;
            _readyButton.clicked += OnReadyClicked;
        }

        if (_startGameButton != null)
        {
            _startGameButton.clicked -= RequestStartGame;
            _startGameButton.clicked += RequestStartGame;
        }

        if (_copyButton != null)
        {
            _copyButton.clicked -= CopyCode;
            _copyButton.clicked += CopyCode;
        }
    }

    private void UnsetButtons()
    {
        if (_readyButton != null)
            _readyButton.clicked -= OnReadyClicked;

        if (_startGameButton != null)
            _startGameButton.clicked -= RequestStartGame;

        if (_copyButton != null)
            _copyButton.clicked -= CopyCode;
    }

    private void UpdateCodeText()
    {
        if (_codeText == null) return;

        string code = SessionManager.instance != null
            ? SessionManager.instance.JoinCode
            : "";

        _codeText.text = string.IsNullOrEmpty(code)
            ? ""
            : $"Código: {code}";
    }

    private void RefreshUI()
    {
        if (!IsSpawned || NetworkManager == null) return;

        int connected = NetworkManager.ConnectedClientsIds.Count;
        int readyCount = _ready.Count;

        int minPlayers = SessionManager.instance != null
            ? SessionManager.instance.MinPlayers
            : 2;

        bool allReady =
            connected >= minPlayers &&
            connected > 0 &&
            readyCount == connected;

        // ---------------------------------
        // READY
        // ---------------------------------

        if (_readyButton != null)
        {
            bool localReady = _ready.Contains(NetworkManager.LocalClientId);

            _readyButton.text = localReady ? "Cancel Ready" : "Ready";

            _readyButton.style.opacity = _localInside ? 1f : 0.5f;

            _readyButton.SetEnabled(_localInside);
        }

        // ---------------------------------
        // START
        // ---------------------------------

        if (_startGameButton != null)
        {
            _startGameButton.text = $"{readyCount}/{connected} Start";

            _startGameButton.style.opacity = allReady ? 1f : 0.5f;

            // Solo el servidor puede iniciar la partida.
            _startGameButton.SetEnabled(IsServer && allReady && !_started);
        }
    }

    private void HandleReadyChanged(NetworkListEvent<ulong> changeEvent)
    {
        RefreshUI();
    }

    private void HandleClientConnected(ulong clientId)
    {
        RefreshUI();
    }

    private void HandleClientDisconnected(ulong clientId)
    {
        if (IsServer)
        {
            _inside.Remove(clientId);

            if (_ready.Contains(clientId))
                _ready.Remove(clientId);
        }

        RefreshUI();
    }

    // ---------------------------------------------------------
    // TRIGGERS
    // ---------------------------------------------------------

    private void OnTriggerEnter(Collider other)
    {
        if (!IsSpawned || !TryGetPlayerBody(other, out NetworkObject body))
            return;

        if (IsServer)
            _inside.Add(body.OwnerClientId);

        if (body.IsOwner)
            _localInside = true;

        RefreshUI();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsSpawned || !TryGetPlayerBody(other, out NetworkObject body))
            return;

        if (IsServer)
        {
            ulong clientId = body.OwnerClientId;

            _inside.Remove(clientId);

            // Salir de la puerta cancela Ready.
            if (_ready.Contains(clientId))
                _ready.Remove(clientId);
        }

        if (body.IsOwner)
            _localInside = false;

        RefreshUI();
    }

    private static bool TryGetPlayerBody(
        Collider other,
        out NetworkObject body)
    {
        body = other.GetComponentInParent<NetworkObject>();

        return body != null &&
               body.TryGetComponent(out PlayerMovement _);
    }

    // ---------------------------------------------------------
    // READY
    // ---------------------------------------------------------

    private void OnReadyClicked()
    {
        if (!_localInside) return;

        ToggleReadyRpc();
    }

    [Rpc(SendTo.Server)]
    private void ToggleReadyRpc(RpcParams rpcParams = default)
    {
        ulong sender = rpcParams.Receive.SenderClientId;

        // El jugador debe estar dentro de la puerta.
        if (!_inside.Contains(sender)) return;

        if (_ready.Contains(sender))
        {
            // Ya estaba listo: cancelar.
            _ready.Remove(sender);
        }
        else
        {
            // Todavía no estaba listo.
            _ready.Add(sender);
        }

        RefreshUI();
    }

    // ---------------------------------------------------------
    // START GAME
    // ---------------------------------------------------------

    private void RequestStartGame()
    {
        if (!IsServer || _started) return;

        RequestStartGameRpc();
    }

    [Rpc(SendTo.Server)]
    private void RequestStartGameRpc(RpcParams rpcParams = default)
    {
        // Solo el host puede iniciar.
        if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
            return;

        StartGame();
    }

    public void StartGame()
    {
        if (!IsServer || _started) return;

        CleanUp();

        if (!CanStartGame()) return;

        _started = true;

        SessionManager.instance.StartGame();
    }

    private bool CanStartGame()
    {
        int playerCount = NetworkManager.ConnectedClientsIds.Count;

        int minPlayers = SessionManager.instance != null
            ? SessionManager.instance.MinPlayers
            : 2;

        if (playerCount < minPlayers || _ready.Count != playerCount)
            return false;

        foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
        {
            if (!_ready.Contains(clientId))
                return false;

            if (!_inside.Contains(clientId))
                return false;
        }

        return true;
    }

    // ---------------------------------------------------------
    // SPAWNS
    // ---------------------------------------------------------

    public bool TryGetSpawnTransform(
        ulong clientId,
        out Transform spawnPoint)
    {
        spawnPoint = null;

        if (_spawnPoints == null || _spawnPoints.Length == 0)
            return false;

        int index = (int)(clientId % (ulong)_spawnPoints.Length);

        spawnPoint = _spawnPoints[index];

        return spawnPoint != null;
    }

    // ---------------------------------------------------------
    // CLEANUP
    // ---------------------------------------------------------

    private void CleanUp()
    {
        _toRemove.Clear();

        foreach (ulong id in _inside)
        {
            PlayerSoul soul = PlayerSoul.GetFor(id);

            if (soul == null || !soul.HasBody)
                _toRemove.Add(id);
        }

        foreach (ulong id in _toRemove)
            _inside.Remove(id);

        for (int i = _ready.Count - 1; i >= 0; i--)
        {
            if (!_inside.Contains(_ready[i]))
                _ready.RemoveAt(i);
        }
    }

    // ---------------------------------------------------------
    // COPY CODE
    // ---------------------------------------------------------

    private void CopyCode()
    {
        if (SessionManager.instance == null) return;

        string code = SessionManager.instance.JoinCode;

        if (!string.IsNullOrEmpty(code))
            GUIUtility.systemCopyBuffer = code;
    }
}
