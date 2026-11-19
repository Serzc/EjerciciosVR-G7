using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Seleccionar con una mano o un rayo abre/cierra la hoja sobre su bisagra.</summary>
[DisallowMultipleComponent]
public class DoorInteraction : XRSimpleInteractable
{
    [Tooltip("Eje de la bisagra en el espacio local del modelo.")]
    public Vector3 hingeAxis = Vector3.up;
    [Range(-150f, 150f)] public float openAngle = 95f;
    [Min(1f)] public float degreesPerSecond = 150f;

    public bool IsOpen { get; private set; }
    Quaternion _closedRotation;
    Rigidbody _body;
    int _lastSelectionFrame = -1;

    protected override void Awake()
    {
        base.Awake();
        _closedRotation = transform.localRotation;
        _body = GetComponent<Rigidbody>();
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        if (_lastSelectionFrame == Time.frameCount)
            return;
        _lastSelectionFrame = Time.frameCount;
        Toggle();
    }

    public void Toggle() => SetOpen(!IsOpen);
    public void SetOpen(bool open)
    {
        if (open != IsOpen) GameAudio.PlayDoor(transform.position, open);
        IsOpen = open;
    }

    void FixedUpdate()
    {
        var target = _closedRotation * Quaternion.AngleAxis(IsOpen ? openAngle : 0f, hingeAxis.normalized);
        var localRotation = Quaternion.RotateTowards(transform.localRotation, target,
            degreesPerSecond * Time.fixedDeltaTime);
        var worldRotation = transform.parent != null
            ? transform.parent.rotation * localRotation : localRotation;
        if (_body != null && _body.isKinematic)
            _body.MoveRotation(worldRotation);
        else
            transform.localRotation = localRotation;
    }
}
