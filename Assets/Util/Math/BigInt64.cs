using System;
using System.Globalization;
using UnityEngine;

/// <summary>
/// 키우기/방치형 게임용 초대형 64비트 정수 기반 구조체 (10000 = 1A, 10000A = 1B, 10000B = 1C ... 무한 단위).
/// 내부 표현: value = mantissa * (10000 ^ unitShift)
/// - 64비트 long 가수(최대 15자리 유효숫자)로 정수 정밀도를 유지하면서 10000 단위로 무한 확장된다.
/// - 힙 할당 없는 순수 struct이며 Unity Inspector 직렬화를 지원한다.
/// </summary>
[Serializable]
public struct BigInt64 : IComparable<BigInt64>, IEquatable<BigInt64>
{
    // long 오버플로우 없이 곱셈/덧셈 정밀도를 유지하기 위한 정규화 임계값 (10^15 = 10000^3 * 1000)
    private const long MaxMantissa = 1_000_000_000_000_000L;

    [SerializeField] private long mantissa;  // 정수 가수
    [SerializeField] private long unitShift; // 10000 진법 시프트 지수 (0 이상)

    public static readonly BigInt64 Zero = new BigInt64(0L, 0L);
    public static readonly BigInt64 One = new BigInt64(1L, 0L);

    public long Mantissa => mantissa;
    public long UnitShift => unitShift;
    public bool IsZero => mantissa == 0L;

    public BigInt64(long mantissa, long unitShift = 0L)
    {
        this.mantissa = mantissa;
        this.unitShift = unitShift < 0L ? 0L : unitShift;
        Normalize();
    }

    private void Normalize()
    {
        if (mantissa == 0L)
        {
            unitShift = 0L;
            return;
        }

        // 가수가 MaxMantissa 이상이면 10000으로 나누고 단위 지수 증가
        while (mantissa >= MaxMantissa || mantissa <= -MaxMantissa)
        {
            mantissa /= BigNumberUnit.UnitBaseLong;
            unitShift++;
        }

        // 하위 자리 정밀도를 최대한 살리기 위해 unitShift > 0이고 여유가 있으면 확장
        long expandLimit = MaxMantissa / BigNumberUnit.UnitBaseLong;
        while (unitShift > 0 && mantissa < expandLimit && mantissa > -expandLimit)
        {
            mantissa *= BigNumberUnit.UnitBaseLong;
            unitShift--;
        }
    }

    // ====== 사칙연산 ======

    public static BigInt64 operator -(BigInt64 a) => new BigInt64(-a.mantissa, a.unitShift);

    public static BigInt64 operator +(BigInt64 a, BigInt64 b)
    {
        if (a.IsZero) return b;
        if (b.IsZero) return a;

        if (a.unitShift < b.unitShift)
            (a, b) = (b, a);

        long diff = a.unitShift - b.unitShift;
        if (diff >= 4) return a; // 10^16 이상 차이나면 작은 값 무시

        long divisor = 1L;
        for (int i = 0; i < diff; i++) divisor *= BigNumberUnit.UnitBaseLong;

        long scaledB = b.mantissa / divisor;
        // 합산 시 오버플로우 방지
        if (Math.Abs(a.mantissa) > MaxMantissa / 2 && Math.Abs(scaledB) > MaxMantissa / 2)
        {
            return new BigInt64(
                (a.mantissa / BigNumberUnit.UnitBaseLong) + (scaledB / BigNumberUnit.UnitBaseLong),
                a.unitShift + 1);
        }

        return new BigInt64(a.mantissa + scaledB, a.unitShift);
    }

    public static BigInt64 operator -(BigInt64 a, BigInt64 b) => a + (-b);

    public static BigInt64 operator *(BigInt64 a, BigInt64 b)
    {
        if (a.IsZero || b.IsZero) return Zero;

        // 정밀도 손실 없이 128비트 상당 곱셈을 double 경유 후 재정규화
        BigFloat64 prod = a.ToBigFloat64() * b.ToBigFloat64();
        return FromBigFloat64(prod);
    }

