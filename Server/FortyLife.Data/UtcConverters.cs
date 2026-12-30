using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace FortyLife.Data;

/// <summary>
/// Stores a <see cref="DateTimeOffset"/> as UTC, because MySQL has no type that keeps an offset.
/// </summary>
/// <remarks>
/// The offset is converted away deliberately rather than lost silently. Everything is written as UTC
/// and read back as UTC with the kind set, so nothing downstream has to guess. The old schema stored
/// <c>DateTime.Now</c> with no offset recorded anywhere, which left every date ambiguous.
/// </remarks>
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
