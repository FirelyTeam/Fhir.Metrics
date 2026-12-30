Fhir.Metrics
============
Unified Code for Units of Measure (UCUM) implementation for FHIR.

UcumReader now reads UCM essence xml set. And parses basic conversions and more Complex conversions 
Example:
```  
Quantity q = system.Convert("4.3[psi]'");
```
will result in
```
{[2,25 ± 0,005649]E2 g.m-1.s-2} (approximated)
```

The library targets .NET 10.

MetricService
-------------
`IMetricService`, implemented by `FhirMetricService.Instance`, takes quantities as a value, a unit and a code system:
```
FhirMetricService.Instance.Value.TryDivide(("90", "mg/dL", ucum), ("5", "mmol/L", ucum), out var result); // 180 'mg/mmol'
```
| Operation | Result |
|---|---|
| `TryMultiply`, `TryDivide` | In the units of the operands, by the rules of HL7 FHIR-60557: `100 'mL/h' * 30 'min'` = `50 'mL'`, `350 'mg' / 70 'kg'` = `5 'mg/kg'` |
| `TryTruncatedDivide` | The quotient truncated toward zero, with the unit `'1'` when the units are commensurable: `250 'cm' div 1 'm'` = `2 '1'` |
| `TryModulo`, `TryAdd`, `TrySubtract` | In the smaller of the two units: `1 'm' + 1 'cm'` = `101 'cm'` |
| `TryConvertTo` | In the unit that is asked for |
| `TryCompare`, `TryGetHashCode` | By the exact value, in whatever units: `1 'a'` equals `12 'mo'` |
| `TryCanonicalize` | In base units without a prefix. An arbitrary unit stays: `1 '[IU]/L'` is `1000 '[iU].m-3'` |
| `IsValidUnit`, `AreCommensurable` | Whether a unit is valid UCUM, and whether two units have the same dimension |

An operation returns false for a unit that is not valid, for units that are not commensurable where they must be, for a divisor of zero and for a result
that a decimal cannot hold. An arbitrary unit such as `[IU]` is only commensurable with itself, and so is a unit on a scale with an offset
or a function, such as `Cel` or `[pH]`. An annotation such as `{cells}` never changes a dimension, and stays on its unit in a product or a quotient.

Classes:
- Exponential (Normalized Scientific Notation number, with error propagation)
- Unit (measurable dimensions like gram, meter, Kelvin, pound force, etc.)
- Prefix (kilo, mega, mili, micro etc.)
- Metric (A composite set of (prefixed) units like m/s, kg.m/s2)
- Quantity (a measurement: Exponential + Metric)
- UcumReader (reader of the XML essence of UCUM)
 

TODO:
- UcumReader doesn't implement special cases (like fahrenheid/celcius conversion formulas)
