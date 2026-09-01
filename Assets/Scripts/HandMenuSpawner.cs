using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// A spawn menu attached to the left hand. Press X to show or hide it; each row
/// is one prefab from the catalog, and pressing a row drops a copy of it in
/// front of you.
///
/// The whole panel is built from code at runtime, so there is nothing to lay out
/// by hand: drop this component on the Left Controller object, fill the
/// "Catalog" list with prefabs, and press play.
/// </summary>
[DisallowMultipleComponent]
public class HandMenuSpawner : MonoBehaviour
{
    /// <summary>One row of the menu.</summary>
    [System.Serializable]
    public class SpawnableEntry
    {
        [Tooltip("The prefab that gets spawned. E.g. d6_with_dot.")]
        public GameObject prefab;

        [Tooltip("Text shown on the button. Leave empty to use the prefab's name.")]
        public string label;
    }

    [Header("What can be spawned")]

    [Tooltip("The list shown in the menu, one button per entry.")]
    public List<SpawnableEntry> catalog = new List<SpawnableEntry>();

    [Header("Opening the menu")]

    [Tooltip("Optional. Point this at your own input action if you already have " +
             "one. Leave empty and the X button on the left controller is used.")]
    public InputActionReference toggleActionReference;

    [Tooltip("Also open the menu with the X key on the keyboard, for testing in " +
             "the editor without a headset.")]
    public bool alsoBindKeyboardX = true;

    [Tooltip("Menu starts open when the scene loads.")]
    public bool openOnStart = false;

    [Header("Placement")]

    [Tooltip("What the menu is attached to. Leave empty to use this GameObject " +
             "(put the script on the Left Controller) or to auto-find the left hand.")]
    public Transform anchor;

    [Tooltip("Position of the panel relative to the hand, in metres.")]
    public Vector3 localOffset = new Vector3(0.0f, 0.12f, 0.02f);

    [Tooltip("Angle of the panel relative to the hand, in degrees.")]
    public Vector3 localRotation = new Vector3(30f, 0f, 0f);

    [Tooltip("Panel width and height in metres.")]
    public Vector2 panelSize = new Vector2(0.22f, 0.30f);

    [Tooltip("Keep the panel turned toward the player's eyes, whatever the hand " +
             "is doing. Usually much easier to read.")]
    public bool faceCamera = true;

    [Header("Spawning")]

    [Tooltip("Optional. Where new objects appear. Leave empty and they appear a " +
             "short way in front of the menu.")]
    public Transform spawnPoint;

    [Tooltip("How far in front of the menu things appear when there is no Spawn Point.")]
    public float spawnDistance = 0.35f;

    [Tooltip("Close the menu right after spawning something.")]
    public bool closeAfterSpawn = false;

    [Tooltip("Most objects this menu keeps alive at once. The oldest one is " +
             "removed to make room. Set to 0 for no limit.")]
    public int maxSpawned = 20;

    [Tooltip("Add a 'Clear spawned' button at the bottom of the menu.")]
    public bool showClearButton = true;

    [Tooltip("Sound played when something is spawned. Optional.")]
    public AudioClip spawnSound;

    [Range(0f, 1f)]
    public float volume = 1f;

    [Header("Look")]

    public string title = "Spawn";
    public Color panelColor = new Color(0.09f, 0.10f, 0.13f, 0.92f);
    public Color buttonColor = new Color(0.20f, 0.42f, 0.78f, 1f);
    public Color textColor = Color.white;

    // --- internals -----------------------------------------------------------

    private GameObject _panel;
    private RectTransform _rowsParent;
    private Transform _cameraTransform;
    private AudioSource _audioSource;
    private InputAction _toggleAction;
    private bool _ownsToggleAction;

    private readonly Queue<GameObject> _spawned = new Queue<GameObject>();

    public bool IsOpen => _panel != null && _panel.activeSelf;

    // --- lifecycle -----------------------------------------------------------

    private void Awake()
    {
        if (anchor == null)
            anchor = FindLeftHand();

        SetUpAudioSource();
        BuildMenu();
        SetOpen(openOnStart);
    }

    private void OnEnable()
    {
        SetUpToggleAction();

        if (_toggleAction != null)
        {
            _toggleAction.performed += OnTogglePerformed;
            _toggleAction.Enable();
        }
    }

    private void OnDisable()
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

