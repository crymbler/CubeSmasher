using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// Текст бонусов машины для карточки гаража. Собирается из CarBonus, чтобы не держать
/// одну и ту же информацию дважды: в SO бонусов и в строке Characteristics.
/// Если бонусов нет — показываем Characteristics, написанный руками в конфиге.
/// </summary>
public static class CarStatsText
{
    /// <summary>Готовая строка для _statsText. Пустая, если бонусов и ручного текста нет.</summary>
    public static string For(GarageCarData car)
    {
        string auto = FromBonus(car.Bonus);
        return !string.IsNullOrEmpty(auto) ? auto : car.Characteristics;
    }

    private static string FromBonus(CarBonus bonus)
    {
        if (bonus == null || bonus.Bonuses == null || bonus.Bonuses.Count == 0) return null;

        var sb = new StringBuilder();
        for (int i = 0; i < bonus.Bonuses.Count; i++)
        {
            StatBonus b = bonus.Bonuses[i];
            if (b == null || Mathf.Approximately(b.Value, 0f)) continue;

            if (sb.Length > 0) sb.Append('\n');
            sb.Append(Line(b.Stat, b.Value));
        }

        return sb.Length > 0 ? sb.ToString() : null;
    }

    /// <summary>Одна строка: "Урон +15", "Шанс крита +13%", "Задержка −0.3 с".</summary>
    private static string Line(StatType stat, float value)
    {
        string name = UiText.Get(Key(stat));
        string sign = value > 0f ? "+" : "−";
        float abs = Mathf.Abs(value);

        switch (stat)
        {
            case StatType.CritChance:
            case StatType.BigPartsChance:
                return name + " " + sign + Percent(abs);

            case StatType.RespawnDelay:
                return name + " " + sign + Number(abs) + " " + UiText.Get("unit.sec");

            default:
                return name + " " + sign + Number(abs);
        }
    }

    private static string Percent(float value)
        => Mathf.RoundToInt(value * 100f).ToString(CultureInfo.InvariantCulture) + UiText.Get("unit.percent");

    private static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Ключи совпадают с теми, что уже есть в UiText.Fallback, поэтому перевод подхватится сам.</summary>
    private static string Key(StatType stat)
    {
        switch (stat)
        {
            case StatType.HammerDamage:   return "stat.damage";
            case StatType.HammerRadius:   return "stat.radius";
            case StatType.CritChance:     return "stat.crit";
            case StatType.CritDamage:     return "stat.crit_damage";
            case StatType.AttackSpeed:    return "stat.speed";
            case StatType.SpawnParts:     return "stat.parts";
            case StatType.RespawnDelay:   return "stat.delay";
            case StatType.BigPartsChance: return "stat.big_parts";
            default:                      return "stat." + stat;
        }
    }
}
