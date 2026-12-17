
using Steamworks;
using System.Runtime.InteropServices.ComTypes;
using TMPro;
using UnityEngine;
using UnityEngine.UIElements;

public class UiManagerServerMenu : MonoBehaviour
{
    private UIDocument _menu;

    [Header("Botones")]
    private Button _playButt;
    private Button _optionsButt;
    private Button _extraButt;
    private Button _exitButt;

    private Button _hostButton;
    private Button _joinButton;

    [Header("Contenedores")]
    private VisualElement _playOptions;
    private VisualElement _options;
    private VisualElement _active;

    [Header("Conexión")]
    [Tooltip("SteamID del Host. Solo se utiliza en modo Steam.")]
    private TextField _idInput;

    [Header("Config")]
    private TextField _maxPlayers;

    [Header("Mensajes")]
    [SerializeField] private TMP_Text errorText;

    private SessionManager _session;

    private void OnEnable()
    {
        GetUiElements();
    }

    private void Start()
    {
        _session = SessionManager.instance;

        if (_session == null)
        {
            Debug.LogError(
                "[UiManagerServerMenu] No se encontró SessionManager."
            );
            return;
        }

        if (errorText != null)
            errorText.text = "";

        ConfigureConnectionInput();

        ButtonConecter();

        _session.OnConnectionError += ShowError;
    }

    private void OnDestroy()
    {
        ButtonDisconecter();
    }

    // =========================================================
    // CONFIGURACIÓN DE LA UI
    // =========================================================

    private void GetUiElements()
    {
        _menu = GetComponent<UIDocument>();

        VisualElement root = _menu.rootVisualElement;

        _playButt = root.Q<Button>("Playb");
        _optionsButt = root.Q<Button>("Optionsb");
        _extraButt = root.Q<Button>("Extrasb");
        _exitButt = root.Q<Button>("Exitb");

        _hostButton = root.Q<Button>("HostB");
        _joinButton = root.Q<Button>("JoinB");

        _playOptions = root.Q<VisualElement>("PlayOptions");
        _options = root.Q<VisualElement>("Options");

        HideVisualElement(_playOptions);
        HideVisualElement(_options);
    }

    private void ConfigureConnectionInput()
    {
        if (_idInput == null)
            return;

        bool isSteam = _session.CurrentNetworkMode == SessionManager.NetworkMode.Steam;

        _idInput.style.display = isSteam ? DisplayStyle.None: DisplayStyle.Flex;
    }

    // =========================================================
    // BOTONES
    // =========================================================

    private void PlayButClick()
    {
        ShowVisualElement(_playOptions);
    }

    private void OptionsButClick()
    {
        ShowVisualElement(_options);
    }

    private void ExtrasButClick()
    {
        Debug.Log("Extras");
    }

    private void ExitButClick()
    {
        Application.Quit();
    }

    private void OnHostClicked()
    {
        ClearError();

        if (_session == null)
            return;

        if (!UpdateSteamPlayerName())
            return;

        _session.StartHost();
    }

    private void OnJoinClicked()
    {
        ClearError();

        if (_session == null)
            return;

        if (!UpdateSteamPlayerName())
            return;

        if (_session.CurrentNetworkMode == SessionManager.NetworkMode.Steam)
        {
            if (_idInput == null ||
                string.IsNullOrWhiteSpace(_idInput.text))
            {
                ShowError("Ingresá el SteamID del Host.");
                return;
            }

            _session.StartClient(_idInput.text);
        }
        else
        {
            _session.StartClient();
        }
    }

    // =========================================================
    // NOMBRE DEL JUGADOR
    // =========================================================

    private bool UpdateSteamPlayerName()
    {
        if (_session.CurrentNetworkMode != SessionManager.NetworkMode.Steam)
        {
            _session.SetLocalPlayerName("Pablito");
            return true;
        }
        string steamName = SteamFriends.GetPersonaName();

        if (string.IsNullOrWhiteSpace(steamName))
        {
            ShowError("No se pudo obtener el nombre de Steam.");
            Debug.LogError(
                "[UiManagerServerMenu] No se pudo obtener el nombre de Steam."
            );
            return false;
        }

        _session.SetLocalPlayerName(steamName);

        Debug.Log($"[UiManagerServerMenu] Nombre de Steam: {steamName}");

        return true;
    }

    // =========================================================
    // CONTENEDORES
    // =========================================================

    private void ShowVisualElement(VisualElement elementToShow)
    {
        if (elementToShow == null)
            return;

        if (_active != null)
            _active.style.display = DisplayStyle.None;

        _active = elementToShow;
        _active.style.display = DisplayStyle.Flex;
    }

    private void HideVisualElement(VisualElement elementToHide)
    {
        if (elementToHide != null)
            elementToHide.style.display = DisplayStyle.None;
    }

    // =========================================================
    // MENSAJES
    // =========================================================

    private void ShowError(string message)
    {
        if (errorText != null)
            errorText.text = message;
    }

    private void ClearError()
    {
        if (errorText != null)
            errorText.text = "";
    }

    // =========================================================
    // SUSCRIPCIONES
    // =========================================================

    private void ButtonConecter()
    {
        if (_playButt != null)
            _playButt.clicked += PlayButClick;

        if (_optionsButt != null)
            _optionsButt.clicked += OptionsButClick;

        if (_extraButt != null)
            _extraButt.clicked += ExtrasButClick;

        if (_exitButt != null)
            _exitButt.clicked += ExitButClick;

        if (_hostButton != null)
            _hostButton.clicked += OnHostClicked;

        if (_joinButton != null)
            _joinButton.clicked += OnJoinClicked;
    }

    private void ButtonDisconecter()
    {
        if (_playButt != null)
            _playButt.clicked -= PlayButClick;

        if (_optionsButt != null)
            _optionsButt.clicked -= OptionsButClick;

        if (_extraButt != null)
            _extraButt.clicked -= ExtrasButClick;

        if (_exitButt != null)
            _exitButt.clicked -= ExitButClick;

        if (_hostButton != null)
            _hostButton.clicked -= OnHostClicked;

        if (_joinButton != null)
            _joinButton.clicked -= OnJoinClicked;

        if (_session != null)
            _session.OnConnectionError -= ShowError;
    }
}
