using UnityEngine;
using UnityEngine.EventSystems;

namespace CubeSmasher.UI
{
    /// <summary>
    /// Показывает обычный курсор мыши, когда он находится НАД интерфейсом,
    /// и снова прячет, когда уходит в игровое поле.
    ///
    /// Зачем. В игре Cursor.visible = false (HammerCaster.Start), а «курсором»
    /// служит 3D-молот, который догоняет точку под мышью через Lerp
    /// (HammerCast.Move, _followSpeed = 25). На ходу он отстаёт, и попасть
    /// по кнопке становится делом случая.
    ///
    /// Почему так, а не панелями вокруг кнопок. Панель-триггер нужно расставить
    /// руками на 6+ кнопок, она разъезжается при смене разрешения и не работает
    /// для попапов, которые создаются в рантайме (магазин, скины, настройки,
    /// оффлайн-награда). EventSystem.IsPointerOverGameObject() знает про любой
    /// активный UI сразу, включая только что открытые окна, и не требует
    /// ничего расставлять в сцене.
    ///
    /// Ничего не надо вешать в сцену: объект создаётся сам при старте игры
    /// и живёт всю сессию.
    /// </summary>
    public class PointerCursorOverUI : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("[PointerCursorOverUI]");
            go.AddComponent<PointerCursorOverUI>();
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            bool overUI = IsPointerOverUI();

            if (Cursor.visible != overUI) Cursor.visible = overUI;

            // Курсор не должен быть залочен: при lockState == Locked он не рисуется,
            // даже когда Cursor.visible == true.
            if (overUI && Cursor.lockState != CursorLockMode.None)
                Cursor.lockState = CursorLockMode.None;
        }

        private static bool IsPointerOverUI()
        {
            EventSystem es = EventSystem.current;
            if (es == null) return false;

            // Мышь и перо
            if (es.IsPointerOverGameObject()) return true;

            // Касания: на мобильном у каждого пальца свой pointerId
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    if (es.IsPointerOverGameObject(Input.GetTouch(i).fingerId)) return true;
                }
            }

            return false;
        }
    }
}
