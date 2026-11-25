using System.Text.Json;
using System.Text.Json.Serialization;

namespace RoofingCRM.Infrastructure.Json;

/// <summary>
/// Every time in the database is UTC, but SqlClient returns DATETIME2 as
/// DateTimeKind.Unspecified, which System.Text.Json writes without a "Z".
/// Browsers then read it as local time. This writes the Z.
/// </summary>
public sealed class UtcDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetDateTime().ToUniversalTime();

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
            : value.ToUniversalTime());
}