    private void LateUpdate()
    {
        if (!faceCamera || _panel == null || !_panel.activeSelf)
            return;

        var camera = GetCamera();

        if (camera == null)
            return;

        // Turn the panel toward the eyes without letting it roll sideways.
        var toCamera = _panel.transform.position - camera.position;

        if (toCamera.sqrMagnitude > 0.0001f)
            _panel.transform.rotation = Quaternion.LookRotation(toCamera, Vector3.up);
    }

    // --- input ---------------------------------------------------------------

    private void SetUpToggleAction()
    {
        if (_toggleAction != null)
            return;

        // 1. The action the user handed us, if any.
        if (toggleActionReference != null && toggleActionReference.action != null)
        {
            _toggleAction = toggleActionReference.action;
            _ownsToggleAction = false;
            return;
        }

        // 2. Otherwise build one bound to the X button on the left controller.
        //    (X is "primaryButton"; Y is "secondaryButton".)
        _toggleAction = new InputAction("HandMenuToggle", InputActionType.Button);
        _toggleAction.AddBinding("<XRController>{LeftHand}/primaryButton");
        _toggleAction.AddBinding("<XRController>{LeftHand}/menuButton");

        if (alsoBindKeyboardX)
            _toggleAction.AddBinding("<Keyboard>/x");

        _ownsToggleAction = true;
    }

    private void OnTogglePerformed(InputAction.CallbackContext _) => Toggle();

    public void Toggle() => SetOpen(!IsOpen);

    public void SetOpen(bool open)
    {
        if (_panel == null)
            return;

        _panel.SetActive(open);

        if (open)
            PositionPanel();
    }

    // --- building the menu ---------------------------------------------------

    private void SetUpAudioSource()
    {
        _audioSource = GetComponent<AudioSource>();

        if (_audioSource == null)
            _audioSource = gameObject.AddComponent<AudioSource>();

        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 1f;
    }

    private void BuildMenu()
    {
        if (EventSystem.current == null)
        {
            Debug.LogWarning(
                $"[{name}] No EventSystem in the scene, so the menu buttons will not " +
                "respond. Add one via GameObject > XR > UI Event System.", this);
        }

        // --- canvas ---
        _panel = new GameObject("Hand Menu", typeof(RectTransform));
        _panel.transform.SetParent(anchor != null ? anchor : transform, false);

        var canvas = _panel.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        _panel.AddComponent<CanvasScaler>();
        _panel.AddComponent<GraphicRaycaster>();

        // This is what lets XR ray and poke interactors press the buttons.
        _panel.AddComponent<TrackedDeviceGraphicRaycaster>();

        // Work in "pixels" internally, then shrink the whole thing down to metres.
        const float pixelsPerMetre = 1000f;

        var canvasRect = _panel.GetComponent<RectTransform>();
        canvasRect.sizeDelta = panelSize * pixelsPerMetre;
        _panel.transform.localScale = Vector3.one / pixelsPerMetre;

        PositionPanel();

        // --- background ---
        var background = _panel.AddComponent<Image>();
        background.color = panelColor;

        // --- vertical stack of rows ---
        var rows = new GameObject("Rows", typeof(RectTransform));
        rows.transform.SetParent(_panel.transform, false);

        _rowsParent = rows.GetComponent<RectTransform>();
        _rowsParent.anchorMin = Vector2.zero;
        _rowsParent.anchorMax = Vector2.one;
        _rowsParent.offsetMin = Vector2.zero;
        _rowsParent.offsetMax = Vector2.zero;

        var layout = rows.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 14, 14);
        layout.spacing = 10f;
        layout.childControlWidth = true;
        layout.childForceExpandWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = false;

        // --- title ---
        if (!string.IsNullOrEmpty(title))
            AddLabel(title, 26f, FontStyles.Bold);

        // --- one button per catalog entry ---
        var added = 0;

        foreach (var entry in catalog)
        {
            if (entry == null || entry.prefab == null)
                continue;

            var label = string.IsNullOrEmpty(entry.label) ? entry.prefab.name : entry.label;
            var captured = entry;

            AddButton(label, buttonColor, () => Spawn(captured));
            added++;
        }

        if (added == 0)
            AddLabel("Catalog is empty", 20f, FontStyles.Italic);

