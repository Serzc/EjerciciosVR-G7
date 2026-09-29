using System;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Menú de ajustes del jugador. Se abre y se cierra con el botón Y del control
/// izquierdo (la X ya la usa HandMenuSpawner) y aparece flotando frente a la cabeza.
///
/// Incluye:
///  - Slider de altura: escala el XR Origin completo (agrandar / encoger) y ajusta
///    la velocidad de caminata en proporción.
///  - Switch de movimiento: caminar (smooth) o teletransporte (blink).
///  - Switch de giro: continuo (panning) o por pasos (snap).
///  - Switch de modo fantasma (si hay un GhostMode en la escena).
///  - Slider de hora del día (si hay un DayNightController en la escena).
///
/// Todo el panel se construye por código: pongan este componente en cualquier
/// GameObject de la escena (o en un prefab) y denle Play. Las referencias se
/// buscan solas si se dejan vacías.
/// </summary>
[DisallowMultipleComponent]
public class SettingsMenu : MonoBehaviour
{
    [Header("Abrir el menú")]

    [Tooltip("Opcional. Acción propia para abrir/cerrar. Si se deja vacía se usa " +
             "el botón Y del control izquierdo.")]
    public InputActionReference toggleActionReference;

    [Tooltip("También abrir con la tecla M, para probar en el editor sin casco.")]
    public bool alsoBindKeyboard = true;

    [Tooltip("El menú empieza abierto al cargar la escena.")]
    public bool openOnStart = false;

    [Header("Posición")]

    [Tooltip("Distancia del panel frente a los ojos, en metros (a escala 1).")]
    public float distanceFromHead = 0.55f;

    [Tooltip("Cuánto más abajo que los ojos aparece el panel, en metros (a escala 1).")]
    public float heightBelowEyes = 0.12f;

    [Tooltip("Ancho y alto del panel en metros (a escala 1).")]
    public Vector2 panelSize = new Vector2(0.36f, 0.58f);

    [Header("Referencias (se buscan solas si se dejan vacías)")]

    public XROrigin xrOrigin;

    [Tooltip("ControllerInputActionManager del control izquierdo (Left Controller).")]
    public ControllerInputActionManager leftHandInput;

    [Tooltip("ControllerInputActionManager del control derecho (Right Controller).")]
    public ControllerInputActionManager rightHandInput;

    [Tooltip("El proveedor de movimiento continuo (Dynamic Move Provider en la plantilla).")]
    public ContinuousMoveProvider moveProvider;

    [Tooltip("Opcional. Si existe se agrega el switch de modo fantasma.")]
    public GhostMode ghostMode;

    [Tooltip("Opcional. Si existe se agrega el slider de hora del día.")]
    public DayNightController dayNight;

    [Header("Altura del jugador")]

    [Tooltip("Escala mínima del jugador. 0.3 = un niño pequeño / una mascota.")]
    public float minScale = 0.3f;

    [Tooltip("Escala máxima del jugador. 3 = un gigante de ~5 m.")]
    public float maxScale = 3f;

    [Tooltip("Escala con la que empieza el jugador.")]
    public float startScale = 1f;

    [Tooltip("Multiplicar la velocidad de caminata por la escala, para que un " +
             "gigante no camine a paso de hormiga.")]
    public bool scaleMoveSpeed = true;

    [Header("Blink (teletransporte)")]

    [Tooltip("Oscurecer la vista un instante al teletransportarse.")]
    public bool blinkFade = true;

    [Tooltip("Segundos que tarda en oscurecer antes del salto.")]
    public float blinkFadeOut = 0.1f;

    [Tooltip("Segundos que tarda en aclarar después del salto.")]
    public float blinkFadeIn = 0.2f;

    [Header("Aspecto")]

    public string title = "Ajustes";
    public Color panelColor = new Color(0.09f, 0.10f, 0.13f, 0.94f);
    public Color accentColor = new Color(0.20f, 0.42f, 0.78f, 1f);
    public Color offColor = new Color(0.30f, 0.32f, 0.36f, 1f);
    public Color textColor = Color.white;

    [Tooltip("Sonido al abrir el menú. Opcional.")]
    public AudioClip openSound;

    [Range(0f, 1f)]
    public float volume = 0.8f;

