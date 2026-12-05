using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using YG;

// Диагностический оверлей. В релиз НЕ идёт: рисует чёрный прямоугольник
// поверх половины экрана.
//
// Включение: Player Settings -> Other Settings -> Scripting Define Symbols,
// платформа WebGL, добавить CS_DIAG_OVERLAY. Без этого символа класс не
// компилируется вообще и в билд не попадает.
#if CS_DIAG_OVERLAY

namespace CubeSmasher.Diagnostics
{
    /// <summary>
    /// Временная диагностика для сборки WebGL на площадке.
    ///
    /// Зачем: в консоли браузера на Яндекс Играх нет ни одной ошибки Unity — значит,
    /// понять «где рвётся» (ввод не доходит до канваса / игра на паузе / UI перекрыт)
    /// по логам нельзя. Этот скрипт печатает состояние прямо на экран и в консоль.
    ///
    /// Включается сам при старте любой сцены, ставить в сцену ничего не нужно.
    /// В релиз не идёт — удалить файл перед публикацией
    /// (или оставить: он безвреден, но лишний вес).
    ///
    /// Как читать:
    ///   frames растёт            — игровой цикл живой;
    ///   Time.timeScale = 0       — игра на паузе (PauseGameYG / YG2.PauseGame);
    ///   taps = 0 после нажатий   — тапы вообще не доходят до Unity (проблема в HTML/iframe);
    ///   taps растёт, но кнопки
    ///   не реагируют             — проблема внутри игры (EventSystem, оверлей, raycast).
    /// </summary>
    public class WebGLDiagnostics : MonoBehaviour
    {
        private const string Prefix = "[DIAG]";
        private const float LogInterval = 2f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            // Без дублей при перезагрузке сцены.
            if (FindAnyObjectByType<WebGLDiagnostics>() != null)
                return;

            var go = new GameObject("~WebGLDiagnostics");
            DontDestroyOnLoad(go);
            go.AddComponent<WebGLDiagnostics>();
        }

        private int _frames;
        private int _taps;
        private float _fpsTimer;
        private float _logTimer;
        private float _fps;
        private float _worstDelta;
        private string _lastTap = "нет тапов";
        private string _lastRaycast = "-";
        private readonly List<RaycastResult> _hits = new List<RaycastResult>(8);

        private void Update()
        {
            _frames++;

            _fpsTimer += Time.unscaledDeltaTime;
            if (Time.unscaledDeltaTime > _worstDelta)
                _worstDelta = Time.unscaledDeltaTime;

            if (_fpsTimer >= 0.5f)
            {
                _fps = _frames / _fpsTimer;
                _frames = 0;
                _fpsTimer = 0f;
            }

            HandlePointer();

            _logTimer += Time.unscaledDeltaTime;
            if (_logTimer >= LogInterval)
            {
                _logTimer = 0f;
                Debug.Log(Prefix + " " + BuildReport());
            }
        }

        private void HandlePointer()
        {
            Vector2 pos;
            bool pressed = false;

            if (Input.touchCount > 0)
            {
                Touch t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began)
                {
                    pos = t.position;
                    pressed = true;
                }
                else pos = t.position;
            }
            else
            {
                pos = Input.mousePosition;
                pressed = Input.GetMouseButtonDown(0);
            }

            if (!pressed)
                return;

            _taps++;
            _lastTap = $"#{_taps} ({Mathf.RoundToInt(pos.x)},{Mathf.RoundToInt(pos.y)})";
            _lastRaycast = DescribeRaycast(pos);

            Debug.Log(Prefix + " TAP " + _lastTap + " -> " + _lastRaycast);
        }

        private string DescribeRaycast(Vector2 pos)
        {
            var es = EventSystem.current;
            if (es == null)
                return "EventSystem.current = NULL (UI не может получать клики)";

            _hits.Clear();
            var data = new PointerEventData(es) { position = pos };
            es.RaycastAll(data, _hits);

            if (_hits.Count == 0)
                return "под пальцем нет UI (пусто)";

            string result = _hits.Count + " UI: ";
            for (int i = 0; i < _hits.Count && i < 4; i++)
            {
                var go = _hits[i].gameObject;
                result += go.name + " [" + Path(go) + "] ";
            }
            return result;
        }

        private static string Path(GameObject go)
        {
            string path = go.name;
            var t = go.transform.parent;
            int guard = 0;
            while (t != null && guard++ < 6)
            {
                path = t.name + "/" + path;
                t = t.parent;
            }
            return path;
        }

        private string BuildReport()
        {
            var es = EventSystem.current;
            string esState = es == null
                ? "NULL"
                : es.name + (es.enabled ? " on" : " OFF") +
                  (es.gameObject.activeInHierarchy ? "" : " (inactive)");

            return string.Format(
                "frames ok | fps {0:0} | worst dt {1:0.000}s | timeScale {2} | " +
                "unscaled {3:0.0}s | taps {4} | lastTap {5} | lastRay {6} | " +
                "EventSystem {7} | YG2.pause {8} | YG2.focus {9} | AudioListener.pause {10} | " +
                "screen {11}x{12}",
                _fps,
                _worstDelta,
                Time.timeScale,
                Time.unscaledTime,
                _taps,
                _lastTap,
                _lastRaycast,
                esState,
                SafePause(),
                SafeFocus(),
                AudioListener.pause,
                Screen.width,
                Screen.height);

            string SafePause()
            {
                try { return YG2.isPauseGame.ToString(); }
                catch { return "?"; }
            }

            string SafeFocus()
            {
                try { return YG2.isFocusWindowGame.ToString(); }
                catch { return "?"; }
            }
        }

        private void OnGUI()
        {
            GUI.depth = -100;

            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(11, Screen.height / 60),
                wordWrap = true,
                richText = false
            };

            string text =
                "DIAG  tScale=" + Time.timeScale +
                "  taps=" + _taps +
                "  fps=" + Mathf.RoundToInt(_fps) +
                "  worst=" + _worstDelta.ToString("0.00") + "s" +
                "\nlast tap: " + _lastTap +
                "\nray: " + _lastRaycast +
                "\nEventSystem: " + (EventSystem.current == null
                    ? "NULL"
                    : EventSystem.current.name + (EventSystem.current.enabled ? " on" : " OFF"));

            var rect = new Rect(8, 8, Screen.width * 0.9f, Screen.height * 0.55f);
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;

            style.normal.textColor = Color.yellow;
            GUI.Label(new Rect(rect.x + 8, rect.y + 6, rect.width - 16, rect.height), text, style);
        }
    }
}
#endif
