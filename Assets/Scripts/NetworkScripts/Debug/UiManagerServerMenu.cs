
using UnityEngine;
using TMPro;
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
    [Tooltip("En modo Steam se utiliza para ingresar el SteamID del Host. En modo Local permanece oculto.")]
    private TMP_InputField ipInput;

    [Header("Jugador")]
    [Tooltip("Nombre que se mostrará sobre el personaje durante la partida.")]
    private TMP_InputField playerNameInput;

    [Header("Mensajes")]
    [Tooltip("Opcional: texto donde se muestran los errores de conexión.")]
    private TMP_Text errorText;

    private SessionManager _session;

    private void OnEnable()
    {
        GetUiElements();
    }

    private void GetUiElements()
    {
        _menu = GetComponent<UIDocument>();

        VisualElement root = _menu.rootVisualElement;

        _playButt = root.Q<Button>("Playb");
        _optionsButt = root.Q<Button>("Optionsb");
        _extraButt = root.Q<Button>("Extrasb");
        _exitButt = root.Q<Button>("Exitb");

        _playOptions = root.Q<VisualElement>("PlayOptions");
        _options = root.Q<VisualElement>("Options");
        _active = _playOptions;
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

        if (playerNameInput == null && ipInput != null)
            CreatePlayerNameInput();

        if (playerNameInput != null)
        {
            playerNameInput.characterLimit = 24;
            playerNameInput.text = _session.LocalPlayerName;
        }

        _session.OnConnectionError += ShowError;
    }

    private void OnDestroy()
    {
        ButtonDisconecter();
    }

    // =========================================================
    // CONFIGURACIÓN DE LA UI
    // =========================================================

    private void ConfigureConnectionInput()
    {
        if (ipInput == null)
            return;

        bool isSteam =
            _session.CurrentNetworkMode == SessionManager.NetworkMode.Steam;

        ipInput.gameObject.SetActive(isSteam);

        if (ipInput.placeholder is TMP_Text placeholder)
        {
            placeholder.text = isSteam
                ? "SteamID del Host"
                : "Conexión local";
        }

        ipInput.text = "";
    }

    private void CreatePlayerNameInput()
    {
        if (ipInput == null)
            return;

        GameObject inputObject = Instantiate(
            ipInput.gameObject,
            ipInput.transform.parent
        );

        inputObject.name = "Player Name Input";

        playerNameInput = inputObject.GetComponent<TMP_InputField>();

        if (playerNameInput == null)
        {
            Debug.LogError(
                "[UiManagerServerMenu] No se pudo crear el campo de nombre."
            );

            Destroy(inputObject);
            return;
        }

        playerNameInput.text = "";
        playerNameInput.characterLimit = 24;

        RectTransform inputRect =
            inputObject.GetComponent<RectTransform>();

        inputRect.anchoredPosition += new Vector2(0f, -38f);

        if (playerNameInput.placeholder is TMP_Text placeholder)
            placeholder.text = "Nombre del jugador";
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
        Debug.Log("ext");
    }
    private void ExitButClick()
    {

    }

    private void OnHostClicked()
    {
        ClearError();

        if (_session == null)
            return;

        SavePlayerName();

        _session.StartHost();
    }

    private void OnJoinClicked()
    {
        ClearError();

        if (_session == null)
            return;

        SavePlayerName();

        if (_session.CurrentNetworkMode == SessionManager.NetworkMode.Steam)
        {
            if (ipInput == null || string.IsNullOrWhiteSpace(ipInput.text))
            {
                ShowError("Ingresá el SteamID del Host.");
                return;
            }

            _session.StartClient(ipInput.text);
        }
        else
        {
            _session.StartClient();
        }
    }

    private void ShowVisualElement(VisualElement elementToShow)
    {
        _active.style.display = DisplayStyle.None;
        _active = elementToShow;
        _active.style.display = DisplayStyle.Flex;
    }

    // =========================================================
    // NOMBRE DEL JUGADOR
    // =========================================================

    private void SavePlayerName()
    {
        if (_session == null)
            return;

        _session.SetLocalPlayerName(
            playerNameInput != null
                ? playerNameInput.text
                : ""
        );
    }

    // =========================================================
    // MENSAJES Y FACILIDADES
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
            _hostButton.clicked -= OnHostClicked;

        if (_session != null)
            _session.OnConnectionError -= ShowError;
    }

}
