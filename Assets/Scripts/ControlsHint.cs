using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Guía de controles delante del jugador. Aparece al
/// iniciar, se desvanece solo y vuelve con clic del joystick derecho (o H).
/// Se crea solo en la cámara principal; no hay que ponerlo en la escena.
/// </summary>
[DisallowMultipleComponent]
public class ControlsHint : MonoBehaviour
{
    public string text = "Clic en el joystick derecho para mostrar u ocultar esta ayuda";

    [Tooltip("Diagrama sin etiquetas. Vacío = Resources/ControlsGuide; las acciones se dibujan como texto normal de Unity.")]
    public Texture2D diagram;

    [Tooltip("Segundos visible antes de desvanecerse.")]
    public float showSeconds = 20f;

    CanvasGroup _group;
    InputAction _toggle;
    Coroutine _routine;
    bool _visible;

    // shortcut: only runs for the first scene loaded; add it by hand if scenes are switched at runtime.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (FindAnyObjectByType<ControlsHint>() == null && Camera.main != null)
            Camera.main.gameObject.AddComponent<ControlsHint>();
    }

    void Start()
    {
        var panel = new GameObject("Controls Hint", typeof(RectTransform));
        panel.transform.SetParent(transform, false);
        // Mantiene el diagrama 16:9 completo y legible, sin estirar la foto.
        panel.transform.localPosition = new Vector3(0f, -0.10f, 1.25f);
        panel.transform.localRotation = Quaternion.identity;
        panel.transform.localScale = Vector3.one * 0.001f;

        var canvas = panel.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        ((RectTransform)panel.transform).sizeDelta = new Vector2(960f, 540f);
        _group = panel.AddComponent<CanvasGroup>();
        _group.interactable = _group.blocksRaycasts = false;
        if (diagram == null) diagram = Resources.Load<Texture2D>("ControlsGuide");
        if (diagram == null) diagram = Resources.Load<Texture2D>("ControlsHint");
        var image = new GameObject("Diagram", typeof(RectTransform)).AddComponent<RawImage>();
        image.transform.SetParent(panel.transform, false);
        image.texture = diagram;
        image.enabled = diagram != null;
        image.raycastTarget = false;
        var ir = image.rectTransform;
        ir.anchorMin = Vector2.zero; ir.anchorMax = Vector2.one;
        ir.offsetMin = ir.offsetMax = Vector2.zero;
        var aspect = image.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspect.aspectRatio = diagram != null ? (float)diagram.width / diagram.height : 16f / 9f;

        if (diagram != null && diagram.name == "ControlsGuide")
            BuildActionLabels(ir);

        if (diagram == null)
        {
            var label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(panel.transform, false);
            label.rectTransform.sizeDelta = new Vector2(900f, 100f);
            label.text = text;
            label.fontSize = 28f;
            label.alignment = TextAlignmentOptions.Center;
        }

        _toggle = new InputAction("ControlsHintToggle", InputActionType.Button);
        // OpenXR puede nombrar este control thumbstickClicked; enlazar por su uso.
        _toggle.AddBinding("<XRController>{RightHand}/{Primary2DAxisClick}");
        _toggle.AddBinding("<Keyboard>/h");
        _toggle.performed += _ => Show(!_visible);
        _toggle.Enable();

        Show(true);
    }

    void OnDestroy() => _toggle?.Dispose();

    static void BuildActionLabels(RectTransform parent)
    {
        var template = Resources.Load<GameObject>("ControlsHintLabel");
        AddActionLabel(parent, template, "Movimiento", new Vector2(.04f, .775f), false);
        AddActionLabel(parent, template, "Menú", new Vector2(.04f, .58f), false);
        AddActionLabel(parent, template, "Vista\n<size=70%>Clic: ayuda</size>", new Vector2(.81f, .76f), false);
        AddActionLabel(parent, template, "Saltar", new Vector2(.86f, .58f), false);
        AddActionLabel(parent, template, "Interactuar", new Vector2(.5f, .13f), true);
    }

    static void AddActionLabel(RectTransform parent, GameObject template, string value, Vector2 anchor, bool centered)
    {
        var panel = template != null
            ? Instantiate(template, parent, false)
            : new GameObject("Action Label", typeof(RectTransform), typeof(Image));
        panel.name = value.Split('\n')[0];
        if (template == null)
        {
            panel.transform.SetParent(parent, false);
            var background = panel.GetComponent<Image>();
            background.color = new Color(0f, 0f, 0f, .7490196f);
            background.raycastTarget = false;
            var fallback = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            fallback.transform.SetParent(panel.transform, false);
            fallback.rectTransform.anchorMin = Vector2.zero;
            fallback.rectTransform.anchorMax = Vector2.one;
            fallback.rectTransform.offsetMin = Vector2.one * 14f;
            fallback.rectTransform.offsetMax = Vector2.one * -14f;
        }
        var label = panel.GetComponentInChildren<TextMeshProUGUI>();
        var rect = (RectTransform)panel.transform;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(centered ? .5f : 0f, .5f);
        rect.anchoredPosition = Vector2.zero;
        label.text = value;
        label.fontSize = 20f;
        label.fontStyle = FontStyles.Normal;
        label.fontWeight = FontWeight.Regular;
        label.color = new Color(.89411765f, .89411765f, .89411765f, 1f);
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        // El recuadro se ajusta al texto, con el mismo margen que los callouts de Unity.
        var preferred = label.GetPreferredValues(value);
        rect.sizeDelta = new Vector2(Mathf.Ceil(preferred.x) + 28f, Mathf.Ceil(preferred.y) + 28f);
    }

    void Show(bool visible)
    {
        _visible = visible;
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(Run(visible));
    }

    IEnumerator Run(bool visible)
    {
        yield return Fade(visible ? 1f : 0f);
        if (!visible) yield break;
        yield return new WaitForSeconds(showSeconds);
        _visible = false;
        yield return Fade(0f);
    }

    IEnumerator Fade(float target)
    {
        while (!Mathf.Approximately(_group.alpha, target))
        {
            _group.alpha = Mathf.MoveTowards(_group.alpha, target, Time.deltaTime * 2f);
            yield return null;
        }
    }
}
