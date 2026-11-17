using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Panel de ayuda discreto con los controles, abajo en la vista. Aparece al
/// iniciar, se desvanece solo y vuelve con clic del joystick derecho (o H).
/// Se crea solo en la cámara principal; no hay que ponerlo en la escena.
/// </summary>
[DisallowMultipleComponent]
public class ControlsHint : MonoBehaviour
{
    public string text = "Clic en el joystick derecho para mostrar u ocultar esta ayuda";

    [Tooltip("Diagrama de los controles. Vacío = Resources/ControlsHint. Fuente editable: Assets/Editor/ControlsHint-source.html")]
    public Texture2D diagram;

    [Tooltip("Segundos visible antes de desvanecerse.")]
    public float showSeconds = 15f;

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
        // Bajo la línea de la vista e inclinado hacia el jugador: se lee sin estorbar.
        panel.transform.localPosition = new Vector3(0f, -0.36f, 1.1f);
        panel.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
        panel.transform.localScale = Vector3.one * 0.0014f;

        var canvas = panel.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        ((RectTransform)panel.transform).sizeDelta = new Vector2(640f, 360f);
        _group = panel.AddComponent<CanvasGroup>();
        _group.interactable = _group.blocksRaycasts = false;
        panel.AddComponent<Image>().color = new Color(0.08f, 0.06f, 0.04f, 0.6f);

        if (diagram == null) diagram = Resources.Load<Texture2D>("ControlsHint");
        var image = new GameObject("Diagram", typeof(RectTransform)).AddComponent<RawImage>();
        image.transform.SetParent(panel.transform, false);
        image.texture = diagram;
        image.enabled = diagram != null;
        var ir = image.rectTransform;
        ir.anchorMin = new Vector2(0f, 0.12f); ir.anchorMax = Vector2.one;
        ir.offsetMin = new Vector2(10f, 0f); ir.offsetMax = new Vector2(-10f, -6f); // ~2:1, same as the image

        var label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(panel.transform, false);
        var rt = label.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = new Vector2(1f, 0.12f);
        rt.offsetMin = new Vector2(16f, 4f); rt.offsetMax = new Vector2(-16f, 0f);
        label.text = text;
        label.fontSize = 24f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, 0.96f, 0.9f, 0.9f);

        _toggle = new InputAction("ControlsHintToggle", InputActionType.Button);
        // Usage, not control name: OpenXR names it "thumbstickClicked", so the old path never matched.
        _toggle.AddBinding("<XRController>{RightHand}/{Primary2DAxisClick}");
        _toggle.AddBinding("<Keyboard>/h");
        _toggle.performed += _ => Show(!_visible);
        _toggle.Enable();

        Show(true);
    }

    void OnDestroy() => _toggle?.Dispose();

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
