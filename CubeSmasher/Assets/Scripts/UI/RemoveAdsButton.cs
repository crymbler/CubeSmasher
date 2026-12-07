using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YG;

namespace CubeSmasher.UI
{
    /// <summary>
    /// Кнопка «убрать рекламу». Товар НЕрасходуемый.
    ///
    /// ПРО ВЛОЖЕННЫЕ КНОПКИ. В сцене внутрь RemoveAdButton засунут лишний
    /// BtnGarage (140x120, sprite voxel_btn_pink) со своим собственным Button
    /// и ButtonClickSound. Видимая игроку розовая плитка — это именно он,
    /// а не родитель. Событие клика достаётся БЛИЖАЙШЕМУ обработчику вверх
    /// по иерархии, поэтому клик по плитке уходил в BtnGarage: звук играл,
    /// а RemoveAdsButton на родителе не получал ничего.
    ///
    /// Поэтому подписываемся на ВСЕ Button в поддереве, а не только на свой.
    /// За один клик срабатывает ровно один Button, так что двойного вызова нет.
    /// Правильное лечение — убрать BtnGarage из RemoveAdButton:
    /// Tools → CubeSmasher → HUD Preflight → Fix Nav Row.
    ///
    /// ВАЖНО ПРО Purchase.consumed. Это не признак «расходуемый товар» из
    /// консоли разработчика. Поле собирается в рантайме в InitPayments
    /// (Assets/PluginYourGames/Modules/Payments/Scripts/Editor/CopyCode/Payments_js.js):
    /// площадка отдаёт getCatalog() и getPurchases(), и для каждого товара
    /// каталога ставится consumed = true, а если в getPurchases() нашлась
    /// покупка с этим productID — consumed = false.
    ///
    /// То есть consumed == false означает «игрок это КУПИЛ».
    /// Значение consumed в SettingsYG2.asset влияет только на симуляцию
    /// в редакторе: на площадке каталог приходит из консоли разработчика.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class RemoveAdsButton : MonoBehaviour
    {
        // Регистр ВАЖЕН: payments.purchase() сравнивает id посимвольно с тем,
        // что заведено в консоли разработчика. Здесь ровно removeAd.
        private const string ProductId = "removeAd";

        private readonly List<Button> _subscribed = new List<Button>();

        private Button _button;

        private static bool _grantedThisSession;

        private void Awake()
        {
            _button = GetComponent<Button>();

            // Собираем свой Button и все вложенные: клик может достаться любому
            // из них, а обработчик должен быть общий.
            Button[] all = GetComponentsInChildren<Button>(true);

            for (int i = 0; i < all.Length; i++)
            {
                Button b = all[i];
                if (b == null) continue;

                b.onClick.RemoveListener(OnClick);
                b.onClick.AddListener(OnClick);
                _subscribed.Add(b);
            }

            var names = new List<string>();
            for (int i = 0; i < _subscribed.Count; i++) names.Add(_subscribed[i].name);

            Debug.Log("[RemoveAds] подписан на кнопок: " + _subscribed.Count +
                      " [" + string.Join(", ", names.ToArray()) + "]");
        }

        private void OnEnable()
        {
            YG2.onPurchaseSuccess += OnPurchaseSuccess;
            YG2.onPurchaseFailed += OnPurchaseFailed;
            YG2.onGetSDKData += Refresh;
            YG2.onGetPayments += Refresh;

            Refresh();
        }

        private void OnDisable()
        {
            YG2.onPurchaseSuccess -= OnPurchaseSuccess;
            YG2.onPurchaseFailed -= OnPurchaseFailed;
            YG2.onGetSDKData -= Refresh;
            YG2.onGetPayments -= Refresh;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _subscribed.Count; i++)
            {
                if (_subscribed[i] != null) _subscribed[i].onClick.RemoveListener(OnClick);
            }

            _subscribed.Clear();
        }

