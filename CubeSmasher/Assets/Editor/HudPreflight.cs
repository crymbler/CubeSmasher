using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CubeSmasher.EditorTools
{
    /// <summary>
    /// Проверка и починка нижней навигации HUD.
    ///
    /// ЗАЧЕМ. Сцена собрана руками: кнопки навигации (BtnShop/BtnSkins/BtnSettings/BtnGarage)
    /// оказались вложены в мусорные обёртки Panel* внутри BottomNav, а вторая BtnGarage лежит
    /// в RemoveAdButton. Генератор HudBuilderTool ждёт плоский BottomNav/Row с GridLayoutGroup,
    /// и Bootstrapper ссылается на кнопки по имени. Пока структура не совпадает с ожидаемой,
    /// часть кнопок остаётся без обработчиков, а часть — поверх/под чужими панелями.
    ///
    /// МЕНЮ: Tools → CubeSmasher → HUD Preflight → Report / Fix Nav Row
    /// Оба пункта работают с открытой сценой и поддерживают Undo (Ctrl+Z).
    /// </summary>
    public static class HudPreflight
    {
        private static readonly string[] NavButtons = { "BtnGarage", "BtnShop", "BtnSkins", "BtnSettings" };

        // Поля Bootstrapper, без которых меню работает наполовину
        private static readonly string[] RequiredRefs =
        {
            "_topHudView", "_shopView", "_garageView",
            "_openShopButton", "_openGarageButton", "_openSkinsButton", "_openSettingsButton",
            "_settingsView", "_cosmeticShopView", "_offlineRewardPopup"
        };

        // ------------------------------------------------------------------
        // Отчёт
        // ------------------------------------------------------------------

        [MenuItem("Tools/CubeSmasher/HUD Preflight/Report", false, 0)]
        public static void Report()
        {
            var sb = new StringBuilder("[HUD-PREFLIGHT]\n");
            int errors = 0;
            int warns = 0;

            Transform nav = FindOne("BottomNav");
            Transform row = nav != null ? nav.Find("Row") : null;

            sb.AppendLine("— Навигация —");
            if (nav == null)
            {
                sb.AppendLine("  x BottomNav не найден в открытой сцене");
                errors++;
            }
            else if (row == null)
            {
                sb.AppendLine("  x нет BottomNav/Row — кнопки стоят вразнобой по обёрткам Panel*");
                sb.AppendLine("    лечится: Tools → CubeSmasher → HUD Preflight → Fix Nav Row");
                errors++;
            }
            else
            {
                var grid = row.GetComponent<GridLayoutGroup>();
                if (grid == null)
                {
                    sb.AppendLine("  x Row без GridLayoutGroup — кнопки налезут друг на друга");
                    errors++;
                }
                else
                {
                    sb.AppendLine("  v Row: GridLayoutGroup cell " + grid.cellSize +
                                  ", spacing " + grid.spacing +
                                  ", колонок " + grid.constraintCount);
                }
            }

            foreach (string name in NavButtons)
            {
                List<Transform> found = FindAll(name);
                if (found.Count == 0)
                {
                    sb.AppendLine("  x " + name + ": не найдена");
                    errors++;
                    continue;
                }

                if (found.Count > 1)
                {
                    sb.AppendLine("  x " + name + ": дубликатов " + found.Count);
                    foreach (Transform t in found) sb.AppendLine("      " + PathOf(t));
                    errors++;
                    continue;
                }

                Transform btnT = found[0];
                var btn = btnT.GetComponent<Button>();
                string where = PathOf(btnT);

                if (btn == null)
                {
                    sb.AppendLine("  x " + name + ": нет компонента Button (" + where + ")");
                    errors++;
                }
                else if (!btn.interactable)
                {
                    sb.AppendLine("  ! " + name + ": interactable = false (" + where + ")");
                    warns++;
                }
                else if (row != null && btnT.parent != row)
                {
                    sb.AppendLine("  x " + name + ": не в Row (" + where + ")");
                    errors++;
                }
                else
                {
                    sb.AppendLine("  v " + name + " -> " + where);
                }
            }

            if (nav != null)
            {
                foreach (Transform child in nav)
                {
                    if (child.name.StartsWith("Panel"))
                    {
                        sb.AppendLine("  ! мусорная обёртка в BottomNav: " + PathOf(child));
                        warns++;
                    }
                }
            }

            sb.AppendLine("— Bootstrapper —");
            Component boot = FindComponent("Bootstrapper");
            if (boot == null)
            {
                sb.AppendLine("  ! Bootstrapper в сцене не найден (это ок для игровой сцены, но не для Boot)");
                warns++;
            }
            else
            {
                var so = new SerializedObject(boot);
                foreach (string field in RequiredRefs)
                {
                    SerializedProperty p = so.FindProperty(field);
                    if (p == null)
                    {
                        sb.AppendLine("  ! поле " + field + " отсутствует в классе");
                        warns++;
                    }
                    else if (p.objectReferenceValue == null)
                    {
                        sb.AppendLine("  x " + field + " = null");
                        errors++;
                    }
                }

                SerializedProperty labels = so.FindProperty("_navLabels");
                if (labels != null && labels.isArray)
                {
                    int size = labels.arraySize;
                    int empty = 0;
                    for (int i = 0; i < size; i++)
                    {
                        if (labels.GetArrayElementAtIndex(i).objectReferenceValue == null) empty++;
                    }

                    if (size != NavButtons.Length || empty > 0)
                    {
                        sb.AppendLine("  x _navLabels: " + size + " шт., пустых " + empty +
                                      " (ожидается " + NavButtons.Length + ")");
                        errors++;
                    }
                    else
                    {
                        sb.AppendLine("  v _navLabels: " + size + " шт.");
                    }
                }
            }

            sb.AppendLine("— Перехват тапов —");
            int blockers = 0;
            foreach (var g in Object.FindObjectsOfType<Graphic>(true))
            {
                if (g == null || !g.raycastTarget || !g.isActiveAndEnabled) continue;
                var rt = g.rectTransform;
                Vector2 size = rt.rect.size;
                if (size.x < 600f || size.y < 1200f) continue; // мелочь не перекрывает экран целиком
                if (blockers >= 8) break;
                sb.AppendLine("  ! полноэкранный raycast-target: " + PathOf(rt));
                blockers++;
                warns++;
            }
            if (blockers == 0) sb.AppendLine("  v полноэкранных перехватчиков не видно");

            sb.AppendLine("— Итог —");
            sb.AppendLine("  ошибок: " + errors + ", предупреждений: " + warns);

            if (errors > 0) Debug.LogError(sb.ToString());
            else if (warns > 0) Debug.LogWarning(sb.ToString());
            else Debug.Log(sb.ToString());
        }

        // ------------------------------------------------------------------
        // Починка
        // ------------------------------------------------------------------

        [MenuItem("Tools/CubeSmasher/HUD Preflight/Fix Nav Row", false, 1)]
        public static void FixNavRow()
        {
            Transform nav = FindOne("BottomNav");
            if (nav == null)
            {
                Debug.LogError("[HUD-FIX] В открытой сцене нет BottomNav — откройте сцену с HUD.");
                return;
            }

            Undo.RegisterFullObjectHierarchyUndo(nav.gameObject, "Fix Nav Row");

            // --- Row -----------------------------------------------------
            Transform row = nav.Find("Row");
            if (row == null)
            {
                var rowGo = new GameObject("Row", typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(rowGo, "Create Row");
                row = rowGo.transform;
                Undo.SetTransformParent(row, nav, "Create Row");
                row.localScale = Vector3.one;
            }

            var rt = (RectTransform)row;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 24f);

            GridLayoutGroup grid = row.GetComponent<GridLayoutGroup>();
            if (grid == null) grid = Undo.AddComponent<GridLayoutGroup>(row.gameObject);
            grid.cellSize = new Vector2(120f, 120f);
            grid.spacing = new Vector2(20f, 0f);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = NavButtons.Length;

            ContentSizeFitter fitter = row.GetComponent<ContentSizeFitter>();
            if (fitter == null) fitter = Undo.AddComponent<ContentSizeFitter>(row.gameObject);
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // --- Кнопки --------------------------------------------------
            var buttons = new Dictionary<string, Button>();

            for (int i = 0; i < NavButtons.Length; i++)
            {
                string name = NavButtons[i];
                List<Transform> found = FindAll(name);
                if (found.Count == 0)
                {
                    Debug.LogWarning("[HUD-FIX] " + name + " не найдена — создайте её вручную из Button_Icon.prefab");
                    continue;
                }

                // Приоритет: уже в Row, потом под BottomNav, потом первая найденная
                Transform chosen = null;
                foreach (Transform t in found) if (t.parent == row) { chosen = t; break; }
                if (chosen == null) foreach (Transform t in found) if (t.IsChildOf(nav)) { chosen = t; break; }
                if (chosen == null) chosen = found[0];

                if (found.Count > 1)
                {
                    var sb = new StringBuilder("[HUD-FIX] " + name + ": дубликаты, оставляю " + PathOf(chosen) + "\n");
                    foreach (Transform t in found) if (t != chosen) sb.AppendLine("    лишний: " + PathOf(t));
                    Debug.LogWarning(sb.ToString());
                }

                Transform wrapper = chosen.parent;
                if (wrapper != row)
                {
                    Undo.SetTransformParent(chosen, row, "Reparent " + name);
                    chosen.localScale = Vector3.one;

                    // Пустую обёртку Panel* убираем, чтобы она не перекрывала тапы
                    if (wrapper != null && wrapper != nav && wrapper.childCount == 0 &&
                        wrapper.name.StartsWith("Panel"))
                    {
                        Undo.DestroyObjectImmediate(wrapper.gameObject);
                    }
                }

                chosen.SetSiblingIndex(i);

                var btnRt = (RectTransform)chosen;
                btnRt.anchorMin = new Vector2(0.5f, 0.5f);
                btnRt.anchorMax = new Vector2(0.5f, 0.5f);

                // Подпись под кнопкой: pivot сверху, чуть ниже нижнего края
                Transform caption = chosen.Find("Caption");
                if (caption != null)
                {
                    var crt = (RectTransform)caption;
                    crt.anchorMin = new Vector2(0.5f, 0f);
                    crt.anchorMax = new Vector2(0.5f, 1f);
                    crt.pivot = new Vector2(0.5f, 1f);
                    crt.anchoredPosition = new Vector2(0f, -8f);
                    crt.sizeDelta = new Vector2(160f, 30f);
                }

                var b = chosen.GetComponent<Button>();
                if (b != null)
                {
                    if (!b.interactable) b.interactable = true;
                    buttons[name] = b;
                }
            }

            // --- Ссылки в Bootstrapper -----------------------------------
            Component boot = FindComponent("Bootstrapper");
            if (boot == null)
            {
                Debug.LogWarning("[HUD-FIX] Bootstrapper в сцене не найден — ссылки на кнопки придётся назначить вручную.");
            }
            else
            {
                var so = new SerializedObject(boot);
                Assign(so, "_openGarageButton", Get(buttons, "BtnGarage"));
                Assign(so, "_openShopButton", Get(buttons, "BtnShop"));
                Assign(so, "_openSkinsButton", Get(buttons, "BtnSkins"));
                Assign(so, "_openSettingsButton", Get(buttons, "BtnSettings"));

                SerializedProperty labels = so.FindProperty("_navLabels");
                if (labels != null && labels.isArray)
                {
                    labels.arraySize = NavButtons.Length;
                    for (int i = 0; i < NavButtons.Length; i++)
                    {
                        Button b = Get(buttons, NavButtons[i]);
                        Object label = b != null ? FindLabelComponent(b.transform) : null;
                        labels.GetArrayElementAtIndex(i).objectReferenceValue = label;
                    }
                }

                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(boot);
            }

            EditorSceneManager.MarkSceneDirty(nav.gameObject.scene);
            Selection.activeGameObject = nav.gameObject;

            Debug.Log("[HUD-FIX] Готово: BottomNav/Row собран, кнопки переставлены, ссылки Bootstrapper обновлены. " +
                      "Сохраните сцену (Ctrl+S), прогоните Report и пересоберите WebGL.");
        }

        // ------------------------------------------------------------------
        // Мелочи
        // ------------------------------------------------------------------

        private static void Assign(SerializedObject so, string field, Object value)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning("[HUD-FIX] нет поля " + field);
                return;
            }

            if (value != null) p.objectReferenceValue = value;
        }

        private static Button Get(Dictionary<string, Button> map, string key)
        {
            Button b;
            return map.TryGetValue(key, out b) ? b : null;
        }

        /// <summary>Компонент LocalizedUiLabel ищем по имени типа — не тащим зависимость от namespace.</summary>
        private static Object FindLabelComponent(Transform root)
        {
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb != null && mb.GetType().Name == "LocalizedUiLabel") return mb;
            }

            return null;
        }

        private static Transform FindOne(string name)
        {
            foreach (var t in Object.FindObjectsOfType<Transform>(true))
            {
                if (t.name == name) return t;
            }

            return null;
        }

        private static List<Transform> FindAll(string name)
        {
            var result = new List<Transform>();
            foreach (var t in Object.FindObjectsOfType<Transform>(true))
            {
                if (t.name == name) result.Add(t);
            }

            return result;
        }

        private static Component FindComponent(string typeName)
        {
            foreach (var mb in Object.FindObjectsOfType<MonoBehaviour>(true))
            {
                if (mb != null && mb.GetType().Name == typeName) return mb;
            }

            return null;
        }

        private static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            Transform cur = t.parent;
            while (cur != null)
            {
                sb.Insert(0, cur.name + "/");
                cur = cur.parent;
            }

            return sb.ToString();
        }
    }
}
