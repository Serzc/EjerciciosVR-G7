using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[DisallowMultipleComponent]
[RequireComponent(typeof(XRSimpleInteractable))]
public class RoomLightSwitch : MonoBehaviour
{
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    static readonly Color BulbOnColor = new Color(1f, 0.9f, 0.72f);
    static readonly Color BulbOffColor = new Color(0.35f, 0.31f, 0.26f);
    static readonly Color BulbOnEmission = new Color(2f, 1.36f, 0.64f);

    [Header("Controlled light")]
    public Light controlledLight;
    public Renderer bulbRenderer;

    [Header("Switch visual")]
    public Transform rocker;
    public float rockerAngle = 8f;

    XRSimpleInteractable _interactable;
    Quaternion _rockerRestRotation;
    MaterialPropertyBlock _bulbProperties;

    void Awake()
    {
        _interactable = GetComponent<XRSimpleInteractable>();
        if (rocker != null)
            _rockerRestRotation = rocker.localRotation;
    }

    void OnEnable()
    {
        if (_interactable == null)
            _interactable = GetComponent<XRSimpleInteractable>();

        _interactable.selectEntered.AddListener(ToggleLight);

        if (controlledLight == null)
            Debug.LogError($"[{nameof(RoomLightSwitch)}] No controlled Light is assigned.", this);
        else
            UpdateVisuals();
    }

    void OnDisable()
    {
        if (_interactable != null)
            _interactable.selectEntered.RemoveListener(ToggleLight);
    }

    void ToggleLight(SelectEnterEventArgs args)
    {
        if (controlledLight == null)
        {
            Debug.LogError($"[{nameof(RoomLightSwitch)}] Cannot toggle because no Light is assigned.", this);
            return;
        }

        controlledLight.enabled = !controlledLight.enabled;
        UpdateVisuals();
    }

    void UpdateVisuals()
    {
        bool isOn = controlledLight.enabled;

        if (bulbRenderer != null)
        {
            _bulbProperties ??= new MaterialPropertyBlock();
            bulbRenderer.GetPropertyBlock(_bulbProperties);
            _bulbProperties.SetColor(BaseColorId, isOn ? BulbOnColor : BulbOffColor);
            _bulbProperties.SetColor(EmissionColorId, isOn ? BulbOnEmission : Color.black);
            bulbRenderer.SetPropertyBlock(_bulbProperties);
        }

        if (rocker != null)
        {
            float angle = isOn ? rockerAngle : -rockerAngle;
            rocker.localRotation = _rockerRestRotation * Quaternion.Euler(angle, 0f, 0f);
        }
    }
}