    // --- estado público ------------------------------------------------------

    /// <summary>Escala actual del jugador (1 = tamaño real).</summary>
    public float PlayerScale { get; private set; } = 1f;

    public bool IsOpen => _panel != null && _panel.activeSelf;

    // --- internals -----------------------------------------------------------

    const float PixelsPerMetre = 1000f;

    GameObject _panel;
    RectTransform _rowsParent;
    AudioSource _audioSource;
    InputAction _toggleAction;
    bool _ownsToggleAction;
    float _baseMoveSpeed = -1f;

    TextMeshProUGUI _heightLabel;
    Slider _heightSlider;
    TextMeshProUGUI _hourLabel;
    Slider _hourSlider;
    SwitchRow _moveSwitch;
    SwitchRow _turnSwitch;
    SwitchRow _ghostSwitch;

    // --- ciclo de vida -------------------------------------------------------

    void Awake()
    {
        FindReferences();
        SetUpAudioSource();
    }

    void Start()
    {
        // En Start y no en Awake: así los ControllerInputActionManager y el
        // move provider ya leyeron su configuración del Inspector.
        if (moveProvider != null)
            _baseMoveSpeed = moveProvider.moveSpeed;

        if (blinkFade)
            SetUpBlinkFade();

        BuildMenu();
        SetPlayerScale(startScale);
        SetOpen(openOnStart);

        if (ghostMode != null)
            ghostMode.Changed += OnGhostModeChanged;

        if (dayNight != null)
            dayNight.HourChanged += OnHourChanged;
    }

    void OnDestroy()
    {
        if (ghostMode != null)
            ghostMode.Changed -= OnGhostModeChanged;

        if (dayNight != null)
            dayNight.HourChanged -= OnHourChanged;
    }

    void OnEnable()
    {
        SetUpToggleAction();

        if (_toggleAction != null)
        {
            _toggleAction.performed += OnTogglePerformed;
            _toggleAction.Enable();
        }
    }

    void OnDisable()
    {
        if (_toggleAction == null)
            return;

        _toggleAction.performed -= OnTogglePerformed;

        if (_ownsToggleAction)
        {
            _toggleAction.Disable();
            _toggleAction.Dispose();
            _toggleAction = null;
        }
    }

    void Update()
    {
        // La altura de los ojos cambia si el jugador se agacha o se pone de pie,
        // así que el texto se refresca mientras el menú esté abierto.
        if (IsOpen)
            RefreshHeightLabel();
    }

    // --- abrir / cerrar ------------------------------------------------------

    void SetUpToggleAction()
    {
        if (_toggleAction != null)
            return;

        if (toggleActionReference != null && toggleActionReference.action != null)
        {
            _toggleAction = toggleActionReference.action;
            _ownsToggleAction = false;
            return;
        }

        // Y = secondaryButton del control izquierdo. (X = primaryButton, que ya
        // lo usa HandMenuSpawner.)
        _toggleAction = new InputAction("SettingsMenuToggle", InputActionType.Button);
        _toggleAction.AddBinding("<XRController>{LeftHand}/secondaryButton");

        if (alsoBindKeyboard)
            _toggleAction.AddBinding("<Keyboard>/m");

        _ownsToggleAction = true;
    }

    void OnTogglePerformed(InputAction.CallbackContext _) => Toggle();

    public void Toggle() => SetOpen(!IsOpen);

    public void SetOpen(bool open)
    {
        if (_panel == null)
            return;

        if (open)
        {
            PlaceInFrontOfHead();
            RefreshAll();

            if (openSound != null && !IsOpen)
                _audioSource.PlayOneShot(openSound, volume);
        }

        _panel.SetActive(open);
    }

    /// <summary>
    /// Coloca el panel frente a los ojos. El panel es hijo del XR Origin, así que
    /// después viaja con el jugador cuando camina, gira o cambia de tamaño.
    /// </summary>
    void PlaceInFrontOfHead()
    {
        var cam = GetCamera();

        if (cam == null)
            return;

        var scale = xrOrigin != null ? xrOrigin.transform.lossyScale.y : 1f;
        var up = xrOrigin != null ? xrOrigin.transform.up : Vector3.up;

        var forward = Vector3.ProjectOnPlane(cam.forward, up);

        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.ProjectOnPlane(cam.up, up);

        forward.Normalize();

        var position = cam.position + forward * (distanceFromHead * scale) - up * (heightBelowEyes * scale);

        _panel.transform.position = position;
        _panel.transform.rotation = Quaternion.LookRotation(position - cam.position, up);
    }

