using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Menú de ajustes pegado a la mano izquierda.
///
///  - Se abre y se cierra con el botón Y del control izquierdo (aparece y se
///    desvanece). En el editor también con la tecla M.
///  - Se usa con el puntero de la mano DERECHA y el gatillo. Mientras está
///    abierto, la mano izquierda no interactúa con UI (es la que lo sostiene).
///
/// Contenido:
///  - Altura (60 a 195 cm): slider continuo con silueta humana de referencia.
///    El cambio de altura se aplica cuando se suelta el gatillo sobre el slider.
///  - Locomoción: smooth walk / blink. Las dos usan el joystick izquierdo (el
///    blink apunta con el rayo de la mano izquierda y salta al destino marcado).
///  - Visión: snapping / panning.
///  - Momento del día: día / mediodía / noche (radio buttons, con fundido).
///
/// Todo el panel se arma por código. Pongan este componente en cualquier
/// GameObject y denle Play. Si no existen PlayerHeightController,
/// LocomotionModeController y DayNightController en la escena, se agregan a
/// este mismo GameObject con sus valores por defecto.
/// </summary>
[DisallowMultipleComponent]
public class SettingsMenu : MonoBehaviour
{
    [Header("Abrir el menú")]

    [Tooltip("Opcional. Acción propia para abrir/cerrar. Vacío = botón Y del control izquierdo.")]
    public InputActionReference toggleActionReference;

    [Tooltip("También abrir con la tecla M, para probar en el editor sin casco.")]
    public bool alsoBindKeyboard = true;

    public bool openOnStart = false;

    [Tooltip("Segundos que tarda en aparecer / desvanecerse.")]
    public float fadeDuration = 0.15f;

    [Header("Posición (pegado a la mano izquierda)")]

    [Tooltip("A qué va pegado. Vacío = se busca 'Left Controller' (o 'Left Hand') en el XR Origin.")]
    public Transform anchor;

    [Tooltip("Posición del panel relativa a la mano, en metros.")]
    public Vector3 localOffset = new Vector3(0.06f, 0.17f, 0.03f);

    [Tooltip("Mantener el panel mirando a los ojos del jugador.")]
    public bool faceCamera = true;

    [Tooltip("Ancho del panel en metros.")]
    public float panelWidth = 0.22f;

    [Tooltip("Solo la mano derecha puede usar el menú.")]
    public bool rightHandOnly = true;

    [Header("Controladores (se buscan / crean solos si se dejan vacíos)")]

    public XROrigin xrOrigin;
    public PlayerHeightController heightController;
    public LocomotionModeController locomotion;
    public DayNightController dayNight;

    [Header("Imágenes (opcionales)")]

    [Tooltip("Silueta humana. Sugerido: BOXOPHOBIC/Utils/Scene/Human.png.")]
    public Texture silhouetteTexture;

    [Tooltip("Sprite redondeado para fondos y botones. Sugerido: VRTemplateAssets/Sprites/UI/Round Radius 10.png.")]
    public Sprite roundedSprite;

    [Tooltip("Sprite circular para la perilla de los switches. Sugerido: VRTemplateAssets/Sprites/UI/CircleMask.png.")]
    public Sprite circleSprite;

    [Tooltip("Ícono de smooth walk. Sugerido: VRTemplateAssets/Sprites/Icons/Forward.png.")]
    public Sprite walkIcon;

    [Tooltip("Ícono de blink. Sugerido: VRTemplateAssets/Sprites/Icons/Teleport.png.")]
    public Sprite blinkIcon;

    [Tooltip("Ícono de snapping. Sugerido: VRTemplateAssets/Sprites/Icons/Rotate Right.png.")]
    public Sprite snapIcon;

    [Tooltip("Ícono de panning. Sugerido: VRTemplateAssets/Sprites/Icons/Scroll Right.png.")]
    public Sprite panIcon;

    public Sprite dayIcon;
    public Sprite noonIcon;
    public Sprite nightIcon;

    [Header("Aspecto")]

