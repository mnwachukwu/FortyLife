using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace FortyLife.Data;

/// <summary>Stores a <see cref="DateTimeOffset"/> as UTC: MySQL has no type that keeps an offset.</summary>
internal sealed class UtcDateTimeOffsetConverter : ValueConverter<DateTimeOffset, DateTime>
{
    public UtcDateTimeOffsetConverter()
        : base(
            value => value.UtcDateTime,
            value => new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)))
    {
    }
}

/// <inheritdoc cref="UtcDateTimeOffsetConverter"/>
internal sealed class NullableUtcDateTimeOffsetConverter : ValueConverter<DateTimeOffset?, DateTime?>
{
    public NullableUtcDateTimeOffsetConverter()
        : base(
            value => value == null ? null : value.Value.UtcDateTime,
            value => value == null ? null : new DateTimeOffset(DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)))
    {
    }
}
