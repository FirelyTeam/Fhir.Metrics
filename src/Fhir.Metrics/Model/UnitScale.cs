/*
* Copyright (c) 2026, Firely (info@fire.ly) and contributors
* See the file CONTRIBUTORS for details.
*
* This file is licensed under the BSD 3-Clause license
*/

#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace Fhir.Metrics
{
    /// <summary>
    /// The size of a unit and the dimension it measures: 1 'km' is 1000 (<see cref="Factor"/>) times the meter to the
    /// power 1 (<see cref="Dimensions"/>).
    /// </summary>
    /// <remarks>
    /// An arbitrary unit, such as [IU], and a unit on a scale with an offset or a function, such as Cel, are a dimension of
    /// their own, as they are commensurable with no other unit.
    /// </remarks>
    internal sealed class UnitScale
    {
        public static readonly UnitScale Unity = new UnitScale(Rational.One, new Dictionary<Unit, int>());

        public readonly Rational Factor;

        /// <summary>
        /// The units that cannot be expressed in another one, each with its exponent, which is never zero
        /// </summary>
        public readonly IReadOnlyDictionary<Unit, int> Dimensions;

        private UnitScale(Rational factor, Dictionary<Unit, int> dimensions)
        {
            Factor = factor;
            Dimensions = dimensions;
        }

        public static UnitScale Of(Unit dimension) => new UnitScale(Rational.One, new Dictionary<Unit, int> { [dimension] = 1 });

        public UnitScale Multiply(Rational factor) => new UnitScale(Factor * factor, new Dictionary<Unit, int>(Dimensions));

        /// <summary>
        /// Multiplies this scale by <paramref name="other"/> raised to <paramref name="exponent"/>.
        /// </summary>
        public UnitScale Multiply(UnitScale other, int exponent)
        {
            var dimensions = new Dictionary<Unit, int>(Dimensions);
            foreach ((Unit unit, int power) in other.Dimensions)
            {
                int sum = checked(dimensions.GetValueOrDefault(unit) + power * exponent);
                if (sum == 0)
                    dimensions.Remove(unit);
                else
                    dimensions[unit] = sum;
            }
            return new UnitScale(Factor * Rational.Pow(other.Factor, exponent), dimensions);
        }

        public bool IsCommensurableWith(UnitScale other) =>
            Dimensions.Count == other.Dimensions.Count
            && Dimensions.All(d => other.Dimensions.TryGetValue(d.Key, out int exponent) && exponent == d.Value);
    }
}
