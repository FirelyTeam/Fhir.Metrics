using System;
using System.Collections.Generic;
using System.Globalization;

namespace Fhir.Metrics;

public class FhirMetricService : IMetricService
{
    private static readonly Lazy<SystemOfUnits> _system = new(() => UCUM.Load());
    
    public static readonly Lazy<FhirMetricService> Instance = new(() => new FhirMetricService());

    // A conversion rounds in the last digits of a value, so TryCompare takes two values as equal when they agree this far.
    private const int ComparedSignificantDigits = 12;
    
    /// <inheritdoc />
    public bool TryCanonicalize((string value, string unit, string codesystem) quantity, out (string value, string unit, string codesystem)? canonical)
    {
        try
        {
            Quantity q = ToQuantity(quantity);
            q = _system.Value.Conversions.Canonical(q);
            canonical = ToTuple(q);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidCastException)
        {
            canonical = null;
            return false;
        }
    }

    /// <inheritdoc />
    public bool TryDivide((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2,
        out (string value, string unit, string codesystem)? result)
    {
        try
        {
            Quantity q1 = _system.Value.Conversions.Canonical(ToQuantity(quantity1));
            Quantity q2 = _system.Value.Conversions.Canonical(ToQuantity(quantity2));
            Quantity resultQuantity = q1 / q2;
            result = ToTuple(resultQuantity);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidCastException)
        {
            result = null;
            return false;
        }
    }
    
    /// <inheritdoc />

    public bool TryMultiply((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2,
        out (string value, string unit, string codesystem)? result)
    {
        try
        {
            Quantity q1 = _system.Value.Conversions.Canonical(ToQuantity(quantity1));
            Quantity q2 = _system.Value.Conversions.Canonical(ToQuantity(quantity2));
            Quantity resultQuantity = q1 * q2;
            result = ToTuple(resultQuantity);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidCastException)
        {
            result = null;
            return false;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Compares the two values after conversion to the same unit. The error margin of a value takes no part in it:
    /// 1 kg is greater than 999 g. Two values that differ by at most one part in 10^12 are equal, since a conversion
    /// can round: 60 /min is equal to 1 Hz.
    /// </remarks>
    public bool TryCompare((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2, out int? result)
    {
        try
        {
            Quantity q1 = _system.Value.Conversions.Canonical(ToQuantity(quantity1));
            Quantity q2 = _system.Value.Conversions.Canonical(ToQuantity(quantity2));

            if (!Quantity.SameDimension(q1, q2))
            {
                result = null;
                return false;
            }

            result = Exponential.Compare(q1.Value, q2.Value, ComparedSignificantDigits);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidCastException)
        {
            result = null;
            return false;
        }
    }

    // Factors like 1/60 (for /min) have no exact decimal value, which leaves noise in the last of the 28 digits of a
    // conversion: 1 /min would be 59.999999999999999999999999990 /h. The significand has one digit before the decimal point.
    private const int CONVERSION_DECIMALS = 26;

    /// <inheritdoc />
    public bool TryConvertTo((string value, string unit, string codesystem) quantity, string targetUnit, out (string value, string unit, string codesystem)? converted)
    {
        try
        {
            Quantity src = _system.Value.Conversions.Canonical(ToQuantity(quantity));
            Quantity targetBase = _system.Value.Conversions.Canonical(ToQuantity(("1", targetUnit, quantity.codesystem)));

            if (!Quantity.SameDimension(src, targetBase))
            {
                converted = null;
                return false;
            }

            Exponential convertedValue = Exponential.Divide(src.Value, targetBase.Value);
            convertedValue.Significand = Math.Round(convertedValue.Significand, CONVERSION_DECIMALS);
            decimal value = convertedValue.ToDecimal() / 1.0000000000000000000000000000m; // removes trailing zeroes
            converted = (value.ToString(CultureInfo.InvariantCulture), targetUnit, quantity.codesystem);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidCastException)
        {
            converted = null;
            return false;
        }
    }

    /// <inheritdoc />
    public bool TrySubtract((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2,
        out (string value, string unit, string codesystem)? result)
    {
        try
        {
            Quantity q1 = _system.Value.Conversions.Canonical(ToQuantity(quantity1));
            Quantity q2 = _system.Value.Conversions.Canonical(ToQuantity(quantity2));
            Quantity resultQuantity = q1 - q2;
            result = ToTuple(resultQuantity);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidCastException)
        {
            result = null;
            return false;
        }
    }

    /// <inheritdoc />
    public bool TryAdd((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2,
        out (string value, string unit, string codesystem)? result)
    {
        try
        {
            Quantity q1 = _system.Value.Conversions.Canonical(ToQuantity(quantity1));
            Quantity q2 = _system.Value.Conversions.Canonical(ToQuantity(quantity2));
            Quantity resultQuantity = q1 + q2;
            result = ToTuple(resultQuantity);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidCastException)
        {
            result = null;
            return false;
        }
    }
    
    private static Quantity ToQuantity((string value, string unit, string codesystem) quantity)
    {
        Metric metric = quantity.unit != null ? _system.Value.Metric(quantity.unit) : new Metric(new List<Metric.Axis>());
        return new Quantity(new Exponential(quantity.value), metric);
    }
    
    private static (string, string, string) ToTuple(Quantity quantity)
    {
        return (quantity.Value.ToDecimal().ToString(CultureInfo.InvariantCulture), quantity.Metric.ToString(), "http://unitsofmeasure.org");
    }
}