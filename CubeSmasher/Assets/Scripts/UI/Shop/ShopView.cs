using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Отображение магазина. Не знает о моделях: получает готовые строки через IShopView
/// и сообщает о нажатиях "Купить" через BuyRequested.
/// </summary>
public class ShopView : MonoBehaviour, IShopView
{
    [SerializeField] private UpgradeItemView _itemPrefab;
    [SerializeField] private Transform _itemsContainer;

    [Header("Кнопки управления")]
    [SerializeField] private Button _closeButton; // Крестик внутри окна магазина

    [Header("Скрывать на время магазина")]
    [Tooltip("HUD и нижнюю панель: назначить в инспекторе. Они прячутся при открытии и возвращаются при закрытии.")]
    [SerializeField] private GameObject[] _hideWhileOpen;

    // События открытия/закрытия окна: на них подписывается UIWiringInitializer (пауза, курсор)
    public event Action OnOpened;
    public event Action OnClosed;

    // IShopView: нажатие "Купить" по улучшению с данным id
    public event Action<string> BuyRequested;

    private readonly Dictionary<string, UpgradeItemView> _items = new Dictionary<string, UpgradeItemView>();

    [Header("Баланс игрока")]
    [Tooltip("Текст баланса в шапке окна. Пусто - объект создаётся сам, шрифт копируется у заголовка.")]
    [SerializeField] private TextMeshProUGUI _balanceText;

    // Последнее известное значение баланса: по нему карточка считает,
    // сколько не хватает до покупки.
    private double _balance;

    private void Awake()
    {
        if (_closeButton != null)
        {
            _closeButton.onClick.AddListener(Close);
        }

        EnsureBalanceLabel();
    }

    public void Open()
    {
        gameObject.SetActive(true);
        EnsureBalanceLabel();
        ApplyBalance();
        SetHidden(true);
        OnOpened?.Invoke();
    }

    public void Close()
    {
        gameObject.SetActive(false);
        SetHidden(false);
        OnClosed?.Invoke();
    }

    /// <summary>Прячет HUD и нижнюю панель, пока открыт магазин, и возвращает как было.</summary>
    private void SetHidden(bool hide)
    {
        if (_hideWhileOpen != null && _hideWhileOpen.Length > 0)
        {
            foreach (GameObject go in _hideWhileOpen)
            {
                if (go != null) go.SetActive(!hide);
            }
            return;
        }

        // Явный список не заполнен: скрываем верхнюю панель и нижнее меню.
        // Счётчик внутри не даст двум открытым окнам показать HUD раньше времени.
        CubeSmasher.UI.HudVisibility.Toggle(hide);
    }

    public void Render(string id, UpgradeRowData row)
    {
        UpgradeItemView item = GetOrCreateItem(id);
        item.UpdateData(row.Icon, row.Name, row.Level, row.Price,
                        row.CanAfford, row.IsMaxLevel, row.IsLocked, row.UnlockStage);
        item.SetLevelProgress(row.MaxLevel > 0 ? (float)row.Level / row.MaxLevel : 0f);
        item.SetDelta(row.Delta);

        // Порядок задаёт презентер: карточки выстраиваются по стадии открытия,
        // а не в том порядке, в каком их перебрал foreach
        item.transform.SetSiblingIndex(row.Order);
    }

    /// <summary>
    /// Апгрейд прокачан до максимума - карточка больше не нужна, убираем совсем.
    /// Оставлять её в списке незачем: купить нельзя, а место занимает.
    /// </summary>
    public void Hide(string id)
    {
        if (!_items.TryGetValue(id, out UpgradeItemView item)) return;

        if (item != null)
        {
            item.OnBuyClicked -= RaiseBuyRequested;
            Destroy(item.gameObject);
        }

        _items.Remove(id);
    }

    /// <summary>
    /// Баланс в шапке магазина. Вызывается претентером при каждом обновлении
    /// списка и при каждом изменении баланса.
    /// </summary>
    public void SetBalance(double balance)
    {
        _balance = balance;
        ApplyBalance();
    }

    private void ApplyBalance()
    {
        EnsureBalanceLabel();
        if (_balanceText == null) return;

        _balanceText.text = UiText.Get("shop.balance", NumberFormat.Short(_balance));
    }

    /// <summary>
    /// Создать текст баланса, если он не назначен в инспекторе.
    ///
    /// Почему в рантайме, а не в префабе: правка YAML префаба руками ломает
    /// ссылки, а поле _balanceText позволяет потом перенести объект в префаб
    /// и назначить в инспекторе - тогда создание не выполнится.
    ///
    /// Геометрия подобрана под ShopWindow из "my hud": Header занимает верхние
    /// 92 px, Content начинается примерно с 112 px, между ними и стоит строка.
    /// </summary>
    private void EnsureBalanceLabel()
    {
        if (_balanceText != null) return;

        TextMeshProUGUI sample = null;
        TextMeshProUGUI[] texts = GetComponentsInChildren<TextMeshProUGUI>(true);

        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && !string.IsNullOrEmpty(texts[i].text))
            {
                sample = texts[i];
                break;
            }
        }

        var go = new GameObject("BalanceLabel", typeof(RectTransform));
        go.transform.SetParent(transform, false);

        _balanceText = go.AddComponent<TextMeshProUGUI>();
        _balanceText.raycastTarget = false;
        _balanceText.enableWordWrapping = false;
        _balanceText.fontSize = 26f;
        _balanceText.alignment = TextAlignmentOptions.Left;
        _balanceText.color = new Color(1f, 1f, 1f, 0.85f);

        // Шрифт берём у существующего текста окна: у TMP по умолчанию может не
        // быть кириллицы в наборе глифов.
        if (sample != null)
        {
            _balanceText.font = sample.font;
            _balanceText.fontSharedMaterial = sample.fontSharedMaterial;
        }

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(28f, -70f);
        rect.sizeDelta = new Vector2(460f, 34f);

        Debug.Log("[Shop] текст баланса создан автоматически");
    }

    private UpgradeItemView GetOrCreateItem(string id)
    {
        if (!_items.TryGetValue(id, out UpgradeItemView item))
        {
            item = Instantiate(_itemPrefab, _itemsContainer);
            item.Initialize(id);
            item.OnBuyClicked += RaiseBuyRequested;
            _items.Add(id, item);
        }
        return item;
    }

    private void RaiseBuyRequested(string id)
    {
        BuyRequested?.Invoke(id);
    }

    private void OnDestroy()
    {
        if (_closeButton != null) _closeButton.onClick.RemoveAllListeners();
    }
}
