using UnityEngine;

/// <summary>
/// Тряска камеры от удара молота.
///
/// Почему без Cinemachine: для одной неподвижной камеры и одного события пакет не нужен.
/// Минимальный набор там — CinemachineBrain на камере, отдельная виртуальная камера,
/// CinemachineImpulseListener на ней, CinemachineImpulseSource на молоте и Noise Profile.
/// Пять объектов вместо одного, плюс ваш кадр начинает считаться виртуальной камерой,
/// за которой надо следить. Плюс вес пакета в WebGL-сборке.
///
/// Модель «травмы» (trauma): импульсы складываются в 0..1, а смещение берётся как trauma².
/// Квадрат даёт то, что нужно: слабый удар почти не виден, сильный чувствуется сразу,
/// и затухание получается не линейным, а «остывающим».
///
/// Смещение считается шумом Перлина, а не Random на каждый кадр. Случайный шум на 60 fps
/// выглядит как дрожание пикселей, на 144 fps — иначе, и в целом читается как баг.
/// Перлин даёт плавную качку, одинаковую на любом фреймрейте.
/// </summary>
public class CameraShake : MonoBehaviour
{
    [Header("Сила")]
    [Tooltip("Максимальное смещение при trauma = 1, в локальных единицах камеры. " +
             "При дистанции камеры до стола ~12 юнитов смещение 0.03 уже видно, 0.15 — это явная тряска.")]
    [SerializeField] private float _maxOffset = 0.25f;

    [Tooltip("Максимальный крен вокруг оси взгляда при trauma = 1, в градусах. " +
             "Крен читается сильнее смещения: 1° уже заметно, 3° — «камера поехала».")]
    [SerializeField] private float _maxRoll = 1f;

    [Header("Затухание")]
    [Tooltip("Сколько trauma уходит за секунду. 3 — удар гаснет примерно за 0.3 с, 6 — почти мгновенно.")]
    [SerializeField] private float _decay = 3f;

    [Tooltip("Частота качки. 8–15 — короткий толчок, 3–5 — вялое покачивание.")]
    [SerializeField] private float _frequency = 11f;

    private Vector3 _basePosition;
    private Quaternion _baseRotation;

    private float _trauma;
    private float _seed;

    /// <summary>Последний созданный экземпляр — чтобы вызывающий код не искал камеру руками.</summary>
    public static CameraShake Instance { get; private set; }

    private void Awake()
    {
        Instance = this;

        // Базовая поза снимается один раз: тряска пишется относительно неё.
        // Если каждый кадр брать текущую позу за базу, смещение накапливалось бы.
        _basePosition = transform.localPosition;
        _baseRotation = transform.localRotation;

        // Своё зерно на каждый запуск: иначе все камеры трясутся одинаково.
        _seed = Random.Range(0f, 1000f);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Импульс 0..1. Значения складываются и ограничены единицей.</summary>
    public void Shake(float amount)
    {
        _trauma = Mathf.Clamp01(_trauma + Mathf.Clamp01(amount));
    }

    /// <summary>
    /// Точка входа для геймплея. Молча ничего не делает, если на камере нет компонента —
    /// так вызов можно оставить в коде, даже если тряску потом уберут.
    /// </summary>
    public static void Pulse(float amount)
    {
        if (Instance != null) Instance.Shake(amount);
    }

    private void LateUpdate()
    {
        // LateUpdate, а не Update: камера должна смещаться после того, как все
        // игровые системы отработали кадр, иначе тряска будет запаздывать на кадр.
        if (_trauma <= 0f) return;

        _trauma = Mathf.Max(0f, _trauma - _decay * Time.deltaTime);

        float power = _trauma * _trauma;
        float time = Time.time * _frequency;

        // Три независимых канала: с одним каналом смещение и крен двигались бы
        // синхронно, и это читается как «резинка».
        float x = Mathf.PerlinNoise(_seed, time) * 2f - 1f;
        float y = Mathf.PerlinNoise(_seed + 17f, time) * 2f - 1f;
        float roll = Mathf.PerlinNoise(_seed + 43f, time) * 2f - 1f;

        transform.localPosition = _basePosition + new Vector3(x, y, 0f) * (_maxOffset * power);
        transform.localRotation = _baseRotation * Quaternion.Euler(0f, 0f, roll * _maxRoll * power);
    }
}
