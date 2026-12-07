using UnityEngine;
using UnityEngine.UI;
using YG;

namespace CubeSmasher.UI
{
    /// <summary>
    /// Кнопка «убрать рекламу». Товар НЕрасходуемый.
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

        private Button _button;
        private bool _wired;

        /// <summary>
        /// Отключение рекламы выдано в этом сеансе. Нужен, чтобы «самоизлечение»
        /// в Refresh не отобрало покупку обратно. Плагин в
        /// Payments_yandexPlatform.OnPurchaseSuccess сам ставит
        /// PurchaseByID(id).consumed = true, то есть сразу после покупки
        /// площадка в глазах IsOwned() выглядит как «не куплено», и без этого
        /// флага браузерная ветка сняла бы флаг isAdsRemoved и сохранила сейв.
        /// </summary>
        private static bool _grantedThisSession;

        private void Awake()
        {
            _button = GetComponent<Button>();

            if (_button != null)
            {
                _button.onClick.AddListener(OnClick);
                _wired = true;
            }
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
            if (_wired && _button != null) _button.onClick.RemoveListener(OnClick);
        }

        private void OnClick()
        {
            Debug.Log("[RemoveAds] клик получен, sdk=" + YG2.isSDKEnabled +
                      ", adsRemoved=" + SafeAdsRemoved() +
                      ", owned=" + SafeIsOwned());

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

            // Диагностика: по одной строке видно, откуда взялось состояние.
            // catalog — сколько товаров вернула площадка. Если 0, покупки
            // ещё не пришли и судить о владении нельзя.
            Debug.Log("[RemoveAds] состояние: sdk=" + YG2.isSDKEnabled +
                      ", owned=" + owned +
                      ", adsRemoved=" + removed +
                      ", catalog=" + (YG2.purchases != null ? YG2.purchases.Length : -1));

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
