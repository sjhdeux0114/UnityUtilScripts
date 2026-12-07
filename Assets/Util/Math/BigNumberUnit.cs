using System;
using System.Text;

/// <summary>
/// 키우기/방치형 게임용 10000 진법 알파벳 단위 변환 유틸.
/// 0 -> "", 1 -> "A"(10,000), 2 -> "B"(10,000A), ..., 26 -> "Z", 27 -> "AA", 28 -> "AB" ...
/// </summary>
public static class BigNumberUnit
{
    public const double UnitBaseDouble = 10000.0;
    public const long UnitBaseLong = 10000L;

    /// <summary>
    /// 단위 인덱스(0="", 1="A", 2="B", ..., 26="Z", 27="AA")를 문자열로 변환한다.
    /// </summary>
    public static string IndexToUnit(long unitIndex)
    {
        if (unitIndex <= 0) return string.Empty;

        // 1-based Excel 컬럼 방식 (1=A .. 26=Z, 27=AA ..)
        StringBuilder sb = new StringBuilder(4);
        long n = unitIndex;
        while (n > 0)
        {
            n--;
            sb.Insert(0, (char)('A' + (n % 26)));
            n /= 26;
        }
        return sb.ToString();
    }

    /// <summary>
    /// 단위 문자열("", "A", "B", ..., "AA")을 단위 인덱스로 변환한다.
    /// </summary>
    public static long UnitToIndex(string unit)
    {
        if (string.IsNullOrWhiteSpace(unit)) return 0;

        long result = 0;
        for (int i = 0; i < unit.Length; i++)
        {
            char c = char.ToUpperInvariant(unit[i]);
            if (c < 'A' || c > 'Z')
                throw new FormatException($"잘못된 단위 문자입니다: '{unit}'");
            result = result * 26 + (c - 'A' + 1);
        }
        return result;
    }

    /// <summary>
    /// "12.5A", "100B", "9999" 같은 문자열을 (숫자 부분, 단위 인덱스)로 분리한다.
    /// </summary>
    public static bool TrySplitNumberAndUnit(string text, out string numberPart, out long unitIndex)
    {
        numberPart = string.Empty;
        unitIndex = 0;

        if (string.IsNullOrWhiteSpace(text))
            return false;

        string trimmed = text.Trim().Replace(",", "");
        int splitIdx = trimmed.Length;
        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (char.IsLetter(c))
            {
                splitIdx = i;
                break;
            }
        }

        numberPart = trimmed.Substring(0, splitIdx).Trim();
        string unitPart = trimmed.Substring(splitIdx).Trim();

        if (string.IsNullOrEmpty(numberPart))
            return false;

        try
        {
            unitIndex = UnitToIndex(unitPart);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
