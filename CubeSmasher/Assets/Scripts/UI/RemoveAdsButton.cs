using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YG;

namespace CubeSmasher.UI
{
    /// <summary>
    /// Кнопка «убрать рекламу». Товар НЕрасходуемый.
    ///
    /// ПРАВИЛО: флаг YG2.saves.isAdsRemoved только ВЫДАЁТСЯ, но никогда не
    /// отзывается. Кнопка видна, пока флаг не выставлен.
    ///
    /// Раньше здесь была обратная ветка: если флаг стоял, а площадка говорила
    /// «не куплено» — флаг снимался. Это оказалось ловушкой. Плагин в
    /// BuyPayments (Payments_js.js) консумировал покупку сразу после оплаты,
    /// из-за чего нерасходуемый товар исчезал у площадки навсегда. После
    /// перезапуска getPurchases() возвращал пусто, «самоизлечение» видело
    /// расхождение и стирало флаг — кнопка возвращалась, хотя игрок заплатил.
    ///
    /// Консумирование из BuyPayments убрано, отзыв флага тоже.
    ///
    /// ПРО Purchase.consumed. Это не признак «расходуемый товар» из консоли.
    /// Поле собирается в рантайме в InitPayments (Payments_js.js):
    /// consumed = true для каждого товара каталога, и сбрасывается в false,
    /// только если getPurchases() вернул покупку с этим productID.
    /// То есть consumed == false означает «игрок это КУПИЛ».
    /// Значение consumed в SettingsYG2.asset действует только на симуляцию
    /// в редакторе: на площадке каталог приходит из консоли разработчика.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class RemoveAdsButton : MonoBehaviour
    {
        // Регистр ВАЖЕН: payments.purchase() сравнивает id посимвольно с тем,
        // что заведено в консоли разработчика. Здесь ровно removeAd.
        private const string ProductId = "removeAd";

        private readonly List<Button> _subscribed = new List<Button>();

        private void Awake()
        {
            // Подписываемся на свой Button и на все вложенные: клик достаётся
            // ближайшему обработчику вверх по иерархии, а внутри RemoveAdButton
            // в сцене лежит лишний BtnGarage со своим Button.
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
        /// Показать или скрыть кнопку по состоянию покупки.
        ///
        /// Источников два: флаг в сейве игрока и ответ площадки getPurchases().
        /// Достаточно любого — покупка нерасходуемая, и настоящий владелец
        /// должен получить отключение рекламы даже со стёртым кэшем.
        /// Обратного действия (снять флаг) здесь нет намеренно.
        /// </summary>
        private void Refresh()
        {
            if (!YG2.isSDKEnabled) return;

            bool owned = SafeIsOwned();
            bool removed = SafeAdsRemoved();

            Debug.Log("[RemoveAds] состояние: sdk=" + YG2.isSDKEnabled +
                      ", owned=" + owned +
                      ", adsRemoved=" + removed +
                      ", catalog=" + CatalogSize());

            if (owned && !removed)
            {
                // Куплено, а флаг потерян (другое устройство, очищенный кэш).
                Debug.Log("[RemoveAds] площадка подтвердила покупку — включаю отключение рекламы");
                GrantAdsRemoval();
                removed = true;
            }

            // Кнопка нужна, пока реклама НЕ отключена.
            gameObject.SetActive(!removed);
        }

        private static int CatalogSize()
        {
            try { return YG2.purchases != null ? YG2.purchases.Length : -1; }
            catch { return -1; }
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
