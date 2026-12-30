/*
* Copyright (c) 2026, Firely (info@fire.ly) and contributors
* See the file CONTRIBUTORS for details.
*
* This file is licensed under the BSD 3-Clause license
*/

#nullable enable
using System;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace Fhir.Metrics
{
    /// <summary>
    /// An exact fraction of two whole numbers. Unit arithmetic is done with fractions, so that a factor like the 1/60
    /// of /min does not round, and only its result is written as a decimal.
    /// </summary>
    internal readonly struct Rational : IComparable<Rational>, IEquatable<Rational>
    {
        private const int MaxDecimalScale = 28;

        // Far beyond what a decimal holds. It keeps a unit or a value with an absurd exponent from filling the memory.
        private const int MaxDigits = 5000;

        private static readonly BigInteger MaxDecimal = new BigInteger(decimal.MaxValue);
        private static readonly Regex NumberPattern = new Regex(@"^(-?[0-9]+)(\.([0-9]+))?([eE]([+-]?[0-9]+))?\z", RegexOptions.Compiled);

        public static readonly Rational One = new Rational(BigInteger.One, BigInteger.One);

        private readonly BigInteger _numerator;
        private readonly BigInteger _denominator; // positive, without a factor in common with the numerator

        private Rational(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.Sign < 0)
            {
                numerator = -numerator;
                denominator = -denominator;
            }

            BigInteger divisor = BigInteger.GreatestCommonDivisor(numerator, denominator);
            _numerator = numerator / divisor;
            _denominator = denominator / divisor;
        }

        public int Sign => _numerator.Sign;

        public static Rational From(decimal value)
        {
            // The digits of the decimal without its decimal point
            int[] bits = decimal.GetBits(value);
            decimal digits = new decimal(bits[0], bits[1], bits[2], value < 0, 0);
            return new Rational(new BigInteger(digits), BigInteger.Pow(10, value.Scale));
        }

        public static Rational From(Exponential value) => From(value.Significand) * PowerOfTen(value.Exponent);

        /// <summary>
        /// Reads a number in the notation of <see cref="Exponential"/>, without rounding it.
        /// </summary>
        /// <param name="text">the number, like 2.50 or 2.5e3</param>
        /// <param name="decimals">the number of decimal places the number is written with</param>
        public static Rational Parse(string text, out int decimals)
        {
            Match match = NumberPattern.Match(text);
            if (!match.Success)
                throw new ArgumentException($"Expression '{text}' is not a valid exponential number");

            string fraction = match.Groups[3].Value;
            BigInteger digits = BigInteger.Parse(match.Groups[1].Value + fraction, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            int exponent = match.Groups[5].Success
                ? int.Parse(match.Groups[5].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture)
                : 0;

            Rational value = new Rational(digits, BigInteger.One) * PowerOfTen((long)exponent - fraction.Length);
            decimals = Math.Max(0, fraction.Length - exponent);
            return value;
        }

        public static Rational Pow(Rational value, int power)
        {
            if (value.Equals(One))
                return value;

            int exponent = Math.Abs(power);
            if (BigInteger.Max(BigInteger.Abs(value._numerator), value._denominator).GetBitLength() * exponent > MaxDigits * 10L / 3)
                throw new OverflowException("The power of a unit is out of range");

            BigInteger numerator = BigInteger.Pow(value._numerator, exponent);
            BigInteger denominator = BigInteger.Pow(value._denominator, exponent);
            return power < 0 ? new Rational(denominator, numerator) : new Rational(numerator, denominator);
        }

        /// <summary>
        /// Leaves out the part behind the decimal point.
        /// </summary>
        public static Rational Truncate(Rational value) =>
            new Rational(BigInteger.Divide(value._numerator, value._denominator), BigInteger.One);

        /// <summary>
        /// Gives the value as a decimal: exact when a decimal can hold it, and otherwise rounded to the digits a decimal has.
        /// </summary>
        /// <param name="decimals">the least number of decimal places to write, as far as a decimal has room for them</param>
        /// <exception cref="OverflowException">The value is too large for a decimal, or so small that it would round to zero.</exception>
        public decimal ToDecimal(int decimals)
        {
            int minimum = Math.Min(decimals, MaxDecimalScale);

            int scale = MaxDecimalScale;
            BigInteger digits = Scaled(scale);
            while (scale > 0 && BigInteger.Abs(digits) > MaxDecimal)
            {
                scale--;
                digits = Scaled(scale);
            }

            if (digits.IsZero && Sign != 0)
                throw new OverflowException("The value is too small for a decimal");

            while (scale > minimum)
            {
                BigInteger shorter = BigInteger.DivRem(digits, 10, out BigInteger last);
                if (!last.IsZero)
                    break;
                digits = shorter;
                scale--;
            }

            int[] bits = decimal.GetBits((decimal)BigInteger.Abs(digits));
            return new decimal(bits[0], bits[1], bits[2], digits.Sign < 0, (byte)scale);
        }

        // The value times 10^scale, rounded to a whole number, to even when it is halfway
        private BigInteger Scaled(int scale)
        {
            BigInteger quotient = BigInteger.DivRem(BigInteger.Abs(_numerator) * BigInteger.Pow(10, scale), _denominator, out BigInteger remainder);
            int half = (remainder * 2).CompareTo(_denominator);
            if (half > 0 || (half == 0 && !quotient.IsEven))
                quotient += 1;
            return Sign < 0 ? -quotient : quotient;
        }

        private static Rational PowerOfTen(long exponent)
        {
            if (Math.Abs(exponent) > MaxDigits)
                throw new OverflowException("The exponent of a number is out of range");

            BigInteger power = BigInteger.Pow(10, (int)Math.Abs(exponent));
            return exponent < 0 ? new Rational(BigInteger.One, power) : new Rational(power, BigInteger.One);
        }

        public int CompareTo(Rational other) =>
            (_numerator * other._denominator).CompareTo(other._numerator * _denominator);

        public bool Equals(Rational other) => _numerator == other._numerator && _denominator == other._denominator;

        public override bool Equals(object? obj) => obj is Rational other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(_numerator, _denominator);

        public static Rational operator +(Rational a, Rational b) =>
            new Rational(a._numerator * b._denominator + b._numerator * a._denominator, a._denominator * b._denominator);

        public static Rational operator -(Rational a, Rational b) =>
            new Rational(a._numerator * b._denominator - b._numerator * a._denominator, a._denominator * b._denominator);

        public static Rational operator *(Rational a, Rational b) =>
            new Rational(a._numerator * b._numerator, a._denominator * b._denominator);

        /// <exception cref="DivideByZeroException"><paramref name="b"/> is zero.</exception>
        public static Rational operator /(Rational a, Rational b) =>
            b.Sign == 0
                ? throw new DivideByZeroException()
                : new Rational(a._numerator * b._denominator, a._denominator * b._numerator);
    }
}
