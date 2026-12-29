using System;
using System.Collections;
using TMPro;
using UnityEngine;

public class DamagePopup : MonoBehaviour
{
    [SerializeField] private TextMeshPro _textMesh;
    [SerializeField] private float _floatSpeed = 3f;
    [SerializeField] private float _lifetime = 0.75f;

    private Vector3 _baseScale = Vector3.one;
    private bool _baseScaleCaptured;
    private Camera _camera;
    private Coroutine _routine;
    private Action<DamagePopup> _onFinished;

    private void Awake()
    {
        CaptureBaseScale();
        _camera = Camera.main;
    }

    private void OnDisable()
    {
        if (_routine != null)
        {
            StopCoroutine(_routine);
            _routine = null;
        }
    }

    private void CaptureBaseScale()
    {
        if (_baseScaleCaptured) return;
        _baseScale = transform.localScale;
        _baseScaleCaptured = true;
    }

    public void Setup(float damageAmount) => Setup(damageAmount, _textMesh.color, 1f, null);

    public void Setup(float damageAmount, Color color) => Setup(damageAmount, color, 1f, null);

    public void Setup(float damageAmount, Color color, float scaleMultiplier, Action<DamagePopup> onFinished = null)
    {
        CaptureBaseScale();
        if (_routine != null)
        {
            StopCoroutine(_routine);
            _routine = null;
        }

        _onFinished = onFinished;
        transform.localScale = _baseScale * Mathf.Max(0.1f, scaleMultiplier);

        _textMesh.color = color;
        _textMesh.text = NumberFormat.Short(damageAmount);

        FaceCamera();
        _routine = StartCoroutine(AnimateRoutine());
    }

    private IEnumerator AnimateRoutine()
    {
        float timer = 0f;
        Color startColor = _textMesh.color;

        while (timer < 1f)
        {
            timer += Time.deltaTime / Mathf.Max(0.05f, _lifetime);

            transform.position += Vector3.up * _floatSpeed * Time.deltaTime;

            startColor.a = Mathf.Clamp01(1f - timer);
            _textMesh.color = startColor;

            FaceCamera();

            yield return null;
        }

        _routine = null;
        Action<DamagePopup> callback = _onFinished;
        _onFinished = null;

        if (callback != null)
            callback.Invoke(this);
        else
            Destroy(gameObject);
    }

    private void FaceCamera()
    {
        if (_camera == null) _camera = Camera.main;
        if (_camera != null)
            transform.rotation = Quaternion.LookRotation(transform.position - _camera.transform.position);
    }
}