    public string title = "Ajustes";
    public Color panelColor = new Color(0.09f, 0.10f, 0.13f, 0.95f);
    public Color rowColor = new Color(0.16f, 0.17f, 0.21f, 1f);
    public Color accentColor = new Color(0.20f, 0.47f, 0.95f, 1f);
    public Color offColor = new Color(0.32f, 0.34f, 0.39f, 1f);
    public Color textColor = Color.white;
    public Color dimTextColor = new Color(1f, 1f, 1f, 0.4f);

    [Tooltip("Sonido al abrir. Opcional.")]
    public AudioClip openSound;

    [Tooltip("Sonido al aplicar un cambio. Opcional.")]
    public AudioClip confirmSound;

    [Range(0f, 1f)]
    public float volume = 0.8f;

    // --- estado --------------------------------------------------------------

    public bool IsOpen { get; private set; }

    const float CanvasWidthPx = 520f;
    const float CanvasHeightPx = 830f;

    GameObject _panel;
    CanvasGroup _group;
    RectTransform _rows;
    AudioSource _audio;
    InputAction _toggleAction;
    bool _ownsToggleAction;
    Coroutine _fadeRoutine;
    Transform _camera;

    // Altura
    Slider _heightSlider;
    TextMeshProUGUI _heightValue;
    RectTransform _currentSilhouette;
    RectTransform _previewSilhouette;
    TextMeshProUGUI _currentCaption;
    TextMeshProUGUI _previewCaption;
    float _silhouetteMaxPx;
    bool _heightDirty;
    float _lastShownHeight = -1000f;

    // Switches y radio
    TwoSidedSwitch _moveSwitch;
    TwoSidedSwitch _turnSwitch;
    readonly List<RadioOption> _timeOptions = new List<RadioOption>();

    // Interactores de la mano izquierda que se silencian mientras el menú está abierto.
    readonly List<Behaviour> _leftUIInteractors = new List<Behaviour>();
    readonly Dictionary<Behaviour, bool> _savedUIState = new Dictionary<Behaviour, bool>();

    // --- ciclo de vida -------------------------------------------------------

    void Awake()
    {
        FindReferences();

        _audio = GetComponent<AudioSource>();
        if (_audio == null)
            _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.spatialBlend = 0f;
    }

    void Start()
    {
        BuildMenu();
        HideImmediate();

        if (locomotion != null)
            locomotion.Changed += RefreshSwitches;

        if (dayNight != null)
            dayNight.Changed += OnTimeChanged;

        if (heightController != null)
            heightController.HeightChanged += OnHeightApplied;

        if (openOnStart)
            SetOpen(true);
    }