    // --- altura del jugador --------------------------------------------------

    /// <summary>
    /// Cambia el tamaño del jugador. El jugador no se desplaza: lo que queda
    /// fijo es el punto del piso bajo su cabeza.
    /// </summary>
    public void SetPlayerScale(float scale)
    {
        scale = Mathf.Clamp(scale, minScale, maxScale);
        PlayerScale = scale;

        if (xrOrigin != null)
        {
            var originTransform = xrOrigin.transform;
            var cam = GetCamera();

            // El XR Origin se escala desde su pivote (el centro del área de juego),
            // así que si el jugador no está parado justo ahí se correría hacia
            // afuera. Guardamos dónde está en el piso y lo devolvemos ahí.
            var hadCamera = cam != null;
            var before = hadCamera ? FloorPointUnder(cam.position) : Vector3.zero;

            originTransform.localScale = Vector3.one * scale;

            if (hadCamera)
            {
                var after = FloorPointUnder(cam.position);
                originTransform.position += before - after;
            }
        }

        ApplyMoveSpeed();

        if (_heightSlider != null)
            _heightSlider.SetValueWithoutNotify(scale);

        RefreshHeightLabel();
    }

    Vector3 FloorPointUnder(Vector3 worldPoint)
    {
        var originTransform = xrOrigin.transform;
        var local = originTransform.InverseTransformPoint(worldPoint);
        local.y = 0f;
        return originTransform.TransformPoint(local);
    }

    /// <summary>
    /// Velocidad = velocidad del Inspector × escala × multiplicador del modo fantasma.
    /// Se llama cada vez que cambia cualquiera de las tres cosas.
    /// </summary>
    public void ApplyMoveSpeed()
    {
        if (moveProvider == null || _baseMoveSpeed < 0f)
            return;

        var speed = _baseMoveSpeed;

        if (scaleMoveSpeed)
            speed *= PlayerScale;

        if (ghostMode != null && ghostMode.IsActive)
            speed *= ghostMode.speedMultiplier;

        moveProvider.moveSpeed = speed;
    }

    void RefreshHeightLabel()
    {
        if (_heightLabel == null)
            return;

        var eyes = xrOrigin != null ? xrOrigin.CameraInOriginSpaceHeight * PlayerScale : 0f;

        _heightLabel.text = eyes > 0.05f
            ? $"Altura (ojos): {eyes:0.00} m   ×{PlayerScale:0.00}"
            : $"Tamaño: ×{PlayerScale:0.00}";
    }

    // --- movimiento y giro ---------------------------------------------------

    /// <summary>true = caminar (smooth), false = teletransporte (blink).</summary>
    public void SetSmoothMotion(bool smooth)
    {
        // Solo la mano izquierda: en la plantilla la derecha siempre gira y teletransporta.
        if (leftHandInput != null)
            leftHandInput.smoothMotionEnabled = smooth;

        _moveSwitch?.Set(smooth, false);
    }

    /// <summary>true = giro continuo (panning), false = giro por pasos (snap).</summary>
    public void SetSmoothTurn(bool smooth)
    {
        if (leftHandInput != null)
            leftHandInput.smoothTurnEnabled = smooth;

        if (rightHandInput != null)
            rightHandInput.smoothTurnEnabled = smooth;

        _turnSwitch?.Set(smooth, false);
    }

    void SetUpBlinkFade()
    {
        var cam = GetCamera();

        if (cam == null || xrOrigin == null)
            return;

        var teleport = xrOrigin.GetComponentInChildren<TeleportationProvider>(true);

        if (teleport == null)
            return;

        var fade = cam.GetComponent<BlinkFade>();

        if (fade == null)
            fade = cam.gameObject.AddComponent<BlinkFade>();

        fade.fadeOutTime = blinkFadeOut;
        fade.fadeInTime = blinkFadeIn;
        fade.Attach(teleport);
    }

    // --- modo fantasma y hora ------------------------------------------------

