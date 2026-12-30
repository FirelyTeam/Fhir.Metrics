#nullable enable
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Fhir.Metrics;

/// <summary>
/// Service interface for canonicalization, comparison and arithmetic operations on UCUM quantities. The service uses tuples (string, string, string) to represent quantities.
/// </summary>
/// <remarks>
/// <para>Every operation returns false for a unit that is not valid UCUM (an empty text included), a value that is not a number, a divisor of zero and a result
/// that a decimal cannot hold. A unit of null stands for the unity '1'.</para>
/// <para>Two units are commensurable when they have the same dimension. An arbitrary unit, such as [IU], is a dimension of its own, so '[IU]/L' is commensurable
/// with '[IU]/mL', but '[IU]' is not with '1' or with '[arb'U]'. So is a unit on a scale with an offset or a function, such as Cel or [pH]: it is not converted to
/// another unit. Units without a dimension ('1', '%', '[ppm]', 'mol/mol') are commensurable with each other. An annotation, such as {cells}, never changes a dimension.</para>
/// <para>Except for <see cref="TryCanonicalize"/>, values are calculated exactly, and only a result that does not fit in a decimal is rounded, to the digits that a decimal has.</para>
/// </remarks>
public interface IMetricService
{
    /// <summary>
    /// Tries to convert a given quantity to its canonical form: in base units without a prefix. An arbitrary unit, such as [IU], stays in the canonical unit,
    /// as no base unit expresses it: 1 '[IU]/L' is 1000 '[iU].m-3'.
    /// </summary>
    /// <param name="quantity">the quantity to convert</param>
    /// <param name="canonical">the canonicalized quantity, or null if the operation failed</param>
    /// <returns>true if the canonicalization succeeded, false otherwise</returns>
    public bool TryCanonicalize((string value, string unit, string? codesystem) quantity, [NotNullWhen(true)] out (string value, string unit, string? codesystem)? canonical);

    /// <summary>
    /// Tells whether a unit is a valid UCUM expression.
    /// </summary>
    /// <param name="unit">the unit to check</param>
    /// <returns>true if the unit is valid, false otherwise, also for null and an empty text</returns>
    public bool IsValidUnit([NotNullWhen(true)] string? unit);

    /// <summary>
    /// Tells whether two units have the same dimension, so that quantities in these units can be converted, compared, added and subtracted.
    /// </summary>
    /// <param name="unit1">the first unit</param>
    /// <param name="unit2">the second unit</param>
    /// <returns>true if the units are commensurable, false if they are not or if one of them is not valid</returns>
    public bool AreCommensurable(string? unit1, string? unit2);
    