    void OnDestroy()
    {
        if (locomotion != null)
            locomotion.Changed -= RefreshSwitches;

        if (dayNight != null)
            dayNight.Changed -= OnTimeChanged;

        if (heightController != null)
            heightController.HeightChanged -= OnHeightApplied;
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
        if (IsOpen)
            RestoreLeftHandUI();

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

    void LateUpdate()
    {
        if (_panel == null || !_panel.activeSelf)
            return;

        if (faceCamera && _camera != null)
        {
            var toPanel = _panel.transform.position - _camera.position;

            if (toPanel.sqrMagnitude > 0.0001f)
                _panel.transform.rotation = Quaternion.LookRotation(toPanel, UpVector());
        }

        // La silueta "Actual" sigue la postura real (agacharse, pararse). Solo se
        // redibuja si cambió al menos 1 cm, para no reconstruir texto cada frame.
        if (!_heightDirty && heightController != null)
        {
            var current = heightController.CurrentHeightCm;

            if (Mathf.Abs(current - _lastShownHeight) >= 1f)
            {
                _heightSlider.SetValueWithoutNotify(current);
                RefreshHeightVisuals(current, false);
            }
        }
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

        // Y = secondaryButton del control izquierdo (X lo usa HandMenuSpawner).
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
        if (_panel == null || open == IsOpen)
            return;

        IsOpen = open;

        if (open)
        {
            RefreshAll();
            SilenceLeftHandUI();

            if (openSound != null)
                _audio.PlayOneShot(openSound, volume);
        }
        else
        {
            RestoreLeftHandUI();
        }

        if (_fadeRoutine != null)
            StopCoroutine(_fadeRoutine);

        _fadeRoutine = StartCoroutine(Fade(open));
    }

    IEnumerator Fade(bool open)
    {
        _panel.SetActive(true);
        _group.blocksRaycasts = open;
        _group.interactable = open;

        var baseScale = Vector3.one / PixelsPerMetre;
        var from = _group.alpha;
        var to = open ? 1f : 0f;
        var t = 0f;

        while (t < 1f)
        {
            t += fadeDuration > 0f ? Time.deltaTime / fadeDuration : 1f;
            var k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            var a = Mathf.Lerp(from, to, k);

            _group.alpha = a;
            _panel.transform.localScale = baseScale * Mathf.Lerp(0.85f, 1f, a);
            yield return null;
        }

        _group.alpha = to;
        _panel.transform.localScale = baseScale * (open ? 1f : 0.85f);

        if (!open)
            _panel.SetActive(false);

        _fadeRoutine = null;
    }

    void HideImmediate()
    {
        IsOpen = false;
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _group.interactable = false;
        _panel.SetActive(false);
    }

    float PixelsPerMetre => CanvasWidthPx / Mathf.Max(0.01f, panelWidth);

    // --- mano derecha solamente ---------------------------------------------

    void SilenceLeftHandUI()
    {
        if (!rightHandOnly)
            return;

        _savedUIState.Clear();

        foreach (var interactor in _leftUIInteractors)
        {
            if (interactor == null)
                continue;

            _savedUIState[interactor] = GetUIEnabled(interactor);
            SetUIEnabled(interactor, false);
        }
    }

    void RestoreLeftHandUI()
    {
        foreach (var pair in _savedUIState)
        {
            if (pair.Key != null)
                SetUIEnabled(pair.Key, pair.Value);
        }

        _savedUIState.Clear();
    }

    static bool GetUIEnabled(Behaviour interactor)
    {
        if (interactor is NearFarInteractor nearFar)
            return nearFar.enableUIInteraction;

        if (interactor is XRRayInteractor ray)
            return ray.enableUIInteraction;

        if (interactor is XRPokeInteractor poke)
            return poke.enableUIInteraction;

        return false;
    }

    static void SetUIEnabled(Behaviour interactor, bool value)
    {
        if (interactor is NearFarInteractor nearFar)
            nearFar.enableUIInteraction = value;
        else if (interactor is XRRayInteractor ray)
            ray.enableUIInteraction = value;
        else if (interactor is XRPokeInteractor poke)
            poke.enableUIInteraction = value;
    }

    // --- altura --------------------------------------------------------------

    void OnHeightSliderChanged(float value)
    {
        // Solo vista previa: el cambio se aplica al soltar el gatillo.
        _heightDirty = true;
        RefreshHeightVisuals(value, true);
    }

    void OnHeightSliderReleased()
    {
        if (!_heightDirty || heightController == null)
            return;

        _heightDirty = false;
        heightController.SetHeightCm(_heightSlider.value);

        if (confirmSound != null)
            _audio.PlayOneShot(confirmSound, volume);
    }

    void OnHeightApplied(float heightCm)
    {
        if (_heightSlider != null)
            _heightSlider.SetValueWithoutNotify(heightCm);

        RefreshHeightVisuals(heightCm, false);
    }

    void RefreshHeightVisuals(float sliderValue, bool previewing)
    {
        if (_heightSlider == null)
            return;

        var current = heightController != null ? heightController.CurrentHeightCm : sliderValue;
        var max = heightController != null ? heightController.maxHeightCm : 195f;
        _lastShownHeight = current;

        _heightValue.text = previewing && Mathf.Abs(sliderValue - current) >= 0.5f
            ? $"{current:0} → <b>{sliderValue:0} cm</b>"
            : $"<b>{current:0} cm</b>";

        SetSilhouetteHeight(_currentSilhouette, current / max);
        SetSilhouetteHeight(_previewSilhouette, sliderValue / max);

        _currentCaption.text = $"Actual\n{current:0}";
        _previewCaption.text = $"Nuevo\n{sliderValue:0}";

        // La silueta "Nuevo" solo se destaca mientras hay un cambio pendiente.
        var previewGraphic = _previewSilhouette.GetComponent<Graphic>();
        previewGraphic.color = previewing ? accentColor : new Color(accentColor.r, accentColor.g, accentColor.b, 0.35f);
    }

    void SetSilhouetteHeight(RectTransform silhouette, float fraction)
    {
        var h = Mathf.Clamp01(fraction) * _silhouetteMaxPx;
        silhouette.sizeDelta = new Vector2(h * 0.5f, h);
    }

    // --- switches y radio ----------------------------------------------------

    void RefreshSwitches()
    {
        if (locomotion == null)
            return;

        _moveSwitch?.Show(locomotion.SmoothWalk);
        _turnSwitch?.Show(locomotion.SmoothTurn);
    }

    void OnTimeChanged(TimeOfDay time)
    {
        foreach (var option in _timeOptions)
            option.Show(option.Value == time);
    }

    void OnTimeOptionClicked(TimeOfDay time)
    {
        if (dayNight == null || dayNight.IsTransitioning || dayNight.Current == time)
            return;

        // Se marca de inmediato; la luz cambia detrás del fundido.
        foreach (var option in _timeOptions)
            option.Show(option.Value == time);

        dayNight.SetTimeOfDay(time);
    }

    void RefreshAll()
    {
        if (heightController != null && _heightSlider != null)
        {
            _heightDirty = false;
            _heightSlider.SetValueWithoutNotify(heightController.CurrentHeightCm);
            RefreshHeightVisuals(heightController.CurrentHeightCm, false);
        }

        RefreshSwitches();

        if (dayNight != null)
            OnTimeChanged(dayNight.Current);
    }

    // --- construcción del panel ----------------------------------------------

    void BuildMenu()
    {
        if (EventSystem.current == null)
        {
            Debug.LogWarning($"[{name}] No hay EventSystem en la escena: el menú no va a responder. " +
                             "Agreguen uno con GameObject > XR > UI Event System.", this);
        }

        _panel = new GameObject("Settings Menu", typeof(RectTransform));
        _panel.transform.SetParent(anchor != null ? anchor : transform, false);
        _panel.transform.localPosition = localOffset;
        _panel.transform.localRotation = Quaternion.identity;
        _panel.transform.localScale = Vector3.one / PixelsPerMetre;

        var canvas = _panel.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        _panel.AddComponent<CanvasScaler>();
        _panel.AddComponent<GraphicRaycaster>();
        _panel.AddComponent<TrackedDeviceGraphicRaycaster>();
        _group = _panel.AddComponent<CanvasGroup>();

        _panel.GetComponent<RectTransform>().sizeDelta = new Vector2(CanvasWidthPx, CanvasHeightPx);
        MakeImage(_panel, panelColor);

        var rows = NewUI("Rows", _panel.transform);
        _rows = rows.GetComponent<RectTransform>();
        Stretch(_rows);

        var layout = rows.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(22, 22, 20, 20);
        layout.spacing = 10f;
        layout.childControlWidth = true;
        layout.childForceExpandWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = false;

        AddText(_rows, title, 34f, FontStyles.Bold, TextAlignmentOptions.Center, 46f);

        BuildHeightSection();

        AddText(_rows, "Locomoción", 22f, FontStyles.Bold, TextAlignmentOptions.Left, 30f);
        _moveSwitch = AddTwoSidedSwitch("Smooth walk", walkIcon, "Blink", blinkIcon,
            v => locomotion?.SetSmoothWalk(v));

        AddText(_rows, "Visión", 22f, FontStyles.Bold, TextAlignmentOptions.Left, 30f);
        _turnSwitch = AddTwoSidedSwitch("Panning", panIcon, "Snapping", snapIcon,
            v => locomotion?.SetSmoothTurn(v));

        if (dayNight != null)
        {
            AddText(_rows, "Momento del día", 22f, FontStyles.Bold, TextAlignmentOptions.Left, 30f);
            BuildTimeRadioGroup();
        }

        RefreshAll();
    }

    void BuildHeightSection()
    {
        var min = heightController != null ? heightController.minHeightCm : 60f;
        var max = heightController != null ? heightController.maxHeightCm : 195f;

        // Encabezado: "Altura" ........ "170 cm"
        var header = NewUI("Height Header", _rows);
        SetHeight(header, 34f);
        var headerLabel = MakeText(header.transform, "Altura", 22f, FontStyles.Bold, TextAlignmentOptions.Left);
        Stretch(headerLabel.rectTransform);
        _heightValue = MakeText(header.transform, "", 24f, FontStyles.Normal, TextAlignmentOptions.Right);
        Stretch(_heightValue.rectTransform);
        _heightValue.richText = true;

        // Siluetas: "Actual" (gris) y "Nuevo" (color), apoyadas en el mismo piso.
        var area = NewUI("Silhouettes", _rows);
        SetHeight(area, 190f);
        MakeImage(area, rowColor);

        const float captionPx = 44f;
        _silhouetteMaxPx = 190f - captionPx - 10f;

        _currentSilhouette = MakeSilhouette(area.transform, -70f, offColor, out _currentCaption, captionPx);
        _previewSilhouette = MakeSilhouette(area.transform, 70f, accentColor, out _previewCaption, captionPx);

        // Slider
        _heightSlider = MakeSlider(_rows, min, max, heightController != null ? heightController.CurrentHeightCm : 170f);
        _heightSlider.wholeNumbers = true;
        _heightSlider.onValueChanged.AddListener(OnHeightSliderChanged);
        _heightSlider.gameObject.AddComponent<SliderReleaseHandler>().Released += OnHeightSliderReleased;

        // Marcas de mínimo y máximo
        var ticks = NewUI("Height Range", _rows);
        SetHeight(ticks, 22f);
        var minText = MakeText(ticks.transform, $"{min:0} cm", 18f, FontStyles.Normal, TextAlignmentOptions.Left);
        Stretch(minText.rectTransform);
        minText.color = dimTextColor;
        var maxText = MakeText(ticks.transform, $"{max:0} cm", 18f, FontStyles.Normal, TextAlignmentOptions.Right);
        Stretch(maxText.rectTransform);
        maxText.color = dimTextColor;
    }

    RectTransform MakeSilhouette(Transform parent, float x, Color color, out TextMeshProUGUI caption, float captionPx)
    {
        var column = NewUI("Column", parent).GetComponent<RectTransform>();
        column.anchorMin = new Vector2(0.5f, 0f);
        column.anchorMax = new Vector2(0.5f, 1f);
        column.sizeDelta = new Vector2(120f, 0f);
        column.anchoredPosition = new Vector2(x, 0f);

        var figure = NewUI("Silhouette", column);
        var rect = figure.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 8f);

        if (silhouetteTexture != null)
        {
            var raw = figure.AddComponent<RawImage>();
            raw.texture = silhouetteTexture;
            raw.color = color;
            raw.raycastTarget = false;
        }
        else
        {
            // Sin textura: una "píldora" del alto de la persona.
            var image = MakeImage(figure, color);
            image.raycastTarget = false;
        }

        caption = MakeText(column, "", 17f, FontStyles.Normal, TextAlignmentOptions.Top);
        var cr = caption.rectTransform;
        cr.anchorMin = new Vector2(0f, 1f);
        cr.anchorMax = new Vector2(1f, 1f);
        cr.pivot = new Vector2(0.5f, 1f);
        cr.sizeDelta = new Vector2(0f, captionPx);
        cr.anchoredPosition = new Vector2(0f, -4f);
        caption.textWrappingMode = TextWrappingModes.Normal;

        return rect;
    }

