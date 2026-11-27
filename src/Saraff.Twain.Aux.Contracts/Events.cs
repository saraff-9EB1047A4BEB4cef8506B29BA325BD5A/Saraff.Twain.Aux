namespace Saraff.Twain.Aux.Contracts;

public sealed class TwainStateDto
{
    public int Flags { get; set; }
}

public sealed class AcquireCompletedDto
{
    public int ImageCount { get; set; }
}

public sealed class AcquireErrorDto
{
    public TwainErrorDto Error { get; set; } = new TwainErrorDto();
}

public sealed class TwainErrorDto
{
    public string Type { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public int? TwRC { get; set; }

    public int? TwCC { get; set; }
}

public sealed class DeviceEventDto
{
    public int Event { get; set; }

    public string? DeviceName { get; set; }

    public long? BatteryMinutes { get; set; }

    public int? BatteryPercentAge { get; set; }

    public int? PowerSupply { get; set; }

    public long? XResolution { get; set; }

    public long? YResolution { get; set; }

    public int? FlashUsed2 { get; set; }

    public int? AutomaticCapture { get; set; }

    public int? TimeBeforeFirstCapture { get; set; }

    public int? TimeBetweenCaptures { get; set; }
}

public sealed class LogDto
{
    public LogLevel Level { get; set; }

    public string Message { get; set; } = string.Empty;

    public string? Category { get; set; }
}
