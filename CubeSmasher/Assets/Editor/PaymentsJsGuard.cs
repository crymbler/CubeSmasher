using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace CubeSmasher.EditorTools
{
    /// <summary>
    /// Страховка для Payments_js.js из плагина YG2.
    ///
    /// Проблема. Плагин в BuyPayments безусловно вызывает ConsumePurchase
    /// сразу после оплаты, а consumePurchase УДАЛЯЕТ покупку у площадки
    /// без возможности восстановления. Для нерасходуемого товара (снятие
    /// рекламы, платные скины) это неверно: после перезапуска getPurchases()
    /// возвращает пусто, и игра считает товар некупленным.
    ///
    /// Правка сделана прямо в файле плагина, но при обновлении YG2 папка
    /// PluginYourGames заменяется целиком и правка исчезает — молча, без
    /// ошибок. Этот скрипт при каждой загрузке проекта проверяет файл и,
    /// если консумирование вернулось, убирает его сам.
    ///
    /// Файл лежит в Assets/Editor и в сборку не попадает.
    /// </summary>
    public static class PaymentsJsGuard
    {
        private const string FilePath =
            "Assets/PluginYourGames/Modules/Payments/Scripts/Editor/CopyCode/Payments_js.js";

        private const string FunctionName = "function BuyPayments(id)";

        [InitializeOnLoadMethod]
        private static void OnLoad()
        {
            // Не мешаем импорту ассетов при старте редактора.
            EditorApplication.delayCall += () => Check(false);
        }

        [MenuItem("Tools/CubeSmasher/Проверить Payments_js")]
        private static void CheckFromMenu() => Check(true);

        private static void Check(bool verbose)
        {
            if (!File.Exists(FilePath))
            {
                if (verbose) Debug.LogWarning("[PaymentsJs] файл не найден: " + FilePath);
                return;
            }

            string text = File.ReadAllText(FilePath);

            int start = text.IndexOf(FunctionName, System.StringComparison.Ordinal);
            if (start < 0)
            {
                if (verbose) Debug.LogWarning("[PaymentsJs] не нашёл " + FunctionName);
                return;
            }

            int open = text.IndexOf('{', start);
            if (open < 0) return;

            int close = MatchBrace(text, open);
            if (close < 0) return;

            string body = text.Substring(open, close - open + 1);

            if (!body.Contains("ConsumePurchase"))
            {
                if (verbose)
                    Debug.Log("[PaymentsJs] в порядке: BuyPayments не консумирует покупку.");
                return;
            }

            string patched = Regex.Replace(
                body,
                @"ConsumePurchase\s*\(\s*id\s*,\s*true\s*\)\s*;",
                "YG2Instance('OnPurchaseSuccess', id);");

            // Если шаблон не совпал — вырезаем вызов как есть, чтобы не оставить файл поломанным.
            if (patched == body)
                patched = Regex.Replace(body, @"ConsumePurchase\s*\(\s*id\s*,\s*true\s*\)", 
                    "YG2Instance('OnPurchaseSuccess', id)");

            if (patched == body)
            {
                Debug.LogError("[PaymentsJs] не смог убрать ConsumePurchase в BuyPayments. " +
                               "Правь вручную: " + FilePath);
                return;
            }

            File.WriteAllText(FilePath, text.Substring(0, open) + patched + text.Substring(close + 1));
            AssetDatabase.Refresh();

            Debug.LogWarning("[PaymentsJs] плагин снова консумировал покупку сразу после оплаты — " +
                             "убрал. Так бывает после обновления YG2.");
        }

        private static int MatchBrace(string s, int openIndex)
        {
            int depth = 0;

            for (int i = openIndex; i < s.Length; i++)
            {
                if (s[i] == '{') depth++;
                else if (s[i] == '}')
                {
                    depth--;
                    if (depth == 0) return i;
                }
            }

            return -1;
        }
    }
}
