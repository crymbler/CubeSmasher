using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Всплывающие цифры урона: переиспользует попапы через пул с лимитом активных
/// и увеличивает критические удары.
/// </summary>
public class HammerDamageText
{
    private const int MaxActivePopups = 14;
    private const float CritScaleMultiplier = 1.35f;

    private readonly DamagePopup _prefab;
    private readonly Queue<DamagePopup> _pool = new Queue<DamagePopup>();
    private readonly List<DamagePopup> _active = new List<DamagePopup>();

    /// <summary>Цвет обычного урона. Задаётся из HammerConfig.</summary>
    public Color NormalColor { get; set; } = Color.white;

    /// <summary>Цвет критического урона. Задаётся из HammerConfig.</summary>
    public Color CritColor { get; set; } = Color.yellow;

    public HammerDamageText(DamagePopup prefab)
    {
        _prefab = prefab;
    }

    public void Show(Vector3 worldPosition, float damage, bool isCrit)
    {
        if (_prefab == null) return;

        CleanupDestroyed();

        DamagePopup popup = AcquirePopup();
        if (popup == null) return;

        Vector3 offset = new Vector3(Random.Range(-0.5f, 0.5f), 1f, Random.Range(-0.5f, 0.5f));
        popup.transform.position = worldPosition + offset;
        popup.gameObject.SetActive(true);
        _active.Add(popup);

        popup.Setup(
            damage,
            isCrit ? CritColor : NormalColor,
            isCrit ? CritScaleMultiplier : 1f,
            ReturnToPool);
    }

    private DamagePopup AcquirePopup()
    {
        if (_active.Count >= MaxActivePopups)
        {
            DamagePopup oldest = _active[0];
            _active.RemoveAt(0);
            if (oldest != null) return oldest;
        }

        while (_pool.Count > 0)
        {
            DamagePopup pooled = _pool.Dequeue();
            if (pooled != null) return pooled;
        }

        return Object.Instantiate(_prefab);
    }

    private void ReturnToPool(DamagePopup popup)
    {
        _active.Remove(popup);
        if (popup == null) return;

        popup.gameObject.SetActive(false);
        _pool.Enqueue(popup);
    }

    private void CleanupDestroyed()
    {
        for (int i = _active.Count - 1; i >= 0; i--)
        {
            if (_active[i] == null) _active.RemoveAt(i);
        }
    }
}