    void BuildTimeRadioGroup()
    {
        var row = NewUI("Time Of Day", _rows);
        SetHeight(row, 92f);

        var h = row.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 10f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;

        AddRadioOption(row.transform, TimeOfDay.Dia, dayNight.dia.label, dayIcon);
        AddRadioOption(row.transform, TimeOfDay.Mediodia, dayNight.mediodia.label, noonIcon);
        AddRadioOption(row.transform, TimeOfDay.Noche, dayNight.noche.label, nightIcon);

        OnTimeChanged(dayNight.Current);
    }

    void AddRadioOption(Transform parent, TimeOfDay value, string label, Sprite icon)
    {
        var go = NewUI($"Radio - {label}", parent);
        var background = MakeImage(go, offColor);

        var button = go.AddComponent<Button>();
        button.targetGraphic = background;
        ApplyButtonColors(button);
        button.onClick.AddListener(() => OnTimeOptionClicked(value));

        var v = go.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(6, 6, 8, 8);
        v.spacing = 2f;
        v.childAlignment = TextAnchor.MiddleCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        // Círculo de radio button (relleno cuando está seleccionado)
        var dotRow = NewUI("Dot Row", go.transform);
        SetHeight(dotRow, icon != null ? 34f : 26f);

        Image iconImage = null;
        Image dot;

        if (icon != null)
        {
            iconImage = NewUI("Icon", dotRow.transform).AddComponent<Image>();
            iconImage.sprite = icon;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            Stretch(iconImage.rectTransform);
            dot = null;
        }
        else
        {
            dot = NewUI("Dot", dotRow.transform).AddComponent<Image>();
            dot.sprite = circleSprite;
            dot.raycastTarget = false;
            var dr = dot.rectTransform;
            dr.anchorMin = dr.anchorMax = new Vector2(0.5f, 0.5f);
            dr.sizeDelta = new Vector2(20f, 20f);
        }

        var text = MakeText(go.transform, label, 21f, FontStyles.Normal, TextAlignmentOptions.Center);
        SetHeight(text.gameObject, 30f);

        _timeOptions.Add(new RadioOption(value, background, text, iconImage, dot, accentColor, offColor, textColor, dimTextColor));
    }