        private void OnClick()
        {
            Debug.Log("[RemoveAds] клик получен, sdk=" + YG2.isSDKEnabled +
                      ", adsRemoved=" + SafeAdsRemoved() +
                      ", owned=" + SafeIsOwned() +
                      ", catalog=" + CatalogSize());

            if (!YG2.isSDKEnabled)
            {
                Debug.LogWarning("[RemoveAds] SDK ещё не готов — покупка не отправлена");
                return;
            }

            if (SafeAdsRemoved())
            {
                Debug.LogWarning("[RemoveAds] реклама уже отключена, покупка не отправлена");
                Refresh();
                return;
            }

            Debug.Log("[RemoveAds] отправка покупки " + ProductId);
            YG2.BuyPayments(ProductId);
        }

        /// <summary>
        /// Сверить локальный флаг с тем, что говорит площадка, и показать/скрыть кнопку.
        ///
        /// Площадка — источник правды для нерасходуемого товара: getPurchases()
        /// возвращает его при каждом запуске, на любом устройстве.
        /// </summary>
        private void Refresh()
        {
            if (!YG2.isSDKEnabled) return;

            bool owned = SafeIsOwned();        // площадка подтверждает покупку
            bool removed = SafeAdsRemoved();   // флаг в сейве игрока

            Debug.Log("[RemoveAds] состояние: sdk=" + YG2.isSDKEnabled +
                      ", owned=" + owned +
                      ", adsRemoved=" + removed +
                      ", catalog=" + CatalogSize());

            if (owned && !removed)
            {
                // Куплено, а флаг потерян (новое устройство, стёртый сейв) — восстанавливаем
                Debug.Log("[RemoveAds] площадка подтвердила покупку — включаю отключение рекламы");
                GrantAdsRemoval();
                removed = true;
            }
            else if (!owned && removed && !_grantedThisSession && PlatformConfirmsNotOwned())
            {
                // Обратная ситуация: флаг стоит, а покупки нет. Так бывает после
                // ошибочной выдачи в старых сборках. Площадка ЯВНО ответила, что
                // товар не куплен (consumed == true при непустом каталоге),
                // поэтому флаг снимаем — иначе кнопка исчезает навсегда.
                Debug.LogWarning("[RemoveAds] флаг isAdsRemoved стоял без покупки — снимаю");
                ClearAdsFlag();
                removed = false;
            }

            // Кнопка нужна, пока реклама НЕ отключена. removed == true значит
            // «реклама убрана» — тогда кнопку и прячем.
            gameObject.SetActive(!removed);
        }

        private static int CatalogSize()
        {
            try { return YG2.purchases != null ? YG2.purchases.Length : -1; }
            catch { return -1; }
        }

        /// <summary>Площадка вернула каталог и явно сказала, что товар не куплен.</summary>
        private static bool PlatformConfirmsNotOwned()
        {
            try
            {
                if (YG2.purchases == null || YG2.purchases.Length == 0) return false;

                var purchase = YG2.PurchaseByID(ProductId);
                if (purchase == null) return false;

                // true = в getPurchases() записи нет, то есть не куплено
                return purchase.consumed;
            }
            catch
            {
                return false;
            }
        }

        private bool SafeAdsRemoved()
        {
            try { return YG2.saves.isAdsRemoved; }
            catch { return false; }
        }

        private static bool SafeIsOwned()
        {
            try
            {
                var purchase = YG2.PurchaseByID(ProductId);
                return purchase != null && !purchase.consumed;
            }
            catch
            {
                return false;
            }
        }

        private static void GrantAdsRemoval()
        {
            _grantedThisSession = true;

            try
            {
                YG2.saves.isAdsRemoved = true;
                YG2.SaveProgress();
            }
            catch (System.Exception e)
            {
                Debug.LogError("[RemoveAds] не удалось сохранить статус: " + e);
            }
        }

        private static void ClearAdsFlag()
        {
            try
            {
                YG2.saves.isAdsRemoved = false;
                YG2.SaveProgress();
            }
            catch (System.Exception e)
            {
                Debug.LogError("[RemoveAds] не удалось сбросить статус: " + e);
            }
        }

        private void OnPurchaseSuccess(string purchasedId)
        {
            if (purchasedId != ProductId) return;

            Debug.Log("[RemoveAds] покупка подтверждена: " + purchasedId);
            GrantAdsRemoval();
            Refresh();
        }

        private void OnPurchaseFailed(string purchasedId)
        {
            if (purchasedId != ProductId) return;

            Debug.LogError("[RemoveAds] покупка отклонена площадкой: " + purchasedId);
        }
    }
}
