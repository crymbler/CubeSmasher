using System;
using UnityEngine;

/// <summary>
/// Данные одной строки магазина для отображения. Без ссылок на модели.
/// </summary>
public struct UpgradeRowData
{
    public string Name;
    public Sprite Icon;
    public int Level;
    public int MaxLevel;
    public double Price;
    public int UnlockStage;
    public bool IsLocked;
    public bool IsMaxLevel;
    public bool CanAfford;
    public string Delta;

    /// <summary>Позиция карточки в списке: меньше - выше. Задаёт презентер.</summary>
    public int Order;
}

/// <summary>
/// Контракт View магазина. Презентер работает только с ним.
/// </summary>
public interface IShopView
{
    /// <summary>Игрок нажал "Купить" у улучшения с данным id.</summary>
    event Action<string> BuyRequested;

    /// <summary>Обновить строку улучшения (создаёт строку, если её ещё нет).</summary>
    void Render(string id, UpgradeRowData row);

    /// <summary>Убрать карточку из списка: апгрейд прокачан до максимума.</summary>
    void Hide(string id);

    /// <summary>
    /// Показать баланс игрока в шапке магазина. HUD на время магазина скрыт
    /// (ShopView.SetHidden -> HudVisibility), поэтому сумму игрок видит здесь.
    /// </summary>
    void SetBalance(double balance);
}