    void OnGhostModeChanged(bool active)
    {
        _ghostSwitch?.Set(active, false);

        // El modo fantasma fuerza el movimiento continuo (volar con blink no
        // tiene sentido), así que ese switch se bloquea mientras dure.
        if (_moveSwitch != null)
        {
            _moveSwitch.Set(leftHandInput == null || leftHandInput.smoothMotionEnabled, false);
            _moveSwitch.SetInteractable(!active);
        }

        ApplyMoveSpeed();
    }

    void OnHourChanged(float hour)
    {
        if (_hourLabel == null || dayNight == null)
            return;

        _hourLabel.text = dayNight.IsTransitioning
            ? $"Hora: {DayNightController.FormatHour(hour)}  →  {DayNightController.FormatHour(dayNight.TargetHour)}"
            : $"Hora: {DayNightController.FormatHour(hour)}";
    }

    void RefreshAll()
    {
        RefreshHeightLabel();

        if (_heightSlider != null)
            _heightSlider.SetValueWithoutNotify(PlayerScale);

        if (_moveSwitch != null && leftHandInput != null)
            _moveSwitch.Set(leftHandInput.smoothMotionEnabled, false);

        if (_turnSwitch != null)
        {
            var hand = rightHandInput != null ? rightHandInput : leftHandInput;
            if (hand != null)
                _turnSwitch.Set(hand.smoothTurnEnabled, false);
        }

        if (_ghostSwitch != null)
        {
            _ghostSwitch.Set(ghostMode.IsActive, false);
            _moveSwitch?.SetInteractable(!ghostMode.IsActive);
        }

        if (_hourSlider != null)
        {
            _hourSlider.SetValueWithoutNotify(dayNight.TargetHour);
            OnHourChanged(dayNight.CurrentHour);
        }
    }

    // --- construcción del panel ----------------------------------------------

    void BuildMenu()
    {
        if (EventSystem.current == null)
        {
            Debug.LogWarning(
                $"[{name}] No hay EventSystem en la escena, así que los controles del " +
                "menú no van a responder. Agreguen uno con GameObject > XR > UI Event System.", this);
        }

        _panel = new GameObject("Settings Menu", typeof(RectTransform));

        // Hijo del XR Origin: camina, gira y se escala junto con el jugador.
        _panel.transform.SetParent(xrOrigin != null ? xrOrigin.transform : transform, false);

        var canvas = _panel.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        _panel.AddComponent<CanvasScaler>();
        _panel.AddComponent<GraphicRaycaster>();
        _panel.AddComponent<TrackedDeviceGraphicRaycaster>();

        var canvasRect = _panel.GetComponent<RectTransform>();
        canvasRect.sizeDelta = panelSize * PixelsPerMetre;
        _panel.transform.localScale = Vector3.one / PixelsPerMetre;

        _panel.AddComponent<Image>().color = panelColor;

        var rows = NewUI("Rows", _panel.transform);
        _rowsParent = rows.GetComponent<RectTransform>();
        Stretch(_rowsParent);

        var layout = rows.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(18, 18, 16, 16);
        layout.spacing = 8f;
        layout.childControlWidth = true;
        layout.childForceExpandWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = false;

        if (!string.IsNullOrEmpty(title))
            AddLabel(title, 30f, FontStyles.Bold, TextAlignmentOptions.Center);

        // Altura
        _heightLabel = AddLabel("Altura", 22f, FontStyles.Normal, TextAlignmentOptions.Left);
        _heightSlider = AddSlider(minScale, maxScale, startScale, SetPlayerScale);

        AddSpacer(6f);

        // Movimiento y giro
        var smoothMotion = leftHandInput == null || leftHandInput.smoothMotionEnabled;
        _moveSwitch = AddSwitch("Movimiento", "Caminar", "Blink", smoothMotion, SetSmoothMotion);

        var turnHand = rightHandInput != null ? rightHandInput : leftHandInput;
        var smoothTurn = turnHand != null && turnHand.smoothTurnEnabled;
        _turnSwitch = AddSwitch("Giro", "Continuo", "Snap", smoothTurn, SetSmoothTurn);

        // Modo fantasma
        if (ghostMode != null)
            _ghostSwitch = AddSwitch("Modo fantasma", "Sí", "No", ghostMode.IsActive, ghostMode.SetGhostMode);

        // Hora del día
        if (dayNight != null)
        {
            AddSpacer(6f);
            _hourLabel = AddLabel("Hora", 22f, FontStyles.Normal, TextAlignmentOptions.Left);
            _hourSlider = AddSlider(0f, 24f, dayNight.TargetHour, dayNight.SetTargetHour);
        }

        AddSpacer(6f);
        AddButton("Cerrar", offColor, () => SetOpen(false));
    }