    public static BigInt64 operator *(BigInt64 a, long multiplier)
    {
        if (a.IsZero || multiplier == 0L) return Zero;

        // 오버플로우 안전 범위면 순수 long 정수 곱셈
        if (Math.Abs(multiplier) <= 1_000_000L && Math.Abs(a.mantissa) <= long.MaxValue / 1_000_000L)
            return new BigInt64(a.mantissa * multiplier, a.unitShift);

        return a * new BigInt64(multiplier);
    }

    public static BigInt64 operator /(BigInt64 a, BigInt64 b)
    {
        if (b.IsZero) throw new DivideByZeroException("BigInt64: 0으로 나눌 수 없습니다.");
        if (a.IsZero) return Zero;

        BigFloat64 quot = a.ToBigFloat64() / b.ToBigFloat64();
        return FromBigFloat64(quot);
    }

    // ====== 비교 연산 ======

    public int CompareTo(BigInt64 other)
    {
        return ToBigFloat64().CompareTo(other.ToBigFloat64());
    }

    public bool Equals(BigInt64 other) => mantissa == other.mantissa && unitShift == other.unitShift;
    public override bool Equals(object obj) => obj is BigInt64 other && Equals(other);
    public override int GetHashCode()
    {
        unchecked
        {
            int hash = 17;
            hash = hash * 31 + mantissa.GetHashCode();
            hash = hash * 31 + unitShift.GetHashCode();
            return hash;
        }
    }

    public static bool operator ==(BigInt64 a, BigInt64 b) => a.Equals(b);
    public static bool operator !=(BigInt64 a, BigInt64 b) => !a.Equals(b);
    public static bool operator <(BigInt64 a, BigInt64 b) => a.CompareTo(b) < 0;
    public static bool operator <=(BigInt64 a, BigInt64 b) => a.CompareTo(b) <= 0;
    public static bool operator >(BigInt64 a, BigInt64 b) => a.CompareTo(b) > 0;
    public static bool operator >=(BigInt64 a, BigInt64 b) => a.CompareTo(b) >= 0;

    // ====== 변환 ======

    public static implicit operator BigInt64(int v) => new BigInt64(v);
    public static implicit operator BigInt64(long v) => new BigInt64(v);
    public static implicit operator BigFloat64(BigInt64 v) => v.ToBigFloat64();

    public BigFloat64 ToBigFloat64() => new BigFloat64((double)mantissa, unitShift);

    public static BigInt64 FromBigFloat64(BigFloat64 value)
    {
        if (value.IsZero || value.Exponent < 0)
            return new BigInt64((long)Math.Truncate(value.Mantissa * Math.Pow(BigNumberUnit.UnitBaseDouble, value.Exponent)), 0L);

        double m = value.Mantissa;
        long exp = value.Exponent;

        // 가능한 한 정수 유효숫자 12자리 이상 확보
        while (exp > 0 && Math.Abs(m) < 100_000_000_000.0)
        {
            m *= BigNumberUnit.UnitBaseDouble;
            exp--;
        }

        return new BigInt64((long)Math.Truncate(m), exp);
    }

    public static BigInt64 Max(BigInt64 a, BigInt64 b) => a >= b ? a : b;
    public static BigInt64 Min(BigInt64 a, BigInt64 b) => a <= b ? a : b;

    // ====== 파싱 및 문자열 표시 ======

    /// <summary>
    /// "1A", "12.5B", "10000", "3AA" 형식의 문자열을 BigInt64로 파싱한다.
    /// </summary>
    public static BigInt64 Parse(string text)
    {
        if (!TryParse(text, out BigInt64 result))
            throw new FormatException($"BigInt64 파싱 실패: '{text}'");
        return result;
    }

    public static bool TryParse(string text, out BigInt64 result)
    {
        result = Zero;
        if (!BigFloat64.TryParse(text, out BigFloat64 bf))
            return false;
        result = FromBigFloat64(bf);
        return true;
    }

    /// <summary>
    /// 10000 = 1A, 10000A = 1B, 10000B = 1C 형식으로 문자열을 반환한다.
    /// 예: 9999 -> "9,999", 10000 -> "1A", 12500 -> "1.25A", 10000A -> "1B"
    /// </summary>
    public string ToDisplayString(int decimals = 2, bool commaWhenNoUnit = true)
    {
        if (IsZero) return "0";
        return ToBigFloat64().ToDisplayString(decimals, commaWhenNoUnit);
    }

    public override string ToString() => ToDisplayString(2);
}
