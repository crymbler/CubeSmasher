using UnityEngine;
using YG;

namespace CubeSmasher.Infrastructure
{
    /// <summary>
    /// Межстраничная реклама. Одна точка входа и один кулдаун на всю игру.
    /// Вызывается при закрытии окон; чаще раза в минуту не показываем.
    /// </summary>
    public static class InterstitialAds
    {
        private const float Cooldown = 60f;

        private static float _nextAllowedTime;

        public static void ShowIfAllowed()
        {
            if (YG2.saves.isAdsRemoved) return;
            if (YG2.nowAdsShow || !YG2.isTimerAdvCompleted) return;
            if (Time.unscaledTime < _nextAllowedTime) return;

            _nextAllowedTime = Time.unscaledTime + Cooldown;

            if (AdCountdownPanel.Instance != null)
                AdCountdownPanel.Instance.Play(YG2.InterstitialAdvShow);
            else
                YG2.InterstitialAdvShow();
        }
    }
}
