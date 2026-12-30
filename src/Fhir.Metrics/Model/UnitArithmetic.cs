/*
* Copyright (c) 2026, Firely (info@fire.ly) and contributors
* See the file CONTRIBUTORS for details.
*
* This file is licensed under the BSD 3-Clause license
*/

#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Fhir.Metrics
{
    /// <summary>
    /// A value and a unit as an operand of <see cref="UnitArithmetic"/>.
    /// </summary>
    /// <param name="Value">the exact value</param>
    /// <param name="Decimals">the number of decimal places the value is written with</param>
    /// <param name="Unit">the unit as it is written</param>
    /// <param name="Metric">the parsed unit</param>
    /// <param name="Scale">the size and the dimension of the complete unit</param>
    internal sealed record Operand(Rational Value, int Decimals, string Unit, Metric Metric, UnitScale Scale)
    {
        /// <summary>
        /// Whether the unit is '1', with or without an annotation
        /// </summary>
        public bool IsUnity => Metric.Axes.All(a => a.IsUnity);

        public bool HasAnnotation => Metric.Axes.Any(a => a.Annotation != null);
    }

    /// <summary>
    /// Arithmetic on quantities that answers in the units of the operands.
    /// </summary>
    /// <remarks>
    /// The methods throw an <see cref="ArgumentException"/> for a unit or a value that is not valid and for units that are
    /// not commensurable where they must be, a <see cref="DivideByZeroException"/> for a divisor of zero and an
    /// <see cref="OverflowException"/> for a result that a decimal cannot hold.
    /// </remarks>
    internal sealed class UnitArithmetic(SystemOfUnits system)
    {
        private readonly ConcurrentDictionary<Unit, UnitScale> _scales = new();

        /// <summary>
        /// Reads a quantity. A unit of null stands for the unity.
        /// </summary>
        public Operand Read(string value, string? unit)
        {
            Rational number = Rational.Parse(value, out int decimals);
            Metric metric = ReadUnit(unit);
            return new Operand(number, decimals, unit ?? Metrics.Unity.Symbol, metric, ScaleOf(metric));
        }

        /// <summary>
        /// Reads a unit. Only null stands for the unity; an empty text is not a unit.
        /// </summary>
        public Metric ReadUnit(string? unit)
        {
            if (unit == null)
                return new Metric(new List<Metric.Axis>());

            if (unit.Length == 0)
                throw new ArgumentException("An empty text is not a unit");

            return system.Metric(unit);
        }

        public UnitScale ScaleOf(Metric metric)
        {
            UnitScale scale = UnitScale.Unity;
            foreach (Metric.Axis axis in metric.Axes)
            {
                scale = scale.Multiply(ScaleOf(axis.Prefix, axis.Unit), axis.Exponent);
            }
            return scale;
        }

        private UnitScale ScaleOf(Prefix? prefix, Unit unit)
        {
            if (ReferenceEquals(unit, Metrics.Unity))
                return UnitScale.Unity;

            // A number is a new unit each time it is read, so it does not belong in the cache.
            if (unit is FactorUnit factor)
                return UnitScale.Unity.Multiply(Rational.From(factor.Number));

            UnitScale scale = _scales.GetOrAdd(unit, FindScale);
            return prefix == null ? scale : scale.Multiply(Rational.From(prefix.Factor));
        }

        private UnitScale FindScale(Unit unit)
        {
            Conversion? conversion = unit.IsBase || unit.IsSpecial ? null : system.Conversions.Find(unit);

            // UCUM defines an arbitrary unit as the unity, except when it is another name of an arbitrary unit: [IU] is [iU].
            if (conversion == null || (unit.IsArbitrary && !conversion.To.Axes.Any(a => a.Unit.IsArbitrary)))
                return UnitScale.Of(unit);

            return ScaleOf(conversion.To).Multiply(conversion.Factor ?? Rational.From(conversion.Convert(1).Value));
        }

        public decimal Convert(Operand quantity, string? targetUnit)
        {
            UnitScale target = ScaleOf(ReadUnit(targetUnit));
            return ValueIn(target, quantity).ToDecimal(0);
        }

        public int Compare(Operand left, Operand right)
        {
            CheckCommensurable(left, right);
            return (left.Value * left.Scale.Factor).CompareTo(right.Value * right.Scale.Factor);
        }

        /// <summary>
        /// A hash code that is the same for two quantities that <see cref="Compare"/> finds equal.
        /// </summary>
        public int GetHashCode(Operand quantity)
        {
            // The order of the dimensions differs between units, so their hash codes are added up.
            int dimensions = 0;
            foreach ((Unit unit, int exponent) in quantity.Scale.Dimensions)
            {
                dimensions = unchecked(dimensions + HashCode.Combine(unit.Symbol, exponent));
            }
            return HashCode.Combine(quantity.Value * quantity.Scale.Factor, dimensions);
        }

        public (decimal value, string unit) Add(Operand left, Operand right)
        {
            Operand smallest = MostGranular(left, right);
            Rational sum = ValueIn(smallest.Scale, left) + ValueIn(smallest.Scale, right);
            return (sum.ToDecimal(Math.Max(left.Decimals, right.Decimals)), smallest.Unit);
        }

        public (decimal value, string unit) Subtract(Operand left, Operand right)
        {
            Operand smallest = MostGranular(left, right);
            Rational difference = ValueIn(smallest.Scale, left) - ValueIn(smallest.Scale, right);
            return (difference.ToDecimal(Math.Max(left.Decimals, right.Decimals)), smallest.Unit);
        }

        public (decimal value, string unit) Modulo(Operand left, Operand right)
        {
            Rational dividend = left.Value;
            Rational divisor = right.Value;
            string unit = left.Unit;

            if (!IsPlainNumber(left, right))
            {
                Operand smallest = MostGranular(left, right);
                dividend = ValueIn(smallest.Scale, left);
                divisor = ValueIn(smallest.Scale, right);
                unit = smallest.Unit;
            }

            Rational remainder = dividend - divisor * Rational.Truncate(dividend / divisor);
            return (remainder.ToDecimal(Math.Max(left.Decimals, right.Decimals)), unit);

            // A divisor without a unit leaves the unit of the dividend as it is. An annotation adds no dimension to '1', so
            // such a divisor also divides a unit that it is not commensurable with.
            static bool IsPlainNumber(Operand left, Operand right) =>
                right.IsUnity && (!right.HasAnnotation || !left.Scale.IsCommensurableWith(right.Scale));
        }

        public (decimal value, string unit) Multiply(Operand left, Operand right)
        {
            (Rational factor, string unit) = CombineUnits(left.Metric, right.Metric, divide: false);
            return ((left.Value * right.Value * factor).ToDecimal(left.Decimals + right.Decimals), unit);
        }

        public (decimal value, string unit) Divide(Operand left, Operand right)
        {
            (Rational factor, string unit) = CombineUnits(left.Metric, right.Metric, divide: true);
            return ((left.Value / right.Value * factor).ToDecimal(Math.Max(0, left.Decimals - right.Decimals)), unit);
        }

        public (decimal value, string unit) TruncatedDivide(Operand left, Operand right)
        {
            // A divisor '1' keeps the unit of the dividend, also when that has no dimension: 7 '%' div 2 '1' is 3 '%'.
            bool isPlainNumber = right.IsUnity && !right.HasAnnotation;

            (Rational factor, string unit) = !isPlainNumber && left.Scale.IsCommensurableWith(right.Scale)
                ? (left.Scale.Factor / right.Scale.Factor, Metrics.Unity.Symbol)
                : CombineUnits(left.Metric, right.Metric, divide: true);

            return (Rational.Truncate(left.Value / right.Value * factor).ToDecimal(0), unit);
        }

        private static void CheckCommensurable(Operand left, Operand right)
        {
            if (!left.Scale.IsCommensurableWith(right.Scale))
                throw new ArgumentException($"The units '{left.Unit}' and '{right.Unit}' are not commensurable");
        }

        // The operand with the smallest unit, or the left one when the units have the same size
        private static Operand MostGranular(Operand left, Operand right)
        {
            CheckCommensurable(left, right);
            return right.Scale.Factor.CompareTo(left.Scale.Factor) < 0 ? right : left;
        }

        private static Rational ValueIn(UnitScale target, Operand quantity)
        {
            if (!quantity.Scale.IsCommensurableWith(target))
                throw new ArgumentException($"The unit '{quantity.Unit}' cannot be converted to a unit of another dimension");

            return quantity.Value * quantity.Scale.Factor / target.Factor;
        }

        /// <summary>
        /// Multiplies or divides two units by the rules of HL7 FHIR-60557: equal atoms are combined, an atom of one operand
        /// that is commensurable with another atom of the other operand is converted, and every other atom is kept.
        /// </summary>
        /// <returns>The unit, and the factor that the conversions and the numbers in the units contribute to the value.</returns>
        private (Rational factor, string unit) CombineUnits(Metric left, Metric right, bool divide)
        {
            Rational factor = Rational.One;
            var atoms = new List<Atom>();
            AddAtoms(left, isLeft: true);
            AddAtoms(right, isLeft: false);
            atoms.RemoveAll(a => a.Exponent == 0);

            for (int i = 0; i < atoms.Count; i++)
            {
                List<Atom> group = atoms.Skip(i).Where(a => AreConvertible(atoms[i], a)).ToList();
                if (group.Count < 2 || !group.Any(a => a.RemainsFromLeft) || !group.Any(a => a.RemainsFromRight))
                    continue;

                int exponent = group.Sum(a => a.Exponent);

                // The ratio of two numerators keeps its meaning: 'mg' divided by 'kg' is 'mg/kg'.
                if (divide && exponent == 0 && group.All(a => a.LeftExponent >= 0 && a.RightExponent <= 0))
                    continue;

                // MinBy and MaxBy give the first atom when the sizes are equal, which is the one of the left operand.
                Atom target = (exponent < 0 ? group.MaxBy(a => a.Scale.Factor) : group.MinBy(a => a.Scale.Factor))!;
                foreach (Atom atom in group)
                {
                    factor *= Rational.Pow(atom.Scale.Factor / target.Scale.Factor, atom.Exponent);
                }

                // Every atom of the group is at i or behind it
                atoms.RemoveAll(group.Contains);
                atoms.Insert(i, target with { LeftExponent = exponent, RightExponent = 0 });
            }

            return (factor, Format(atoms.Where(a => a.Exponent != 0)));

            void AddAtoms(Metric metric, bool isLeft)
            {
                foreach (Metric.Axis axis in metric.Axes)
                {
                    int exponent = !isLeft && divide ? -axis.Exponent : axis.Exponent;

                    // A number is a part of the value. Only its annotation, if it has one, is a part of the unit.
                    Unit unit = axis.Unit;
                    if (unit is FactorUnit number)
                    {
                        factor *= Rational.Pow(Rational.From(number.Number), exponent);
                        unit = Metrics.Unity;
                    }

                    if (ReferenceEquals(unit, Metrics.Unity) && axis.Annotation == null)
                        continue;

                    int index = atoms.FindIndex(a => a.Unit == unit && a.Prefix == axis.Prefix && a.Annotation == axis.Annotation);
                    if (index < 0)
                    {
                        index = atoms.Count;
                        atoms.Add(new Atom(axis.Prefix, unit, axis.Annotation, ScaleOf(axis.Prefix, unit)));
                    }

                    atoms[index] = isLeft
                        ? atoms[index] with { LeftExponent = checked(atoms[index].LeftExponent + exponent) }
                        : atoms[index] with { RightExponent = checked(atoms[index].RightExponent + exponent) };
                }
            }
        }

        /// <summary>
        /// Whether an atom can be converted to another one. Without a dimension only the prefix may differ: 'mol' and 'mmol'
        /// convert, 'mol' and '%' do not. An atom on a scale with an offset or a function never converts.
        /// </summary>
        private static bool AreConvertible(Atom a, Atom b)
        {
            if (ReferenceEquals(a, b))
                return true;

            if (a.Unit.IsSpecial || b.Unit.IsSpecial)
                return false;

            if (a.Unit.IsArbitrary || b.Unit.IsArbitrary || a.Scale.Dimensions.Count == 0)
                return a.Unit == b.Unit && a.Prefix != b.Prefix;

            return a.Scale.IsCommensurableWith(b.Scale);
        }

        private static string Format(IEnumerable<Atom> atoms)
        {
            var numerator = new StringBuilder();
            var denominator = new StringBuilder();

            foreach (Atom atom in atoms)
            {
                int exponent = Math.Abs(atom.Exponent);

                // An annotation on its own cannot carry an exponent, so it is repeated.
                int count = atom.IsOnlyAnnotation ? exponent : 1;
                string symbol = atom.IsOnlyAnnotation
                    ? atom.Annotation!
                    : atom.Prefix?.Symbol + atom.Unit.Symbol + (exponent == 1 ? "" : exponent.ToString(CultureInfo.InvariantCulture)) + atom.Annotation;

                for (int i = 0; i < count; i++)
                {
                    if (atom.Exponent < 0)
                        denominator.Append('/').Append(symbol);
                    else
                        numerator.Append(numerator.Length == 0 ? "" : ".").Append(symbol);
                }
            }

            string unit = numerator.Append(denominator).ToString();
            return unit.Length == 0 ? Metrics.Unity.Symbol : unit;
        }

        /// <summary>
        /// A unit with its prefix and annotation, and the exponents it has in the operands of a multiplication. For a
        /// division the exponent in the right operand is negated.
        /// </summary>
        private sealed record Atom(Prefix? Prefix, Unit Unit, string? Annotation, UnitScale Scale)
        {
            public int LeftExponent { get; init; }
            public int RightExponent { get; init; }

            public int Exponent => LeftExponent + RightExponent;

            // An atom that is in both operands with opposite signs only remains from the operand where it has the larger power.
            public bool RemainsFromLeft => Math.Sign(LeftExponent) == Math.Sign(Exponent);
            public bool RemainsFromRight => Math.Sign(RightExponent) == Math.Sign(Exponent);

            public bool IsOnlyAnnotation => ReferenceEquals(Unit, Metrics.Unity);
        }
    }
}
