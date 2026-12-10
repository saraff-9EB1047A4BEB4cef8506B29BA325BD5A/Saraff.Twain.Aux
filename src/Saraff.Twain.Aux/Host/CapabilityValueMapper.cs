using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using Saraff.Twain;
using Saraff.Twain.Aux.Contracts;
using TwEnumeration = Saraff.Twain.Twain32.Enumeration;
using TwRange = Saraff.Twain.Twain32.Range;

namespace Saraff.Twain.Aux.Host;

internal static class CapabilityValueMapper
{
    public static TwCap ParseName(string name)
    {
        if (!Enum.TryParse<TwCap>(name, ignoreCase: true, out var capability))
        {
            throw new ArgumentException("Unknown TWAIN capability '" + name + "'.", nameof(name));
        }

        return capability;
    }

    public static Type? GetExpectedType(TwainCapabilities capabilities, string name)
    {
        var property = typeof(TwainCapabilities).GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        var propertyType = property?.PropertyType;
        if (propertyType is null || !propertyType.IsGenericType)
        {
            return null;
        }

        var definition = propertyType.GetGenericTypeDefinition();
        if (definition != typeof(ICapability<>) && definition != typeof(ICapability2<>))
        {
            return null;
        }

        return propertyType.GetGenericArguments()[0];
    }

    public static CapabilityValue ToDto(object? value)
    {
        if (value is null)
        {
            return new CapabilityValue { Kind = CapabilityValueKind.Null };
        }

        if (value is bool boolean)
        {
            return new CapabilityValue { Kind = CapabilityValueKind.Bool, BoolValue = boolean };
        }

        if (value is string text)
        {
            return new CapabilityValue { Kind = CapabilityValueKind.String, StringValue = text };
        }

        if (value is Enum enumValue)
        {
            return new CapabilityValue
            {
                Kind = CapabilityValueKind.Enum,
                IntValue = Convert.ToInt64(enumValue, CultureInfo.InvariantCulture),
                StringValue = enumValue.ToString()
            };
        }

        if (value is TwRange range)
        {
            return new CapabilityValue
            {
                Kind = CapabilityValueKind.Range,
                Range = new RangeDto
                {
                    Minimum = ToDouble(range.MinValue),
                    Maximum = ToDouble(range.MaxValue),
                    Step = ToDouble(range.StepSize),
                    Current = ToDouble(range.CurrentValue),
                    Default = ToDouble(range.DefaultValue)
                }
            };
        }

        if (value is TwEnumeration enumeration)
        {
            var values = new long[enumeration.Count];
            for (var index = 0; index < enumeration.Count; index++)
            {
                values[index] = ToLong(enumeration[index]);
            }

            return new CapabilityValue { Kind = CapabilityValueKind.Array, ArrayValues = values };
        }

        if (value is RectangleF rectangle)
        {
            return new CapabilityValue
            {
                Kind = CapabilityValueKind.Rectangle,
                Rectangle = new RectDto { X = rectangle.X, Y = rectangle.Y, Width = rectangle.Width, Height = rectangle.Height }
            };
        }

        if (value is Array array)
        {
            return new CapabilityValue { Kind = CapabilityValueKind.Array, ArrayValues = ToLongArray(array) };
        }

        if (value is float single)
        {
            return new CapabilityValue { Kind = CapabilityValueKind.Float, FloatValue = single };
        }

        if (value is double @double)
        {
            return new CapabilityValue { Kind = CapabilityValueKind.Float, FloatValue = @double };
        }

        if (value is decimal @decimal)
        {
            return new CapabilityValue { Kind = CapabilityValueKind.Float, FloatValue = (double)@decimal };
        }

        if (value is byte || value is sbyte || value is short || value is ushort || value is int || value is uint || value is long || value is ulong)
        {
            return new CapabilityValue { Kind = CapabilityValueKind.Int, IntValue = Convert.ToInt64(value, CultureInfo.InvariantCulture) };
        }

        return new CapabilityValue { Kind = CapabilityValueKind.String, StringValue = Convert.ToString(value, CultureInfo.InvariantCulture) };
    }

    public static object? FromDto(CapabilityValue value, Type? expectedType)
    {
        if (value.Kind == CapabilityValueKind.Null)
        {
            return null;
        }

        if (value.Kind == CapabilityValueKind.Range && value.Range is not null)
        {
            var elementType = expectedType is not null && expectedType.IsValueType && !expectedType.IsEnum ? expectedType : typeof(float);
            return TwRange.CreateRange(
                ConvertValue(value.Range.Minimum, elementType),
                ConvertValue(value.Range.Maximum, elementType),
                ConvertValue(value.Range.Step, elementType),
                ConvertValue(value.Range.Default, elementType),
                ConvertValue(value.Range.Current, elementType));
        }

        if (value.Kind == CapabilityValueKind.Rectangle && value.Rectangle is not null)
        {
            return new RectangleF(value.Rectangle.X, value.Rectangle.Y, value.Rectangle.Width, value.Rectangle.Height);
        }

        if (value.Kind == CapabilityValueKind.Array || value.ArrayValues is not null || value.FloatArrayValues is not null)
        {
            var elementType = expectedType is not null && expectedType.IsArray
                ? expectedType.GetElementType()!
                : typeof(object);
            var values = value.ArrayValues ?? Array.Empty<long>();
            var result = Array.CreateInstance(elementType, values.Length);
            for (var index = 0; index < values.Length; index++)
            {
                result.SetValue(ConvertValue(values[index], elementType), index);
            }

            return result;
        }

        if (expectedType is not null && expectedType.IsEnum)
        {
            return value.StringValue is not null
                ? Enum.Parse(expectedType, value.StringValue, ignoreCase: true)
                : Enum.ToObject(expectedType, value.IntValue ?? 0);
        }

        if (value.Kind == CapabilityValueKind.Bool)
        {
            return value.BoolValue ?? false;
        }

        if (value.Kind == CapabilityValueKind.String)
        {
            return value.StringValue;
        }

        if (value.Kind == CapabilityValueKind.Float)
        {
            return expectedType is not null
                ? ConvertValue(value.FloatValue ?? 0, expectedType)
                : value.FloatValue ?? 0;
        }

        return expectedType is not null
            ? ConvertValue(value.IntValue ?? 0, expectedType)
            : (int)(value.IntValue ?? 0);
    }

    private static object ConvertValue(object value, Type targetType)
    {
        if (targetType == typeof(object) || targetType == typeof(string))
        {
            return value;
        }

        if (targetType.IsEnum)
        {
            return Enum.ToObject(targetType, Convert.ToInt64(value, CultureInfo.InvariantCulture));
        }

        if (targetType == typeof(bool))
        {
            return Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        }

        return Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
    }

    private static long[] ToLongArray(Array array)
    {
        var result = new long[array.Length];
        for (var index = 0; index < array.Length; index++)
        {
            result[index] = ToLong(array.GetValue(index));
        }

        return result;
    }

    private static long ToLong(object? value)
    {
        if (value is null)
        {
            return 0;
        }

        if (value is Enum enumValue)
        {
            return Convert.ToInt64(enumValue, CultureInfo.InvariantCulture);
        }

        return Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    private static double ToDouble(object? value)
    {
        if (value is null)
        {
            return 0;
        }

        if (value is Enum enumValue)
        {
            return Convert.ToDouble(enumValue, CultureInfo.InvariantCulture);
        }

        return Convert.ToDouble(value, CultureInfo.InvariantCulture);
    }
}