    TwoSidedSwitch AddTwoSidedSwitch(string onLabel, Sprite onIcon, string offLabel, Sprite offIcon, Action<bool> onChanged)
    {
        var row = NewUI($"Switch - {onLabel} / {offLabel}", _rows);
        SetHeight(row, 64f);
        var background = MakeImage(row, rowColor);

        var button = row.AddComponent<Button>();
        button.targetGraphic = background;
        ApplyButtonColors(button);

        // Lado izquierdo = opción "on", lado derecho = opción "off".
        var left = MakeSide(row.transform, onLabel, onIcon, true);
        var right = MakeSide(row.transform, offLabel, offIcon, false);

        // Switch en el centro
        var track = NewUI("Track", row.transform).AddComponent<Image>();
        track.sprite = roundedSprite;
        track.type = roundedSprite != null && roundedSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        track.raycastTarget = false;
        var tr = track.rectTransform;
        tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
        tr.sizeDelta = new Vector2(74f, 34f);

        var knob = NewUI("Knob", track.transform).AddComponent<Image>();
        knob.sprite = circleSprite;
        knob.color = Color.white;
        knob.raycastTarget = false;
        var kr = knob.rectTransform;
        kr.anchorMin = kr.anchorMax = new Vector2(0.5f, 0.5f);
        kr.sizeDelta = new Vector2(28f, 28f);

        var sw = new TwoSidedSwitch(left, right, track, kr, accentColor, textColor, dimTextColor);
        button.onClick.AddListener(() =>
        {
            var value = !sw.Value;
            sw.Show(value);
            onChanged?.Invoke(value);
        });

        return sw;
    }

