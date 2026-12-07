using UnityEngine;
using UnityEngine.UI;
using YG;

namespace CubeSmasher.UI
{
    /// <summary>
    /// Кнопка «убрать рекламу». Покупка НЕрасходуемая: id must exist в консоли
    /// разработчика Яндекс Игр (Монетизация -> Внутриигровые покупки) и там же
    /// стоять галка «расходуемая» = нет. Если id в консоли нет, payments.purchase()
    /// отклоняется, YG2 пишет "Purchase Failed" в консоль браузера, а игрок не
    /// видит вообще ничего — кнопка выглядит мёртвой.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class RemoveAdsButton : MonoBehaviour
    {
        // Регистр ВАЖЕН: payments.purchase() и PurchaseByID() сравнивают id
        // посимвольно с тем, что заведено в консоли разработчика. Здесь должно
        // стоять ровно то же написание, что в поле ID товара, — removeAd.
        private const string ProductId = "removeAd";

        private Button _button;
        private bool _wired;

        private void Awake()
        {
            _button = GetComponent<Button>();

            // Обработчик вешаем сразу и безусловно: он не зависит от состояния SDK.
            // Раньше всё висело на OnEnable -> Refresh, который падал на неготовом SDK.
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

        private void Refresh()
        {
            // Пока SDK не отдал данные, YG2.saves и PurchaseByID недоступны —
            // любое обращение к ним бросает исключение.
            if (!YG2.isSDKEnabled) return;

            if (!SafeAdsRemoved() && SafeIsOwned()) GrantAdsRemoval();
            if (SafeAdsRemoved()) gameObject.SetActive(false);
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

            Debug.LogError("[RemoveAds] покупка отклонена площадкой: " + purchasedId +
                           ". Проверь, что товар removeAd создан в консоли разработчика " +
                           "и отмечен как НЕрасходуемый, а цена совпадает.");
        }
    }
}
