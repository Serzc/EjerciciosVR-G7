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
    [TextArea(4, 12)]
    public string text =
        "<b>Joystick izq.</b> caminar / blink     <b>Joystick der.</b> girar\n" +
        "<b>Grip</b> agarrar, abrir puertas, luces     <b>Gatillo</b> botones de menús\n" +
        "<b>A</b> saltar     <b>X</b> menú de objetos     <b>Y</b> ajustes\n" +
        "<size=80%>Clic joystick der. muestra u oculta esta ayuda</size>";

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
        panel.transform.localPosition = new Vector3(0f, -0.3f, 0.9f);
        panel.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
        panel.transform.localScale = Vector3.one * 0.001f;

        var canvas = panel.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        ((RectTransform)panel.transform).sizeDelta = new Vector2(620f, 150f);
        _group = panel.AddComponent<CanvasGroup>();
        _group.interactable = _group.blocksRaycasts = false;
        panel.AddComponent<Image>().color = new Color(0.08f, 0.06f, 0.04f, 0.5f);

        var label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(panel.transform, false);
        var rt = label.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(16f, 8f); rt.offsetMax = new Vector2(-16f, -8f);
        label.text = text;
        label.fontSize = 22f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, 0.96f, 0.9f, 0.9f);

        _toggle = new InputAction("ControlsHintToggle", InputActionType.Button);
        _toggle.AddBinding("<XRController>{RightHand}/primary2DAxisClick");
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