    SideVisual MakeSide(Transform row, string label, Sprite icon, bool isLeft)
    {
        var side = NewUI(isLeft ? "Left Option" : "Right Option", row).GetComponent<RectTransform>();
        side.anchorMin = new Vector2(isLeft ? 0f : 0.5f, 0f);
        side.anchorMax = new Vector2(isLeft ? 0.5f : 1f, 1f);
        side.offsetMin = new Vector2(isLeft ? 12f : 44f, 0f);
        side.offsetMax = new Vector2(isLeft ? -44f : -12f, 0f);

        var h = side.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 8f;
        h.childAlignment = isLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;

        Image iconImage = null;

        if (icon != null)
        {
            iconImage = NewUI("Icon", side).AddComponent<Image>();
            iconImage.sprite = icon;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            var le = iconImage.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = 30f;
            le.preferredHeight = le.minHeight = 30f;
        }

        var text = MakeText(side, label, 21f, FontStyles.Normal, isLeft ? TextAlignmentOptions.Left : TextAlignmentOptions.Right);

        // En el lado derecho el ícono va después del texto.
        if (!isLeft && iconImage != null)
            iconImage.transform.SetAsLastSibling();

        return new SideVisual(text, iconImage);
    }

    Slider MakeSlider(Transform parent, float min, float max, float value)
    {
        var root = NewUI("Slider", parent);
        SetHeight(root, 48f);

        var background = NewUI("Background", root.transform).AddComponent<Image>();
        background.sprite = roundedSprite;
        background.type = roundedSprite != null && roundedSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        background.color = offColor;
        var br = background.rectTransform;
        br.anchorMin = new Vector2(0f, 0.32f);
        br.anchorMax = new Vector2(1f, 0.68f);
        br.offsetMin = br.offsetMax = Vector2.zero;

        var fillArea = NewUI("Fill Area", root.transform).GetComponent<RectTransform>();
        fillArea.anchorMin = new Vector2(0f, 0.32f);
        fillArea.anchorMax = new Vector2(1f, 0.68f);
        fillArea.offsetMin = new Vector2(5f, 0f);
        fillArea.offsetMax = new Vector2(-15f, 0f);

        var fill = NewUI("Fill", fillArea).AddComponent<Image>();
        fill.sprite = roundedSprite;
        fill.type = background.type;
        fill.color = accentColor;
        fill.raycastTarget = false;
        fill.rectTransform.sizeDelta = new Vector2(10f, 0f);

        var handleArea = NewUI("Handle Slide Area", root.transform).GetComponent<RectTransform>();
        Stretch(handleArea, 16f, 16f);

        var handle = NewUI("Handle", handleArea).AddComponent<Image>();
        handle.sprite = circleSprite;
        handle.color = Color.white;
        handle.rectTransform.sizeDelta = new Vector2(34f, 0f);

        var slider = root.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.SetValueWithoutNotify(value);
        ApplyButtonColors(slider);

        return slider;
    }

