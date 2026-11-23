using System.Globalization;
using System.Numerics;

namespace BangBang.Domain;

/// <summary>Base-10 arithmetic with Python combat_math's 60 significant digits / ROUND_HALF_UP.
/// No binary float conversion. Parse retains input precision, operators round at the source context.</summary>
public readonly struct SourceDecimal : IComparable<SourceDecimal>, IEquatable<SourceDecimal>
{
    public BigInteger Coefficient { get; }
    public int Scale { get; }
    private const int Precision = 60;
    private static BigInteger Pow(int exponent) => exponent is >= 0 and <= 10000 ? BigInteger.Pow(10, exponent)
        : throw new ArgumentOutOfRangeException(nameof(exponent), "Số mũ nằm ngoài phạm vi số liệu game.");
    private static int Digits(BigInteger value) => BigInteger.Abs(value).ToString(CultureInfo.InvariantCulture).Length;
    private static BigInteger DivideRound(BigInteger numerator, BigInteger denominator)
    {
        if (denominator.IsZero) throw new DivideByZeroException();
        int sign = numerator.Sign * denominator.Sign;
        var result = BigInteger.DivRem(BigInteger.Abs(numerator), BigInteger.Abs(denominator), out var remainder);
        if (remainder * 2 >= BigInteger.Abs(denominator)) result++;
        return sign < 0 ? -result : result;
    }
    private SourceDecimal(BigInteger coefficient, int scale, bool round = true)
    {
        if (round && !coefficient.IsZero)
        {
            int remove = Digits(coefficient) - Precision;
            if (remove > 0) { coefficient = DivideRound(coefficient, Pow(remove)); scale -= remove; }
        }
        if (coefficient.IsZero) { Coefficient = BigInteger.Zero; Scale = 0; return; }
        while (coefficient % 10 == 0) { coefficient /= 10; scale--; }
        if (scale is < -10000 or > 10000) throw new ArgumentOutOfRangeException(nameof(scale));
        Coefficient = coefficient; Scale = scale;
    }
    public static SourceDecimal Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 2048) throw new FormatException("Số thập phân không hợp lệ.");
        text = text.Trim(); int exponent = 0;
        int e = text.IndexOfAny(['e', 'E']);
        if (e >= 0) { exponent = int.Parse(text[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture); text = text[..e]; }
        bool negative = text.StartsWith('-'); if (text.StartsWith('-') || text.StartsWith('+')) text = text[1..];
        int point = text.IndexOf('.'); int scale = point < 0 ? 0 : text.Length - point - 1;
        if (point >= 0) text = text.Remove(point, 1);
        if (text.Length == 0 || !text.All(char.IsAsciiDigit)) throw new FormatException("Số thập phân phải hữu hạn.");
        var coefficient = BigInteger.Parse(text, CultureInfo.InvariantCulture);
        return new(negative ? -coefficient : coefficient, checked(scale - exponent), false);
    }
    public static implicit operator SourceDecimal(int value) => new(value, 0);
    public static implicit operator SourceDecimal(long value) => new(value, 0);
    public static SourceDecimal operator +(SourceDecimal a, SourceDecimal b)
    { int scale = Math.Max(a.Scale, b.Scale); return new(a.Coefficient * Pow(scale - a.Scale) + b.Coefficient * Pow(scale - b.Scale), scale); }
    public static SourceDecimal operator -(SourceDecimal a, SourceDecimal b) => a + -b;
    public static SourceDecimal operator -(SourceDecimal value) => new(-value.Coefficient, value.Scale, false);
    public static SourceDecimal operator *(SourceDecimal a, SourceDecimal b) => new(a.Coefficient * b.Coefficient, checked(a.Scale + b.Scale));
    public static SourceDecimal operator /(SourceDecimal a, SourceDecimal b)
    {
        if (b.Coefficient.IsZero) throw new DivideByZeroException();
        if (a.Coefficient.IsZero) return 0;
        var n = BigInteger.Abs(a.Coefficient); var d = BigInteger.Abs(b.Coefficient);
        int ratioExponent = Digits(n) - Digits(d);
        if (ratioExponent >= 0 ? n < d * Pow(ratioExponent) : n * Pow(-ratioExponent) < d) ratioExponent--;
        int scale = checked(Precision - 1 - ratioExponent + a.Scale - b.Scale);
        int shift = checked(scale + b.Scale - a.Scale);
        BigInteger q = shift >= 0 ? DivideRound(a.Coefficient * Pow(shift), b.Coefficient) : DivideRound(a.Coefficient, b.Coefficient * Pow(-shift));
        return new(q, scale);
    }
    public SourceDecimal Quantize(int places = 3)
    {
        if (places is < 0 or > 60) throw new ArgumentOutOfRangeException(nameof(places));
        if (!Coefficient.IsZero && Digits(Coefficient) - Scale + places > Precision) throw new InvalidOperationException("Kết quả vượt độ chính xác nguồn.");
        return Scale <= places ? this : new(DivideRound(Coefficient, Pow(Scale - places)), places, false);
    }
    public SourceDecimal RoundSignificantEven(int digits)
    {
        if (digits is <1 or >60) throw new ArgumentOutOfRangeException(nameof(digits));
        int remove=Digits(Coefficient)-digits; if(remove<=0)return this;
        var div=Pow(remove);var q=BigInteger.DivRem(BigInteger.Abs(Coefficient),div,out var rem);
        if(rem*2>div || rem*2==div && !q.IsEven)q++;
        return new(Coefficient.Sign<0?-q:q,Scale-remove,false);
    }
    public long CeilingInt64()
    {
        if (Scale <= 0) return checked((long)(Coefficient * Pow(-Scale)));
        var quotient = BigInteger.DivRem(Coefficient, Pow(Scale), out var remainder);
        if (remainder.Sign > 0) quotient++; return checked((long)quotient);
    }
    public long TruncateInt64() => checked((long)(Scale <= 0 ? Coefficient * Pow(-Scale) : Coefficient / Pow(Scale)));
    public BigInteger MilliUnits()
    { var value = Quantize(); return value.Coefficient * Pow(3 - value.Scale); }
    public static SourceDecimal FromInteger(BigInteger value) => new(value, 0, false);
    public long RoundEvenInt64()
    {
        if (Scale <= 0) return checked((long)(Coefficient * Pow(-Scale)));
        var divisor = Pow(Scale); var q = BigInteger.DivRem(BigInteger.Abs(Coefficient), divisor, out var r);
        if (r * 2 > divisor || r * 2 == divisor && !q.IsEven) q++;
        return checked((long)(Coefficient.Sign < 0 ? -q : q));
    }
    public int CompareTo(SourceDecimal other)
    { int scale = Math.Max(Scale, other.Scale); return (Coefficient * Pow(scale - Scale)).CompareTo(other.Coefficient * Pow(scale - other.Scale)); }
    public bool Equals(SourceDecimal other) => Coefficient == other.Coefficient && Scale == other.Scale;
    public override bool Equals(object? obj) => obj is SourceDecimal value && Equals(value);
    public override int GetHashCode() => HashCode.Combine(Coefficient, Scale);
    public static bool operator ==(SourceDecimal a, SourceDecimal b) => a.Equals(b);
    public static bool operator !=(SourceDecimal a, SourceDecimal b) => !a.Equals(b);
    public static bool operator <(SourceDecimal a, SourceDecimal b) => a.CompareTo(b) < 0;
    public static bool operator >(SourceDecimal a, SourceDecimal b) => a.CompareTo(b) > 0;
    public static bool operator <=(SourceDecimal a, SourceDecimal b) => a.CompareTo(b) <= 0;
    public static bool operator >=(SourceDecimal a, SourceDecimal b) => a.CompareTo(b) >= 0;
    public static SourceDecimal Min(SourceDecimal a, SourceDecimal b) => a <= b ? a : b;
    public static SourceDecimal Max(SourceDecimal a, SourceDecimal b) => a >= b ? a : b;
    public override string ToString()
    {
        string digits = BigInteger.Abs(Coefficient).ToString(CultureInfo.InvariantCulture), sign = Coefficient.Sign < 0 ? "-" : "";
        if (Scale <= 0) return sign + digits + new string('0', -Scale);
        if (Scale >= digits.Length) return sign + "0." + new string('0', Scale - digits.Length) + digits;
        return sign + digits.Insert(digits.Length - Scale, ".");
    }
}
