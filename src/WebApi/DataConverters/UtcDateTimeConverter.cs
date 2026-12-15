namespace Simple.Finance.WebApi.DataConverters;

/// <summary>
/// Every date in this service is UTC, but SQLite gives them back as
/// <see cref="DateTimeKind.Unspecified"/>. This forces the wire format to be
/// explicit UTC ('Z'), so clients never read a UTC value as local time
/// </summary>
internal class UtcDateTimeConverter : JsonConverter<DateTime>
{
    /// <summary>
    /// Reads the incoming date as UTC, whatever offset notation the client used
    /// </summary>
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => toUtc(reader.GetDateTime());

    /// <summary>
    /// Writes the date with an explicit 'Z', so no client can read it as local time
    /// </summary>
    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        => writer.WriteStringValue(toUtc(value));

    /// <summary>
    /// Normalizes a date to UTC: a local one is converted, and an Unspecified one — which is how
    /// SQLite hands dates back — is taken as already being UTC
    /// </summary>
    internal static DateTime toUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };
}