    GameObject NewUI(string objectName, Transform parent)
    {
        var go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    static void Stretch(RectTransform rect, float left = 0f, float right = 0f, float bottom = 0f, float top = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    static void SetHeight(GameObject go, float height)
    {
        var element = go.GetComponent<LayoutElement>();

        if (element == null)
            element = go.AddComponent<LayoutElement>();

        element.minHeight = height;
        element.preferredHeight = height;
    }

    TextMeshProUGUI MakeText(Transform parent, string text, float size, FontStyles style, TextAlignmentOptions alignment)
    {
        var go = NewUI("Text", parent);
        var label = go.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.fontStyle = style;
        label.color = textColor;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        return label;
    }

    TextMeshProUGUI AddLabel(string text, float size, FontStyles style, TextAlignmentOptions alignment)
    {
        var label = MakeText(_rowsParent, text, size, style, alignment);
        SetHeight(label.gameObject, size * 1.5f);
        return label;
    }

    void AddSpacer(float height)
    {
        SetHeight(NewUI("Spacer", _rowsParent), height);
    }

    void ApplyButtonColors(Selectable selectable)
    {
        var colors = selectable.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
        colors.fadeDuration = 0.05f;
        selectable.colors = colors;
    }

    Button AddButton(string text, Color color, UnityEngine.Events.UnityAction onClick)
    {
        var go = NewUI($"Button - {text}", _rowsParent);
        SetHeight(go, 52f);

        var image = go.AddComponent<Image>();
        image.color = color;

        var button = go.AddComponent<Button>();
        button.targetGraphic = image;
        ApplyButtonColors(button);
        button.onClick.AddListener(onClick);

        var label = MakeText(go.transform, text, 22f, FontStyles.Normal, TextAlignmentOptions.Center);
        Stretch(label.rectTransform, 8f, 8f, 4f, 4f);

        return button;
    }

    Slider AddSlider(float min, float max, float value, Action<float> onChanged)
    {
        var root = NewUI("Slider", _rowsParent);
        SetHeight(root, 44f);

        var background = NewUI("Background", root.transform).GetComponent<RectTransform>();
        background.anchorMin = new Vector2(0f, 0.35f);
        background.anchorMax = new Vector2(1f, 0.65f);
        background.offsetMin = Vector2.zero;
        background.offsetMax = Vector2.zero;
        background.gameObject.AddComponent<Image>().color = offColor;

        var fillArea = NewUI("Fill Area", root.transform).GetComponent<RectTransform>();
        fillArea.anchorMin = new Vector2(0f, 0.35f);
        fillArea.anchorMax = new Vector2(1f, 0.65f);
        fillArea.offsetMin = new Vector2(5f, 0f);
        fillArea.offsetMax = new Vector2(-15f, 0f);

        var fill = NewUI("Fill", fillArea).GetComponent<RectTransform>();
        fill.sizeDelta = new Vector2(10f, 0f);
        var fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = accentColor;
        fillImage.raycastTarget = false;

        var handleArea = NewUI("Handle Slide Area", root.transform).GetComponent<RectTransform>();
        Stretch(handleArea, 14f, 14f);

        var handle = NewUI("Handle", handleArea).GetComponent<RectTransform>();
        handle.sizeDelta = new Vector2(28f, 0f);
        var handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = Color.white;

        var slider = root.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.wholeNumbers = false;
        slider.minValue = min;
        slider.maxValue = max;
        slider.SetValueWithoutNotify(value);
        ApplyButtonColors(slider);

        slider.onValueChanged.AddListener(v => onChanged(v));

        return slider;
    }

    SwitchRow AddSwitch(string label, string onText, string offText, bool initial, Action<bool> onChanged)
    {
        var row = NewUI($"Switch - {label}", _rowsParent);
        SetHeight(row, 52f);

        var h = row.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 10f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        var text = MakeText(row.transform, label, 22f, FontStyles.Normal, TextAlignmentOptions.Left);
        text.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        var pill = NewUI("Pill", row.transform);
        var pillElement = pill.AddComponent<LayoutElement>();
        pillElement.minWidth = 130f;
        pillElement.preferredWidth = 130f;

        var image = pill.AddComponent<Image>();

        var button = pill.AddComponent<Button>();
        button.targetGraphic = image;
        ApplyButtonColors(button);

        var state = MakeText(pill.transform, "", 22f, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(state.rectTransform, 6f, 6f, 2f, 2f);

        var sw = new SwitchRow(button, image, state, onText, offText, accentColor, offColor, onChanged);
        sw.Set(initial, false);
        return sw;
    }

    /// <summary>Un botón que se comporta como interruptor ON/OFF.</summary>
    sealed class SwitchRow
    {
        readonly Button _button;
        readonly Image _image;
        readonly TextMeshProUGUI _state;
        readonly string _onText;
        readonly string _offText;
        readonly Color _onColor;
        readonly Color _offColor;
        readonly Action<bool> _onChanged;

        public bool Value { get; private set; }

        public SwitchRow(Button button, Image image, TextMeshProUGUI state, string onText, string offText,
            Color onColor, Color offColor, Action<bool> onChanged)
        {
            _button = button;
            _image = image;
            _state = state;
            _onText = onText;
            _offText = offText;
            _onColor = onColor;
            _offColor = offColor;
            _onChanged = onChanged;

            _button.onClick.AddListener(() => Set(!Value, true));
        }

        public void Set(bool value, bool notify)
        {
            Value = value;
            _image.color = value ? _onColor : _offColor;
            _state.text = value ? _onText : _offText;

            if (notify)
                _onChanged?.Invoke(value);
        }

        public void SetInteractable(bool interactable) => _button.interactable = interactable;
    }

    // --- helpers -------------------------------------------------------------

    void SetUpAudioSource()
    {
        _audioSource = GetComponent<AudioSource>();

        if (_audioSource == null)
            _audioSource = gameObject.AddComponent<AudioSource>();

        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 0f;
    }

    Transform GetCamera()
    {
        if (xrOrigin != null && xrOrigin.Camera != null)
            return xrOrigin.Camera.transform;

        return Camera.main != null ? Camera.main.transform : null;
    }

    void FindReferences()
    {
        if (xrOrigin == null)
            xrOrigin = FindAnyObjectByType<XROrigin>();

        if (xrOrigin != null)
        {
            if (moveProvider == null)
                moveProvider = xrOrigin.GetComponentInChildren<ContinuousMoveProvider>(true);

            if (leftHandInput == null || rightHandInput == null)
            {
                var managers = xrOrigin.GetComponentsInChildren<ControllerInputActionManager>(true);

                foreach (var manager in managers)
                {
                    if (leftHandInput == null && IsNamed(manager.transform, "left"))
                        leftHandInput = manager;
                    else if (rightHandInput == null && IsNamed(manager.transform, "right"))
                        rightHandInput = manager;
                }

                // Si los nombres no ayudan, el primero es el izquierdo (orden de la plantilla).
                if (leftHandInput == null && managers.Length > 0)
                    leftHandInput = managers[0];

                if (rightHandInput == null && managers.Length > 1)
                    rightHandInput = managers[1];
            }
        }

        if (ghostMode == null)
            ghostMode = FindAnyObjectByType<GhostMode>();

        if (dayNight == null)
            dayNight = FindAnyObjectByType<DayNightController>();

        if (xrOrigin == null)
            Debug.LogWarning($"[{name}] No se encontró un XR Origin en la escena.", this);

        if (leftHandInput == null)
            Debug.LogWarning($"[{name}] No se encontró el ControllerInputActionManager del control " +
                             "izquierdo; los switches de movimiento y giro no harán nada.", this);
    }

    static bool IsNamed(Transform t, string word)
    {
        // Revisa el objeto y sus dos padres ("Left Controller", "Left Hand", etc.).
        for (var i = 0; i < 3 && t != null; i++, t = t.parent)
        {
            if (t.name.ToLowerInvariant().Contains(word))
                return true;
        }

        return false;
    }
}