        if (showClearButton)
            AddButton("Clear spawned", new Color(0.45f, 0.18f, 0.20f), ClearSpawned);
    }

    private void PositionPanel()
    {
        if (_panel == null)
            return;

        // localPosition is in the hand's space, so the offset is plain metres —
        // the canvas's own tiny scale does not affect it.
        _panel.transform.localPosition = localOffset;
        _panel.transform.localRotation = Quaternion.Euler(localRotation);
    }

    private TextMeshProUGUI AddLabel(string text, float size, FontStyles style)
    {
        var go = new GameObject("Label", typeof(RectTransform));
        go.transform.SetParent(_rowsParent, false);

        var label = go.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.fontStyle = style;
        label.color = textColor;
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;

        var element = go.AddComponent<LayoutElement>();
        element.minHeight = size * 1.6f;
        element.preferredHeight = size * 1.6f;

        return label;
    }

    private Button AddButton(string text, Color color, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject($"Button - {text}", typeof(RectTransform));
        go.transform.SetParent(_rowsParent, false);

        var image = go.AddComponent<Image>();
        image.color = color;

        var button = go.AddComponent<Button>();
        button.targetGraphic = image;

        // Make the pressed/hover states clearly visible in VR.
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.05f;
        button.colors = colors;

        button.onClick.AddListener(onClick);

        var element = go.AddComponent<LayoutElement>();
        element.minHeight = 56f;
        element.preferredHeight = 56f;

        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);

        var rect = textGo.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(8f, 4f);
        rect.offsetMax = new Vector2(-8f, -4f);

        var label = textGo.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = 22f;
        label.color = textColor;
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Ellipsis;

        return button;
    }

    // --- spawning ------------------------------------------------------------

    public void Spawn(SpawnableEntry entry)
    {
        if (entry == null || entry.prefab == null)
            return;

        GetSpawnPose(out var position, out var rotation);

        var instance = Instantiate(entry.prefab, position, rotation);
        instance.name = $"{entry.prefab.name} (spawned)";

        // Drop it gently instead of inheriting whatever the prefab had stored.
        var body = instance.GetComponentInChildren<Rigidbody>();

        if (body != null && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        Remember(instance);

        if (spawnSound != null)
            _audioSource.PlayOneShot(spawnSound, volume);

        if (closeAfterSpawn)
            SetOpen(false);
    }

    private void GetSpawnPose(out Vector3 position, out Quaternion rotation)
    {
        if (spawnPoint != null)
        {
            position = spawnPoint.position;
            rotation = spawnPoint.rotation;
            return;
        }

        var from = _panel != null ? _panel.transform : transform;
        var camera = GetCamera();

        // In front of the panel, pushed away from the player's face.
        var forward = camera != null
            ? Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized
            : from.forward;

        if (forward.sqrMagnitude < 0.0001f)
            forward = from.forward;

        position = from.position + forward * spawnDistance;
        rotation = Quaternion.identity;
    }

    private void Remember(GameObject instance)
    {
        _spawned.Enqueue(instance);

        if (maxSpawned <= 0)
            return;

        while (_spawned.Count > maxSpawned)
        {
            var oldest = _spawned.Dequeue();

            if (oldest != null)
                Destroy(oldest);
        }
    }

    /// <summary>Removes everything this menu has spawned.</summary>
    public void ClearSpawned()
    {
        while (_spawned.Count > 0)
        {
            var instance = _spawned.Dequeue();

            if (instance != null)
                Destroy(instance);
        }
    }

    // --- helpers -------------------------------------------------------------

    private Transform GetCamera()
    {
        if (_cameraTransform != null)
            return _cameraTransform;

        var origin = FindAnyObjectByType<XROrigin>();

        if (origin != null && origin.Camera != null)
            _cameraTransform = origin.Camera.transform;
        else if (Camera.main != null)
            _cameraTransform = Camera.main.transform;

        return _cameraTransform;
    }

    /// <summary>
    /// Best-effort search for the left controller, used when no Anchor is set and
    /// the script is not already sitting on the hand.
    /// </summary>
    private Transform FindLeftHand()
    {
        var origin = FindAnyObjectByType<XROrigin>();

        if (origin == null)
            return transform;

        foreach (var child in origin.GetComponentsInChildren<Transform>(true))
        {
            var lower = child.name.ToLowerInvariant();

            if (lower.Contains("left") && (lower.Contains("controller") || lower.Contains("hand")))
                return child;
        }

        return transform;
    }
}
