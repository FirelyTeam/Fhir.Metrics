/*
* Copyright (c) 2014, Furore (info@furore.com) and contributors
* See the file CONTRIBUTORS for details.
*
* This file is licensed under the BSD 3-Clause license
*/

using System.Globalization;

namespace Fhir.Metrics
{
    /// <summary>
    /// A whole number that is written as a component of a unit expression, like the 10 in <c>10.L/min</c> or the 8 in
    /// <c>mg/(8.h)</c>. It has no dimension: bringing a quantity to its canonical form multiplies the number into
    /// the value.
    /// </summary>
    internal sealed class FactorUnit : Unit
    {
        private readonly Exponential _value;

        private FactorUnit(string digits, decimal value) : base(digits, digits, null)
        {
            _value = Exponential.Exact(value);
            Number = value;
        }

        public decimal Number { get; }

        /// <summary>
        /// Reads a component that consists of digits only.
        /// </summary>
        public static bool TryParse(string expression, out FactorUnit factor)
        {
            factor = null;
            if (string.IsNullOrEmpty(expression))
                return false;

            foreach (char c in expression)
            {
                if (c < '0' || c > '9')
                    return false;
            }

            if (!decimal.TryParse(expression, NumberStyles.None, CultureInfo.InvariantCulture, out decimal value) || value == 0)
                return false;

            factor = new FactorUnit(expression, value);
            return true;
        }

        /// <summary>
        /// Multiplies <paramref name="value"/> by the number raised to <paramref name="exponent"/>.
        /// </summary>
        public Exponential Apply(Exponential value, int exponent)
        {
            for (int i = 0; i < exponent; i++)
                value *= _value;

            for (int i = 0; i > exponent; i--)
                value /= _value;

            return value;
        }
    }
}
