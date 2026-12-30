using System;
using System.Globalization;

namespace Fhir.Metrics;

public class FhirMetricService : IMetricService
{
    private const string UcumSystem = "http://unitsofmeasure.org";

    private static readonly Lazy<SystemOfUnits> _system = new(() => UCUM.Load());
    private static readonly Lazy<UnitArithmetic> _arithmetic = new(() => new UnitArithmetic(_system.Value));
    
    public static readonly Lazy<FhirMetricService> Instance = new(() => new FhirMetricService());

    /// <inheritdoc />
    public bool TryCanonicalize((string value, string unit, string codesystem) quantity, out (string value, string unit, string codesystem)? canonical)
    {
        try
        {
            Quantity q = new(new Exponential(quantity.value), _arithmetic.Value.ReadUnit(quantity.unit));
            q = _system.Value.Conversions.Canonical(q);
            canonical = ToTuple(q.Value.ToDecimal(), q.Metric.ToString());
            return true;
        }
        catch (Exception ex) when (IsFailure(ex))
        {
            canonical = null;
            return false;
        }
    }

    /// <inheritdoc />
    public bool IsValidUnit(string unit)
    {
        try
        {
            return unit != null && _arithmetic.Value.ReadUnit(unit) != null;
        }
        catch (Exception ex) when (IsFailure(ex))
        {
            return false;
        }
    }

    /// <inheritdoc />
    public bool AreCommensurable(string unit1, string unit2)
    {
        try
        {
            UnitArithmetic arithmetic = _arithmetic.Value;
            return arithmetic.ScaleOf(arithmetic.ReadUnit(unit1)).IsCommensurableWith(arithmetic.ScaleOf(arithmetic.ReadUnit(unit2)));
        }
        catch (Exception ex) when (IsFailure(ex))
        {
            return false;
        }
    }

    /// <inheritdoc />
    public bool TryDivide((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2,
        out (string value, string unit, string codesystem)? result) =>
        TryCalculate(quantity1, quantity2, _arithmetic.Value.Divide, out result);

    /// <inheritdoc />
    public bool TryTruncatedDivide((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2,
        out (string value, string unit, string codesystem)? result) =>
        TryCalculate(quantity1, quantity2, _arithmetic.Value.TruncatedDivide, out result);

    /// <inheritdoc />
    public bool TryModulo((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2,
        out (string value, string unit, string codesystem)? result) =>
        TryCalculate(quantity1, quantity2, _arithmetic.Value.Modulo, out result);

    /// <inheritdoc />
    public bool TryMultiply((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2,
        out (string value, string unit, string codesystem)? result) =>
        TryCalculate(quantity1, quantity2, _arithmetic.Value.Multiply, out result);

    /// <inheritdoc />
    public bool TryCompare((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2, out int? result)
    {
        try
        {
            result = _arithmetic.Value.Compare(Read(quantity1), Read(quantity2));
            return true;
        }
        catch (Exception ex) when (IsFailure(ex))
        {
            result = null;
            return false;
        }
    }

    /// <inheritdoc />
    public bool TryGetHashCode((string value, string unit, string codesystem) quantity, out int? hashCode)
    {
        try
        {
            hashCode = _arithmetic.Value.GetHashCode(Read(quantity));
            return true;
        }
        catch (Exception ex) when (IsFailure(ex))
        {
            hashCode = null;
            return false;
        }
    }

    /// <inheritdoc />
    public bool TryConvertTo((string value, string unit, string codesystem) quantity, string targetUnit, out (string value, string unit, string codesystem)? converted)
    {
        try
        {
            decimal value = _arithmetic.Value.Convert(Read(quantity), targetUnit);
            converted = (value.ToString(CultureInfo.InvariantCulture), targetUnit, quantity.codesystem);
            return true;
        }
        catch (Exception ex) when (IsFailure(ex))
        {
            converted = null;
            return false;
        }
    }

    /// <inheritdoc />
    public bool TrySubtract((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2,
        out (string value, string unit, string codesystem)? result) =>
        TryCalculate(quantity1, quantity2, _arithmetic.Value.Subtract, out result);

    /// <inheritdoc />
    public bool TryAdd((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2,
        out (string value, string unit, string codesystem)? result) =>
        TryCalculate(quantity1, quantity2, _arithmetic.Value.Add, out result);

    private static bool TryCalculate((string value, string unit, string codesystem) quantity1, (string value, string unit, string codesystem) quantity2,
        Func<Operand, Operand, (decimal value, string unit)> calculate, out (string value, string unit, string codesystem)? result)
    {
        try
        {
            (decimal value, string unit) = calculate(Read(quantity1), Read(quantity2));
            result = ToTuple(value, unit);
            return true;
        }
        catch (Exception ex) when (IsFailure(ex))
        {
            result = null;
            return false;
        }
    }

    // What a value or a unit that is not valid, units that are not commensurable, a divisor of zero and a result out of range throw
    private static bool IsFailure(Exception ex) =>
        ex is ArgumentException or InvalidCastException or FormatException or ArithmeticException;

    private static Operand Read((string value, string unit, string codesystem) quantity) =>
        _arithmetic.Value.Read(quantity.value, quantity.unit);

    private static (string, string, string) ToTuple(decimal value, string unit) =>
        (value.ToString(CultureInfo.InvariantCulture), unit, UcumSystem);
}
