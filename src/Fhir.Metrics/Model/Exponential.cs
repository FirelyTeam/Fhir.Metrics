/*
* Copyright (c) 2014, Furore (info@furore.com) and contributors
* See the file CONTRIBUTORS for details.
*
* This file is licensed under the BSD 3-Clause license
*/

using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Fhir.Metrics
{
    public struct Exponential
    {
        public decimal Significand;
        public int Exponent;
        public decimal Error;

        private static readonly string REGEX = @"^(-?\d+(\.\d+)?)([eE]([+-]?\d+))?$";
        private static readonly IFormatProvider FORMAT = new CultureInfo("en-US");

        public Exponential(decimal value, int exponent, decimal error)
        {
            this.Significand = value;
            this.Exponent = exponent;
            this.Error = error;
            this.Normalize();
        }

        public Exponential(decimal value, int exponent)
        {
            this.Significand = value;
            this.Exponent = exponent;
            this.Error = notationError(value);
            this.Normalize();
        }

        public Exponential(decimal value)
        {
            this.Significand = value;
            this.Exponent = 0;
            this.Error = notationError(value);
            this.Normalize();
        }

        public Exponential(string s)
        {
            GroupCollection groups = Regex.Match(s, REGEX).Groups;
            string value = groups[1].Value;
            string exp = groups[4].Value;
            if (string.IsNullOrEmpty(value))
                throw new ArgumentException(string.Format("Expression '{0}' is not a valid exponential number ", s));

            if (string.IsNullOrEmpty(exp)) exp = "0";

            this.Significand = StringToDecimal(value);
            this.Exponent = Convert.ToInt32(exp);
            this.Error = notationError(this.Significand);
            this.Normalize();
        }

        public static Exponential Exact(decimal value)
        {
            return new Exponential(value, 0, 0);
        }

        public static Exponential Exact(string s)
        {
            Exponential e = new Exponential(s);
            e.Error = 0;
            return e;
        }

        public static string DecimalToString(decimal d)
        {
            return d.ToString(FORMAT);
        }

        public static decimal StringToDecimal(string s)
        {
            return (string.IsNullOrEmpty(s)) ? 0 : Convert.ToDecimal(s, FORMAT);
        }

        public static decimal Shift(decimal d, int digits)
        {
            return d * (decimal)Math.Pow(10, digits);
        }

        public Exponential Raised(int n)
        {
            Exponential e = this;
            e.Exponent += n;
            return e;
        }

        private static decimal notationError(decimal value)
        {
            // this function ASSUMES there are no exponents 
            string s = DecimalToString(value);
            int c = s.Length;
            int pt = s.IndexOf('.');
            int precision = (pt >= 0) ? c - pt : 1;

            decimal error = Shift(5m, -precision);
            return error;
        }

        [Obsolete("Structs don't need a copy method")]
        public static Exponential CopyOf(Exponential e)
        {
            return new Exponential(e.Significand, e.Exponent, e.Error);
        }

        public static Exponential Normalize(Exponential e)
        {
            Exponential result = e;
            result.Normalize();
            return result;
        }

        public void Normalize()
        {
            decimal value = this.Significand;
            if (value == 0)
                return;

            int E = 0;
            while (Math.Abs(value) >= 10)
            {
                value /= 10;
                E += 1;
            }
            while (Math.Abs(value) < 1)
            {
                value *= 10;
                E -= 1;
            }
            this.Significand = value;
            this.Exponent += E;
            this.Error = Shift(this.Error, -E);
        }

        private static Exponential rebase(Exponential a, Exponential b)
        {
            // base the value of a to the exponent of b
            Exponential result;

            int dex = b.Exponent - a.Exponent; // dex = decimal exponent
            result.Significand = Shift(a.Significand, -dex);
            result.Error = Shift(a.Error, -dex);
            result.Exponent = a.Exponent + dex;
            return result;
        }

        public static Exponential Add(Exponential a, Exponential b)
        {
            Exponential result;
            a = rebase(a, b);

            result.Significand = a.Significand + b.Significand;
            result.Exponent = a.Exponent;
            result.Error = a.Error + b.Error;
            result.Normalize();
            return result;
        }

        private static decimal factorError(decimal significant, Exponential a, Exponential b)
        {
            decimal delta_a = (a.Significand != 0) ? (a.Error / a.Significand) : 0;
            decimal delta_b = (b.Significand != 0) ? (b.Error / b.Significand) : 0;
            decimal factor = delta_a + delta_b + (a.Error * b.Error);
            return significant * factor;
        }

        public static Exponential Substract(Exponential a, Exponential b)
        {
            Exponential result;
            a = rebase(a, b);

            result.Significand = a.Significand - b.Significand;
            result.Exponent = a.Exponent;
            result.Error = a.Error + b.Error;
            result.Normalize();
            return result;
        }

        public static Exponential Multiply(Exponential a, Exponential b)
        {
            Exponential result;
            result.Significand = a.Significand * b.Significand;
            result.Exponent = checked(a.Exponent + b.Exponent); // Power() can get here with very large exponents

            result.Error = factorError(result.Significand, a, b);

            result.Normalize();
            return result;
        }

        /// <summary>
        /// Divides two exponentials
        /// </summary>
        /// <param name="a">numerator</param>
        /// <param name="b">denominator</param>
        /// <returns></returns>
        public static Exponential Divide(Exponential a, Exponential b)
        {
            Exponential result;
            result.Significand = a.Significand / b.Significand;
            result.Exponent = checked(a.Exponent - b.Exponent);
            if (a.Significand == 0)
            {
                result.Error = a.Error / b.Significand;
            }
            else
            {
                result.Error = factorError(result.Significand, a, b);
            }


            result.Normalize();
            return result;
        }

        /// <summary>
        /// Compares the values of two exponentials. The error margins take no part in it.
        /// </summary>
        /// <returns>-1 if <paramref name="a"/> is less than <paramref name="b"/>, 0 if they are equal, 1 if it is greater</returns>
        public static int Compare(Exponential a, Exponential b)
        {
            a.Normalize();
            b.Normalize();

            int signA = Math.Sign(a.Significand);
            int signB = Math.Sign(b.Significand);
            if (signA != signB || signA == 0)
                return signA.CompareTo(signB);

            // Both are normalized and have the same sign, so the larger exponent has the larger magnitude.
            int magnitude = a.Exponent != b.Exponent
                ? a.Exponent.CompareTo(b.Exponent)
                : Math.Abs(a.Significand).CompareTo(Math.Abs(b.Significand));
            return signA * magnitude;
        }

        /// <summary>
        /// Compares the values of two exponentials, and takes two values as equal when they differ by at most
        /// one part in 10 to the power of <paramref name="significantDigits"/>. The error margins take no part in it.
        /// </summary>
        /// <returns>-1 if <paramref name="a"/> is less than <paramref name="b"/>, 0 if they are equal, 1 if it is greater</returns>
        public static int Compare(Exponential a, Exponential b, int significantDigits)
        {
            int order = Compare(a, b);
            if (order == 0 || a.Significand == 0 || b.Significand == 0)
                return order;

            a.Normalize();
            b.Normalize();
            if (Math.Sign(a.Significand) != Math.Sign(b.Significand) || Math.Abs(a.Exponent - b.Exponent) > 1)
                return order;

            // Both are normalized, so a significand moved up by one exponent stays far inside the range of a decimal.
            decimal left = Math.Abs(a.Exponent > b.Exponent ? a.Significand * 10 : a.Significand);
            decimal right = Math.Abs(b.Exponent > a.Exponent ? b.Significand * 10 : b.Significand);
            decimal tolerance = Shift(Math.Max(left, right), -significantDigits);
            return Math.Abs(left - right) <= tolerance ? 0 : order;
        }

        public static Exponential operator +(Exponential a, Exponential b)
        {
            return Exponential.Add(a, b);
        }

        public static Exponential operator -(Exponential a, Exponential b)
        {
            return Exponential.Substract(a, b);
        }

        public static Exponential operator *(Exponential a, Exponential b)
        {
            return Exponential.Multiply(a, b);
        }

        public static Exponential operator /(Exponential a, Exponential b)
        {
            return Exponential.Divide(a, b);
        }

        public static bool operator ==(Exponential a, Exponential b)
        {
            return (a.Significand == b.Significand) && (a.Exponent == b.Exponent) && (a.Error == b.Error);
        }

        public static bool operator !=(Exponential a, Exponential b)
        {
            return !(a == b);
        }

        public override bool Equals(object obj)
        {
            return base.Equals(obj);
        }

        public override int GetHashCode()
        {
            return base.GetHashCode();
        }

        public static implicit operator Exponential(decimal value)
        {
            return new Exponential(value);
        }

        public static explicit operator Exponential(double value)
        {
            decimal d = (decimal)value;
            return new Exponential(d);
        }

        public static implicit operator Exponential(int value)
        {
            return new Exponential(value, 0, 0);
        }

        public static explicit operator decimal(Exponential value)
        {
            return value.ToDecimal();
        }

        private static int numberIndex(string s)
        {
            int i = 0;
            while (i < s.Length - 1 && ((s[i] == '0') || s[i] == '.'))
            {
                i++;
            }
            return i;
        }

        private static string round(string s, int pos)
        {
            if (pos < 1) pos = 1;

            int reminder = 0;
            StringBuilder b = new StringBuilder(s);
            while (b.Length <= pos)
            {
                if (b.Length == 1) b.Append('.');
                b.Append('0');
            }
            for (int i = b.Length - 1; i >= pos - 1; i--) //pos-1 for the period
            {
                if (b[i] == '.') continue;
                int n = (int)Char.GetNumericValue(b[i]);
                n += reminder;

                reminder = n / 10;
                n = n % 10;
                reminder += (n > 5) ? 1 : 0;
                char c = Convert.ToString(n)[0];
                b[i] = c;
            }

            string output = b.ToString();

            output = (pos > output.Length) ? output : output.Substring(0, pos);
            if (output.EndsWith(".")) output = output.Remove(output.Length - 1);
            return output;
        }

        public string SignificandText
        {
            get
            {
                string significand = DecimalToString(this.Significand);
                if (this.Error != 0)
                {
                    string error = DecimalToString(this.Error);
                    int p = numberIndex(error);
                    if (Char.GetNumericValue(error[p]) > 5) p++;
                    significand = round(significand, p);
                }
                return significand;
            }
        }
        public string ValueText
        {
            get
            {
                string significand = DecimalToString(this.Significand);
                if (this.Error != 0)
                {
                    string error = DecimalToString(this.Error);
                    int p = numberIndex(error);
                    significand = round(significand, p);
                }
                return significand;
            }
        }

        public override string ToString()
        {
            string significand = DecimalToString(this.Significand);
            string error = DecimalToString(this.Error);
            if (this.Error != 0)
            {
                int p = numberIndex(error);
                significand = round(significand, p + 1);
                error = round(error, p + 1);
            }

            return string.Format("[{0}±{2}]e{1}", significand, this.Exponent, error);
        }

        public static bool Similar(Exponential a, Exponential b)
        {
            return a.ToString() == b.ToString();
        }

        public decimal ToDecimal()
        {
            return this.Significand * (decimal)Math.Pow(10, this.Exponent);
            // todo: remove precision to reflect real error
        }

        public double ValueToFloat()
        {
            return (double)this.Significand * Math.Pow(10, this.Exponent);
        }

        public double ErrorToFloat()
        {
            return (double)this.Error * Math.Pow(10, this.Exponent);
        }

        /// <summary>
        /// Tests if the an number including error margin lies within the error margin of the given value.
        /// </summary>
        /// <param name="e">the value that determines the range</param>
        public bool Approximates(Exponential e)
        {
            bool expo = (this.Exponent == e.Exponent);
            bool sigp = (e.Significand + e.Error) >= (this.Significand + this.Error);
            bool sigm = (e.Significand - e.Error) <= (this.Significand - this.Error);

            return expo && sigp && sigm;
        }

        public bool Approximates(string s)
        {
            Exponential e = new Exponential(s);
            return Approximates(e);

        }

        /// <summary>
        /// Raises a value to an integer power.
        /// </summary>
        /// <remarks>This multiplies decimals, as calculating with doubles would leave noise after about 15 digits.</remarks>
        public static Exponential Power(Exponential value, int power)
        {
            Exponential result = One;

            // By squaring, since a unit with a very large exponent can come from user input.
            for (long n = Math.Abs((long)power); n > 0; n /= 2)
            {
                if (n % 2 == 1) result = Multiply(result, value);
                if (n > 1) value = Multiply(value, value);
            }

            return power < 0 ? Divide(One, result) : result;
        }

        /// <summary>
        /// Raise value with 10^digits.
        /// </summary>
        public static Exponential Raise(Exponential value, int digits)
        {
            return value.Raised(digits);
        }

        /// <summary>
        /// Returns Exponential of exactly 1 with no measurement error.
        /// </summary>
        public static Exponential One
        {
            get
            {
                return Exponential.Exact(1);
            }
        }

        /// <summary>
        /// Returns Exponential of exactly 0 with no measurement error.
        /// </summary>
        public static Exponential Zero
        {
            get
            {
                return Exponential.Exact(0);
            }
        }
    }


}
