using System;
using System.Globalization;
using UnityEngine;

/// <summary>
/// 키우기/방치형 게임용 초대형 부동소수점 구조체 (10000 = 1A, 10000A = 1B, 10000B = 1C ... 무한 단위).
/// 내부 표현: value = mantissa * (10000 ^ exponent), 정규화 시 1.0 <= |mantissa| < 10000.0 (0이면 둘 다 0).
/// 힙 할당 없는 순수 struct이며 Unity Inspector 직렬화를 지원한다.
/// </summary>
[Serializable]
public struct BigFloat64 : IComparable<BigFloat64>, IEquatable<BigFloat64>
{
    [SerializeField] private double mantissa; // 정규화된 가수 (1 <= |m| < 10000)
    [SerializeField] private long exponent;   // 10000 진법 단위 지수 (0="", 1="A", 2="B"...)

    public static readonly BigFloat64 Zero = new BigFloat64(0.0, 0);
    public static readonly BigFloat64 One = new BigFloat64(1.0, 0);

    public double Mantissa => mantissa;
    public long Exponent => exponent;
    public bool IsZero => mantissa == 0.0;

    public BigFloat64(double mantissa, long exponent = 0)
    {
        this.mantissa = mantissa;
        this.exponent = exponent;
        Normalize();
    }

    public BigFloat64(double value)
    {
        mantissa = value;
        exponent = 0;
        Normalize();
    }

    public BigFloat64(long value)
    {
        mantissa = value;
        exponent = 0;
        Normalize();
    }

    private void Normalize()
    {
        if (mantissa == 0.0 || double.IsNaN(mantissa) || double.IsInfinity(mantissa))
        {
            mantissa = 0.0;
            exponent = 0;
            return;
        }

        double abs = Math.Abs(mantissa);
        if (abs >= BigNumberUnit.UnitBaseDouble)
        {
            while (abs >= BigNumberUnit.UnitBaseDouble)
            {
                mantissa /= BigNumberUnit.UnitBaseDouble;
                abs /= BigNumberUnit.UnitBaseDouble;
                exponent++;
            }
        }
        else if (abs < 1.0 && exponent > 0)
        {
            while (abs < 1.0 && exponent > 0)
            {
                mantissa *= BigNumberUnit.UnitBaseDouble;
                abs *= BigNumberUnit.UnitBaseDouble;
                exponent--;
            }
        }
    }

    // ====== 사칙연산 ======

    public static BigFloat64 operator -(BigFloat64 a) => new BigFloat64(-a.mantissa, a.exponent);

    public static BigFloat64 operator +(BigFloat64 a, BigFloat64 b)
    {
        if (a.IsZero) return b;
        if (b.IsZero) return a;

        if (a.exponent < b.exponent)
            (a, b) = (b, a);

        long diff = a.exponent - b.exponent;
        // 단위 차이가 4단계(10^16) 이상이면 double 정밀도 밖이므로 큰 쪽 유지
        if (diff > 4) return a;

        double scaledB = b.mantissa / Math.Pow(BigNumberUnit.UnitBaseDouble, diff);
        return new BigFloat64(a.mantissa + scaledB, a.exponent);
    }

    public static BigFloat64 operator -(BigFloat64 a, BigFloat64 b) => a + (-b);

    public static BigFloat64 operator *(BigFloat64 a, BigFloat64 b)
    {
        if (a.IsZero || b.IsZero) return Zero;
        return new BigFloat64(a.mantissa * b.mantissa, a.exponent + b.exponent);
    }

    public static BigFloat64 operator /(BigFloat64 a, BigFloat64 b)
    {
        if (b.IsZero) throw new DivideByZeroException("BigFloat64: 0으로 나눌 수 없습니다.");
        if (a.IsZero) return Zero;
        return new BigFloat64(a.mantissa / b.mantissa, a.exponent - b.exponent);
    }

    // ====== 비교 연산 ======

    public int CompareTo(BigFloat64 other)
    {
        if (IsZero && other.IsZero) return 0;
        if (IsZero) return other.mantissa > 0 ? -1 : 1;
        if (other.IsZero) return mantissa > 0 ? 1 : -1;

        int signA = Math.Sign(mantissa);
        int signB = Math.Sign(other.mantissa);
        if (signA != signB) return signA.CompareTo(signB);

        int expCmp = exponent.CompareTo(other.exponent);
        if (expCmp != 0) return signA > 0 ? expCmp : -expCmp;

        return mantissa.CompareTo(other.mantissa);
    }

