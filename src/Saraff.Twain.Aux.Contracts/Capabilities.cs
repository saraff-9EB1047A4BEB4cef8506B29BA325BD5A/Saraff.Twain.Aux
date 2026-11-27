namespace Saraff.Twain.Aux.Contracts;

public sealed class CapabilityRequest
{
    public string Name { get; set; } = string.Empty;

    public CapabilityOperation Operation { get; set; }
}

public sealed class SetCapabilityRequest
{
    public string Name { get; set; } = string.Empty;

    public CapabilityOperation Operation { get; set; } = CapabilityOperation.Set;

    public CapabilityValue Value { get; set; } = new CapabilityValue();
}

public sealed class CapabilityValue
{
    public CapabilityValueKind Kind { get; set; }

    public bool? BoolValue { get; set; }

    public long? IntValue { get; set; }

    public double? FloatValue { get; set; }

    public string? StringValue { get; set; }

    public long[]? ArrayValues { get; set; }

    public double[]? FloatArrayValues { get; set; }

    public RangeDto? Range { get; set; }

    public RectDto? Rectangle { get; set; }
}

public sealed class RangeDto
{
    public double Minimum { get; set; }

    public double Maximum { get; set; }

    public double Step { get; set; }

    public double Current { get; set; }

    public double Default { get; set; }
}

public sealed class RectDto
{
    public float X { get; set; }

    public float Y { get; set; }

    public float Width { get; set; }

    public float Height { get; set; }
}

public sealed class ColorPaletteDto
{
    public int[] Entries { get; set; } = System.Array.Empty<int>();
}

public sealed class SetPaletteRequest
{
    public ColorPaletteDto Palette { get; set; } = new ColorPaletteDto();
}