    /// <summary>
    /// Tries to divide quantity 1 by quantity 2. This will also perform a division of the units. 
    /// </summary>
    /// <remarks>
    /// <para>The result is in the units of the operands: 12 'cm2' / 3 'cm' = 4 'cm' and 90 'mg/dL' / 5 'mmol/L' = 180 'mg/mmol'. The unit is formed as
    /// in <see cref="TryMultiply"/>, after the exponents of the unit of quantity 2 are negated.</para>
    /// <para>Commensurable atoms that all come from the numerators of the operands, and that would cancel each other, stay as a ratio:
    /// 350 'mg' / 70 'kg' = 5 'mg/kg'. Equal atoms do cancel: 6 'm' / 2 'm' = 3 '1'.</para>
    /// </remarks>
    /// <param name="quantity1">the quantity to perform the operation on</param>
    /// <param name="quantity2">the quantity to divide the first quantity by</param>
    /// <param name="result">the result of the division in the units of the operands, or null if the operation failed</param>
    /// <returns>true if the operation succeeded, false otherwise</returns>
    public bool TryDivide((string value, string unit, string? codesystem) quantity1, (string value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out (string value, string unit, string? codesystem)? result);

    /// <summary>
    /// Tries to divide quantity 1 by quantity 2 and truncates the quotient toward zero (the 'div' operator of CQL and FHIRPath).
    /// </summary>
    /// <remarks>
    /// This differs from <see cref="TryDivide"/> in the unit when the complete units of the operands are commensurable. The quotient is then the number of times
    /// that quantity 2 fits in quantity 1, with the unit '1': 250 'cm' div 1 'm' = 2 '1', where the division gives 250 'cm/m'. In every other case, and when
    /// the unit of quantity 2 is '1', the unit is that of the division: 7 'cm2' div 2 'cm' = 3 'cm' and 7 '%' div 2 '1' = 3 '%'.
    /// </remarks>
    /// <param name="quantity1">the quantity to perform the operation on</param>
    /// <param name="quantity2">the quantity to divide the first quantity by</param>
    /// <param name="result">the truncated quotient, or null if the operation failed</param>
    /// <returns>true if the operation succeeded, false otherwise</returns>
    public bool TryTruncatedDivide((string value, string unit, string? codesystem) quantity1, (string value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out (string value, string unit, string? codesystem)? result);

    /// <summary>
    /// Tries to get the remainder of the truncated division of quantity 1 by quantity 2 (the 'mod' operator of CQL and FHIRPath). Will fail if the units have different dimensions.
    /// </summary>
    /// <remarks>
    /// The result is in the smaller of the two units, or in the unit of quantity 1 when they have the same size: 1.0 'm' mod 30.0 'cm' = 10.0 'cm'. It has
    /// the sign of quantity 1. When the unit of quantity 2 is '1', the values are divided as they are and the unit of quantity 1 is kept: 10 'g' mod 3 '1' = 1 'g'.
    /// </remarks>
    /// <param name="quantity1">the quantity to perform the operation on</param>
    /// <param name="quantity2">the quantity to divide the first quantity by</param>
    /// <param name="result">the remainder, or null if the operation failed</param>
    /// <returns>true if the operation succeeded, false otherwise</returns>
    public bool TryModulo((string value, string unit, string? codesystem) quantity1, (string value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out (string value, string unit, string? codesystem)? result);
    
    /// <summary>
    /// Tries to multiply quantity 1 with quantity 2. This will also perform a multiplication of the units
    /// </summary>
    /// <remarks>
    /// The result is in the units of the operands, by the rules of HL7 FHIR-60557:
    /// <list type="number">
    /// <item>The exponents of equal atoms are added, and an atom with exponent zero drops out: 2 'cm' * 3 'cm' = 6 'cm2'. Atoms are equal when their
    /// prefix, unit and annotation are.</item>
    /// <item>An atom of one operand that is commensurable with a different atom of the other operand is converted, to the smaller one when the combined exponent is
    /// positive and to the larger one when it is negative: 100 'mL/h' * 30 'min' = 50 'mL' and 1 '/m' * 1 '/cm' = 100 '/m2'. An atom without a dimension
    /// (%, mol, [IU]) is only converted to the same unit with another prefix, and an atom like Cel or [pH] never.</item>
    /// <item>Every other atom is kept as it is written, with its annotation. The unit is '1' when no atoms are left.</item>
    /// </list>
    /// A number in a unit, like the 10 in '10.L/min', is multiplied into the value.
    /// </remarks>
    /// <param name="quantity1">the quantity to perform the operation on</param>
    /// <param name="quantity2">the quantity to multiply the first quantity by</param>
    /// <param name="result">the result of the multiplication in the units of the operands, or null if the operation failed</param>
    /// <returns>true if the operation succeeded, false otherwise</returns>
    public bool TryMultiply((string value, string unit, string? codesystem) quantity1, (string value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out (string value, string unit, string? codesystem)? result);
    
    /// <summary>
    /// Tries to compare quantity 1 with quantity 2. Will fail if the units have different dimensions.
    /// </summary>
    /// <remarks>
    /// The values are compared exactly, as if both were in the same unit. The precision of a value takes no part in it: 1 'kg' is greater than 999 'g', and 1.0 'g' equals 1000 'mg'.
    /// </remarks>
    /// <param name="quantity1"></param>
    /// <param name="quantity2"></param>
    /// <param name="result">&lt;0 if quantity1 &lt; quantity2, 0 if quantity1 == quantity2, &gt;0 if quantity1 &gt; quantity2, or null if the operands could not be compared</param>
    /// <returns>true if the operation succeeded, false otherwise</returns>
    public bool TryCompare((string value, string unit, string? codesystem) quantity1, (string value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out int? result);

    /// <summary>
    /// Tries to get a hash code that is the same for all quantities that are equal by <see cref="TryCompare"/>, such as 1 'Hz' and 60 '/min'.
    /// The hash code is only valid within the running process.
    /// </summary>
    /// <param name="quantity">the quantity to get the hash code of</param>
    /// <param name="hashCode">the hash code, or null if the operation failed</param>
    /// <returns>true if the operation succeeded, false otherwise</returns>
    public bool TryGetHashCode((string value, string unit, string? codesystem) quantity, [NotNullWhen(true)] out int? hashCode);
    
    /// <summary>
    /// Tries to convert quantity 1 to the target unit. Will fail if the units have different dimensions, or if the target unit could not be found.
    /// </summary>
    /// <param name="quantity">the quantity to convert</param>
    /// <param name="targetUnit">the target unit</param>
    /// <param name="converted">the result if the conversion, or null if the operation failed</param>
    /// <returns>true if the conversion succeeded, false otherwise</returns>
    public bool TryConvertTo((string value, string unit, string? codesystem) quantity, string targetUnit, [NotNullWhen(true)] out (string value, string unit, string? codesystem)? converted);
    
    /// <summary>
    /// Tries to subtract quantity 2 from quantity 1. Will fail if the units have different dimensions.
    /// </summary>
    /// <param name="quantity1">the quantity to subtract from</param>
    /// <param name="quantity2">the quantity to subtract from the first operand</param>
    /// <param name="result">the result of the subtraction in the smaller of the two units, or in the unit of quantity 1 when they have the same size, or null if the operation failed</param>
    /// <returns>true if the operation succeeded, false otherwise</returns>
    public bool TrySubtract((string value, string unit, string? codesystem) quantity1, (string value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out (string value, string unit, string? codesystem)? result);
    
    /// <summary>
    /// Tries to add quantity 2 to quantity 1. Will fail if the units have different dimensions.
    /// </summary>
    /// <param name="quantity1">the quantity to add to</param>
    /// <param name="quantity2">the quantity to add to the first operand</param>
    /// <param name="result">the result of the addition in the smaller of the two units, or in the unit of quantity 1 when they have the same size (1 'm' + 1 'cm' = 101 'cm'), or null if the operation failed</param>
    /// <returns>true if the operation succeeded, false otherwise</returns>
    public bool TryAdd((string value, string unit, string? codesystem) quantity1, (string value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out (string value, string unit, string? codesystem)? result);
}

/// <summary>
/// Overloads of the <see cref="IMetricService"/> members that take and return native decimals instead of strings.
/// </summary>
/// <remarks>
/// A value the service returns is accepted in plain notation (2500.0) and in exponential notation (2.5E+03, 6.6E-5). A value a decimal
/// cannot hold makes the call return false: one that is too large (1E+29), and one with a non-zero digit beyond the 28th decimal place
/// (1.5E-28, 6.6E-31). A decimal keeps 28 decimal places and would round such a digit away, and the rounded value would hide that it was lost.
/// </remarks>
public static class MetricServiceExtensions
{
    /// <summary>
    /// Parses a value the service returned, in plain or exponential notation. Fails for a value that does not fit in a decimal, and for
    /// a value with a non-zero digit beyond the 28th decimal place, which a decimal would round away.
    /// </summary>
    private static bool TryParseValue(string value, out decimal result)
    {
        if (!decimal.TryParse(value, NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out result)
            || HasDigitBeyondDecimalScale(value))
        {
            result = 0;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Whether a non-zero digit of the value lies beyond the 28th decimal place, the last one a decimal keeps. Only called for text that
    /// <see cref="decimal.TryParse(string, NumberStyles, IFormatProvider, out decimal)"/> accepted, so the exponent, when present, is a sign and digits.
    /// </summary>
    private static bool HasDigitBeyondDecimalScale(string value)
    {
        const int decimalScale = 28;
        var digitCount = 0;
        var integerDigitCount = -1;
        var lastNonZeroDigit = -1;
        var index = 0;

        for (; index < value.Length && value[index] is not ('e' or 'E'); index++)
        {
            var c = value[index];
            if (c == '.')
            {
                integerDigitCount = digitCount;
            }
            else if (c is >= '0' and <= '9')
            {
                if (c != '0')
                {
                    lastNonZeroDigit = digitCount;
                }

                digitCount++;
            }
            // A sign, a thousands separator and white space carry no digit.
        }

        if (lastNonZeroDigit < 0)
        {
            return false; // zero is kept as it is
        }

        if (integerDigitCount < 0)
        {
            integerDigitCount = digitCount;
        }

        var lastNonZeroPlace = lastNonZeroDigit - integerDigitCount + 1;
        return lastNonZeroPlace - ReadExponent(value, index) > decimalScale;
    }

    /// <summary>
    /// Reads the exponent that follows the marker at <paramref name="markerIndex"/>, or 0 when the value has none. The digits are read
    /// while the exponent stays far below <see cref="int.MaxValue"/>, so an absurd exponent cannot overflow it.
    /// </summary>
    private static int ReadExponent(string value, int markerIndex)
    {
        const int exponentCap = 100_000_000;
        var index = markerIndex + 1;
        if (index >= value.Length)
        {
            return 0;
        }

        var negative = value[index] == '-';
        if (negative || value[index] == '+')
        {
            index++;
        }

        var exponent = 0;
        for (; index < value.Length && value[index] is >= '0' and <= '9' && exponent < exponentCap; index++)
        {
            exponent = exponent * 10 + (value[index] - '0');
        }

        return negative ? -exponent : exponent;
    }

    /// <inheritdoc cref="IMetricService.TryCanonicalize"/>
    public static bool TryCanonicalize(this IMetricService service, (decimal value, string unit, string? codesystem) quantity, [NotNullWhen(true)] out (decimal value, string unit, string? codesystem)? canonical)
    {
        if(!service.TryCanonicalize((quantity.value.ToString(CultureInfo.InvariantCulture), quantity.unit, quantity.codesystem), out var canonicalTuple))
        {
            canonical = null;
            return false;
        }

        if (!TryParseValue(canonicalTuple.Value.value, out var value))
        {
            canonical = null;
            return false;
        }

        canonical = (value, canonicalTuple.Value.unit, canonicalTuple.Value.codesystem);
        return true;
    }
    
    /// <inheritdoc cref="IMetricService.TryDivide"/>
    public static bool TryDivide(this IMetricService service, (decimal value, string unit, string? codesystem) quantity1, (decimal value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out (decimal value, string unit, string? codesystem)? result)
    {
        if(!service.TryDivide((quantity1.value.ToString(CultureInfo.InvariantCulture), quantity1.unit, quantity1.codesystem), (quantity2.value.ToString(CultureInfo.InvariantCulture), quantity2.unit, quantity2.codesystem), out var resultTuple))
        {
            result = null;
            return false;
        }

        if (!TryParseValue(resultTuple.Value.value, out var value))
        {
            result = null;
            return false;
        }

        result = (value, resultTuple.Value.unit, resultTuple.Value.codesystem);
        return true;
    }
    
    /// <inheritdoc cref="IMetricService.TryTruncatedDivide"/>
    public static bool TryTruncatedDivide(this IMetricService service, (decimal value, string unit, string? codesystem) quantity1, (decimal value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out (decimal value, string unit, string? codesystem)? result)
    {
        if(!service.TryTruncatedDivide((quantity1.value.ToString(CultureInfo.InvariantCulture), quantity1.unit, quantity1.codesystem), (quantity2.value.ToString(CultureInfo.InvariantCulture), quantity2.unit, quantity2.codesystem), out var resultTuple))
        {
            result = null;
            return false;
        }

        if (!TryParseValue(resultTuple.Value.value, out var value))
        {
            result = null;
            return false;
        }

        result = (value, resultTuple.Value.unit, resultTuple.Value.codesystem);
        return true;
    }
    
    /// <inheritdoc cref="IMetricService.TryModulo"/>
    public static bool TryModulo(this IMetricService service, (decimal value, string unit, string? codesystem) quantity1, (decimal value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out (decimal value, string unit, string? codesystem)? result)
    {
        if(!service.TryModulo((quantity1.value.ToString(CultureInfo.InvariantCulture), quantity1.unit, quantity1.codesystem), (quantity2.value.ToString(CultureInfo.InvariantCulture), quantity2.unit, quantity2.codesystem), out var resultTuple))
        {
            result = null;
            return false;
        }

        if (!TryParseValue(resultTuple.Value.value, out var value))
        {
            result = null;
            return false;
        }

        result = (value, resultTuple.Value.unit, resultTuple.Value.codesystem);
        return true;
    }
    
    /// <inheritdoc cref="IMetricService.TryMultiply"/>
    public static bool TryMultiply(this IMetricService service, (decimal value, string unit, string? codesystem) quantity1, (decimal value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out (decimal value, string unit, string? codesystem)? result)
    {
        if(!service.TryMultiply((quantity1.value.ToString(CultureInfo.InvariantCulture), quantity1.unit, quantity1.codesystem), (quantity2.value.ToString(CultureInfo.InvariantCulture), quantity2.unit, quantity2.codesystem), out var resultTuple))
        {
            result = null;
            return false;
        }

        if (!TryParseValue(resultTuple.Value.value, out var value))
        {
            result = null;
            return false;
        }

        result = (value, resultTuple.Value.unit, resultTuple.Value.codesystem);
        return true;
    }
    
    /// <inheritdoc cref="IMetricService.TryCompare"/>
    public static bool TryCompare(this IMetricService service, (decimal value, string unit, string? codesystem) quantity1, (decimal value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out int? result)
    {
        if(!service.TryCompare((quantity1.value.ToString(CultureInfo.InvariantCulture), quantity1.unit, quantity1.codesystem), (quantity2.value.ToString(CultureInfo.InvariantCulture), quantity2.unit, quantity2.codesystem), out var resultInt))
        {
            result = null;
            return false;
        }

        result = resultInt;
        return true;
    }
    
    /// <inheritdoc cref="IMetricService.TryGetHashCode"/>
    public static bool TryGetHashCode(this IMetricService service, (decimal value, string unit, string? codesystem) quantity, [NotNullWhen(true)] out int? hashCode)
        => service.TryGetHashCode((quantity.value.ToString(CultureInfo.InvariantCulture), quantity.unit, quantity.codesystem), out hashCode);
    
    /// <inheritdoc cref="IMetricService.TryConvertTo"/>
    public static bool TryConvertTo(this IMetricService service, (decimal value, string unit, string? codesystem) quantity, string targetUnit, [NotNullWhen(true)] out (decimal value, string unit, string? codesystem)? converted)
    {
        if(!service.TryConvertTo((quantity.value.ToString(CultureInfo.InvariantCulture), quantity.unit, quantity.codesystem), targetUnit, out var convertedTuple))
        {
            converted = null;
            return false;
        }

        if (!TryParseValue(convertedTuple.Value.value, out var value))
        {
            converted = null;
            return false;
        }

        converted = (value, convertedTuple.Value.unit, convertedTuple.Value.codesystem);
        return true;
    }
    
    /// <inheritdoc cref="IMetricService.TrySubtract"/>
    public static bool TrySubtract(this IMetricService service, (decimal value, string unit, string? codesystem) quantity1, (decimal value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out (decimal value, string unit, string? codesystem)? result)
    {
        if(!service.TrySubtract((quantity1.value.ToString(CultureInfo.InvariantCulture), quantity1.unit, quantity1.codesystem), (quantity2.value.ToString(CultureInfo.InvariantCulture), quantity2.unit, quantity2.codesystem), out var resultTuple))
        {
            result = null;
            return false;
        }

        if (!TryParseValue(resultTuple.Value.value, out var value))
        {
            result = null;
            return false;
        }

        result = (value, resultTuple.Value.unit, resultTuple.Value.codesystem);
        return true;
    }
    
    /// <inheritdoc cref="IMetricService.TryAdd"/>
    public static bool TryAdd(this IMetricService service, (decimal value, string unit, string? codesystem) quantity1, (decimal value, string unit, string? codesystem) quantity2, [NotNullWhen(true)] out (decimal value, string unit, string? codesystem)? result)
    {
        if(!service.TryAdd((quantity1.value.ToString(CultureInfo.InvariantCulture), quantity1.unit, quantity1.codesystem), (quantity2.value.ToString(CultureInfo.InvariantCulture), quantity2.unit, quantity2.codesystem), out var resultTuple))
        {
            result = null;
            return false;
        }

        if (!TryParseValue(resultTuple.Value.value, out var value))
        {
            result = null;
            return false;
        }

        result = (value, resultTuple.Value.unit, resultTuple.Value.codesystem);
        return true;
    }
}