    public bool Equals(BigFloat64 other) => exponent == other.exponent && Math.Abs(mantissa - other.mantissa) < 1e-12;
    public override bool Equals(object obj) => obj is BigFloat64 other && Equals(other);
    public override int GetHashCode()
    {
        unchecked
        {
            int hash = 17;
            hash = hash * 31 + mantissa.GetHashCode();
            hash = hash * 31 + exponent.GetHashCode();
            return hash;
        }
    }

    public static bool operator ==(BigFloat64 a, BigFloat64 b) => a.Equals(b);
    public static bool operator !=(BigFloat64 a, BigFloat64 b) => !a.Equals(b);
    public static bool operator <(BigFloat64 a, BigFloat64 b) => a.CompareTo(b) < 0;
    public static bool operator <=(BigFloat64 a, BigFloat64 b) => a.CompareTo(b) <= 0;
    public static bool operator >(BigFloat64 a, BigFloat64 b) => a.CompareTo(b) > 0;
    public static bool operator >=(BigFloat64 a, BigFloat64 b) => a.CompareTo(b) >= 0;

    // ====== 암시적 변환 ======

    public static implicit operator BigFloat64(int v) => new BigFloat64((double)v);
    public static implicit operator BigFloat64(long v) => new BigFloat64((double)v);
    public static implicit operator BigFloat64(float v) => new BigFloat64((double)v);
    public static implicit operator BigFloat64(double v) => new BigFloat64(v);

    // ====== 수학 유틸 ======

    public static BigFloat64 Max(BigFloat64 a, BigFloat64 b) => a >= b ? a : b;
    public static BigFloat64 Min(BigFloat64 a, BigFloat64 b) => a <= b ? a : b;
    public static BigFloat64 Abs(BigFloat64 a) => new BigFloat64(Math.Abs(a.mantissa), a.exponent);

    public static BigFloat64 Pow(BigFloat64 value, double power)
    {
        if (value.IsZero) return power == 0 ? One : Zero;
        double log10000 = Math.Log(Math.Abs(value.mantissa), BigNumberUnit.UnitBaseDouble) + value.exponent;
        double totalExp = log10000 * power;
        long intExp = (long)Math.Floor(totalExp);
        double frac = totalExp - intExp;
        double newMantissa = Math.Pow(BigNumberUnit.UnitBaseDouble, frac);
        if (value.mantissa < 0 && Math.Abs(power % 2) == 1)
            newMantissa = -newMantissa;
        return new BigFloat64(newMantissa, intExp);
    }

    // ====== 파싱 및 문자열 표시 ======

    /// <summary>
    /// "1.5A", "100B", "9999", "12.3AA" 형식의 문자열을 BigFloat64로 파싱한다.
    /// </summary>
    public static BigFloat64 Parse(string text)
    {
        if (!TryParse(text, out BigFloat64 result))
            throw new FormatException($"BigFloat64 파싱 실패: '{text}'");
        return result;
    }

    public static bool TryParse(string text, out BigFloat64 result)
    {
        result = Zero;
        if (!BigNumberUnit.TrySplitNumberAndUnit(text, out string numPart, out long unitIdx))
            return false;

        if (!double.TryParse(numPart, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
            return false;

        result = new BigFloat64(val, unitIdx);
        return true;
    }

    /// <summary>
    /// 키우기 게임 표시 형식으로 변환한다.
    /// 예: 9500 -> "9,500", 10000 -> "1A", 12500 -> "1.25A", 10000A -> "1B"
    /// </summary>
    public string ToDisplayString(int decimals = 2, bool commaWhenNoUnit = true)
    {
        if (IsZero) return "0";

        if (exponent <= 0)
        {
            double raw = mantissa * Math.Pow(BigNumberUnit.UnitBaseDouble, exponent);
            if (decimals <= 0)
                return commaWhenNoUnit ? Math.Truncate(raw).ToString("N0") : Math.Truncate(raw).ToString("0");

            string fmt = commaWhenNoUnit ? "#,##0." + new string('#', decimals) : "0." + new string('#', decimals);
            return raw.ToString(fmt, CultureInfo.InvariantCulture);
        }

        string unit = BigNumberUnit.IndexToUnit(exponent);
        string numFmt = decimals > 0 ? "0." + new string('#', decimals) : "0";
        return mantissa.ToString(numFmt, CultureInfo.InvariantCulture) + unit;
    }

    public override string ToString() => ToDisplayString(2);
}
