using TMPro;
using UnityEngine;

namespace CubeSmasher.UI
{
    public class LocalizedUiLabel : MonoBehaviour
    {
        [SerializeField] private TMP_Text _label;
        [SerializeField] private string _key;

        public void Refresh()
        {
            if (_label == null || string.IsNullOrEmpty(_key)) return;

            // Подпись не должна ронять инициализацию всей сцены:
            // Refresh вызывается из UIWiringInitializer.Initialize -> Bootstrapper.Awake.
            try
            {
                _label.text = UiText.Get(_key);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[LocalizedUiLabel] '{_key}': {e}");
            }
        }
    }
}