    // --- helpers de UI -------------------------------------------------------

    GameObject NewUI(string objectName, Transform parent)
    {
        var go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    Image MakeImage(GameObject go, Color color)
    {
        var image = go.AddComponent<Image>();
        image.color = color;

        if (roundedSprite != null)
        {
            image.sprite = roundedSprite;
            image.type = roundedSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }

        return image;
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
        var label = NewUI("Text", parent).AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.fontStyle = style;
        label.color = textColor;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false;
        return label;
    }

    TextMeshProUGUI AddText(Transform parent, string text, float size, FontStyles style, TextAlignmentOptions alignment, float height)
    {
        var label = MakeText(parent, text, size, style, alignment);
        SetHeight(label.gameObject, height);
        return label;
    }

    static void ApplyButtonColors(Selectable selectable)
    {
        var colors = selectable.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
        colors.fadeDuration = 0.05f;
        selectable.colors = colors;
    }

    Vector3 UpVector() => xrOrigin != null ? xrOrigin.transform.up : Vector3.up;

    // --- referencias ---------------------------------------------------------

    void FindReferences()
    {
        if (xrOrigin == null)
            xrOrigin = FindAnyObjectByType<XROrigin>();

        if (xrOrigin == null)
            Debug.LogWarning($"[{name}] No se encontró un XR Origin en la escena.", this);

        _camera = xrOrigin != null && xrOrigin.Camera != null
            ? xrOrigin.Camera.transform
            : Camera.main != null ? Camera.main.transform : null;

        if (anchor == null && xrOrigin != null)
            anchor = FindLeftAnchor();

        if (heightController == null)
            heightController = FindAnyObjectByType<PlayerHeightController>();
        if (heightController == null)
            heightController = gameObject.AddComponent<PlayerHeightController>();

        if (locomotion == null)
            locomotion = FindAnyObjectByType<LocomotionModeController>();
        if (locomotion == null)
            locomotion = gameObject.AddComponent<LocomotionModeController>();

        if (dayNight == null)
            dayNight = FindAnyObjectByType<DayNightController>();
        if (dayNight == null)
            dayNight = gameObject.AddComponent<DayNightController>();

        if (xrOrigin != null)
        {
            foreach (var b in xrOrigin.GetComponentsInChildren<Behaviour>(true))
            {
                if ((b is NearFarInteractor || b is XRRayInteractor || b is XRPokeInteractor) &&
                    HandSide.IsLeft(b.transform, xrOrigin.transform))
                {
                    _leftUIInteractors.Add(b);
                }
            }
        }
    }

    Transform FindLeftAnchor()
    {
        Transform hand = null;

        foreach (var t in xrOrigin.GetComponentsInChildren<Transform>(true))
        {
            var lower = t.name.ToLowerInvariant();

            if (lower == "left controller")
                return t;

            if (hand == null && lower.Contains("left") && (lower.Contains("controller") || lower.Contains("hand")))
                hand = t;
        }

        if (hand == null)
            Debug.LogWarning($"[{name}] No se encontró la mano izquierda; el menú queda en {name}.", this);

        return hand;
    }

    // --- piezas de UI con estado ---------------------------------------------

    sealed class SideVisual
    {
        public readonly TextMeshProUGUI Text;
        public readonly Image Icon;

        public SideVisual(TextMeshProUGUI text, Image icon)
        {
            Text = text;
            Icon = icon;
        }

        public void Show(bool active, Color on, Color off)
        {
            Text.color = active ? on : off;
            Text.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;

            if (Icon != null)
                Icon.color = active ? on : off;
        }
    }

    /// <summary>Switch con una opción a cada lado. El lado activo se resalta y la perilla se mueve hacia él.</summary>
    sealed class TwoSidedSwitch
    {
        readonly SideVisual _left;
        readonly SideVisual _right;
        readonly Image _track;
        readonly RectTransform _knob;
        readonly Color _accent;
        readonly Color _on;
        readonly Color _off;

        /// <summary>true = opción izquierda activa.</summary>
        public bool Value { get; private set; }

        public TwoSidedSwitch(SideVisual left, SideVisual right, Image track, RectTransform knob,
            Color accent, Color on, Color off)
        {
            _left = left;
            _right = right;
            _track = track;
            _knob = knob;
            _accent = accent;
            _on = on;
            _off = off;
        }

        public void Show(bool leftActive)
        {
            Value = leftActive;
            _left.Show(leftActive, _on, _off);
            _right.Show(!leftActive, _on, _off);
            _track.color = _accent;
            _knob.anchoredPosition = new Vector2(leftActive ? -20f : 20f, 0f);
        }
    }

    sealed class RadioOption
    {
        public readonly TimeOfDay Value;
        readonly Image _background;
        readonly TextMeshProUGUI _text;
        readonly Image _icon;
        readonly Image _dot;
        readonly Color _accent;
        readonly Color _offColor;
        readonly Color _on;
        readonly Color _off;

        public RadioOption(TimeOfDay value, Image background, TextMeshProUGUI text, Image icon, Image dot,
            Color accent, Color offColor, Color on, Color off)
        {
            Value = value;
            _background = background;
            _text = text;
            _icon = icon;
            _dot = dot;
            _accent = accent;
            _offColor = offColor;
            _on = on;
            _off = off;
        }

        public void Show(bool selected)
        {
            _background.color = selected ? _accent : _offColor;
            _text.color = selected ? _on : _off;
            _text.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;

            if (_icon != null)
                _icon.color = selected ? _on : _off;

            if (_dot != null)
                _dot.color = selected ? Color.white : new Color(1f, 1f, 1f, 0.25f);
        }
    }
}

/// <summary>
/// Avisa cuando se suelta el gatillo (pointer up) sobre un slider. Lo agrega
/// SettingsMenu por código.
/// </summary>
public class SliderReleaseHandler : MonoBehaviour, IPointerUpHandler
{
    public event Action Released;

    public void OnPointerUp(PointerEventData eventData) => Released?.Invoke();
}
