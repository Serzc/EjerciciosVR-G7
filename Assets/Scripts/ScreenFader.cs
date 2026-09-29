using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fundido a negro sobre la vista del jugador. Lo usan el teletransporte
/// (blink) y el cambio de momento del día.
///
/// No hace falta ponerlo a mano: ScreenFader.GetOrCreate() lo agrega a la
/// cámara la primera vez que alguien lo necesita.
/// </summary>
[DisallowMultipleComponent]
public class ScreenFader : MonoBehaviour
{
    public Color color = Color.black;

    /// <summary>Opacidad actual (0 = transparente, 1 = negro total).</summary>
    public float Alpha => _group != null ? _group.alpha : 0f;

    /// <summary>true mientras corre un FadeOutIn.</summary>
    public bool IsBusy => _sequence != null;

    Camera _camera;
    CanvasGroup _group;
    Transform _overlay;
    float _target;
    float _speed;
    Coroutine _sequence;

    /// <summary>Devuelve el fader de la cámara, creándolo si no existe.</summary>
    public static ScreenFader GetOrCreate(Camera camera)
    {
        if (camera == null)
            return null;

        var fader = camera.GetComponent<ScreenFader>();
        return fader != null ? fader : camera.gameObject.AddComponent<ScreenFader>();
    }

    void Awake()
    {
        _camera = GetComponent<Camera>();
        BuildOverlay();
    }

    void Update()
    {
        if (_group == null || Mathf.Approximately(_group.alpha, _target))
            return;

        SetAlpha(Mathf.MoveTowards(_group.alpha, _target, _speed * Time.deltaTime));
    }

    // --- API -----------------------------------------------------------------

    /// <summary>Anima la opacidad hasta <paramref name="alpha"/> en <paramref name="duration"/> segundos.</summary>
    public void FadeTo(float alpha, float duration)
    {
        _target = Mathf.Clamp01(alpha);
        _speed = duration > 0f ? 1f / duration : float.PositiveInfinity;

        if (float.IsPositiveInfinity(_speed))
            SetAlpha(_target);
        else
            ShowOverlay();
    }

    /// <summary>Pone la opacidad al instante.</summary>
    public void SetAlphaImmediate(float alpha)
    {
        _target = Mathf.Clamp01(alpha);
        SetAlpha(_target);
    }

    /// <summary>
    /// Oscurece, ejecuta <paramref name="atBlack"/> con la vista en negro,
    /// espera <paramref name="hold"/> segundos y vuelve a aclarar.
    /// </summary>
    public void FadeOutIn(float fadeOut, float hold, float fadeIn, Action atBlack)
    {
        if (_sequence != null)
            StopCoroutine(_sequence);

        _sequence = StartCoroutine(FadeOutInRoutine(fadeOut, hold, fadeIn, atBlack));
    }

    IEnumerator FadeOutInRoutine(float fadeOut, float hold, float fadeIn, Action atBlack)
    {
        FadeTo(1f, fadeOut);

        while (_group.alpha < 0.999f)
            yield return null;

        atBlack?.Invoke();

        if (hold > 0f)
            yield return new WaitForSeconds(hold);

        FadeTo(0f, fadeIn);

        while (_group.alpha > 0.001f)
            yield return null;

        _sequence = null;
    }

    // --- overlay -------------------------------------------------------------

    void SetAlpha(float alpha)
    {
        _group.alpha = alpha;

        if (alpha > 0.001f)
            ShowOverlay();
        else
            _overlay.gameObject.SetActive(false);
    }

    void ShowOverlay()
    {
        if (!_overlay.gameObject.activeSelf)
            _overlay.gameObject.SetActive(true);

        PlaceOverlay();
    }

    void BuildOverlay()
    {
        var go = new GameObject("Screen Fader", typeof(RectTransform));
        _overlay = go.transform;
        _overlay.SetParent(transform, false);

        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = short.MaxValue;

        _group = go.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _group.interactable = false;

        go.GetComponent<RectTransform>().sizeDelta = new Vector2(1000f, 1000f);

        var image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;

        go.SetActive(false);
    }

    /// <summary>
    /// Pone el panel negro justo delante del plano cercano de la cámara, lo
    /// bastante grande para tapar todo el campo de visión. Se recalcula porque
    /// el jugador puede haber cambiado de tamaño.
    /// </summary>
    void PlaceOverlay()
    {
        var near = _camera != null ? _camera.nearClipPlane : 0.01f;
        var worldDistance = near + 0.02f;
        var worldSize = worldDistance * 12f;

        var parentScale = transform.lossyScale.z;
        if (parentScale < 0.0001f)
            parentScale = 1f;

        _overlay.localPosition = new Vector3(0f, 0f, worldDistance / parentScale);
        _overlay.localRotation = Quaternion.identity;
        _overlay.localScale = Vector3.one * (worldSize / 1000f / parentScale);
    }
}
