namespace Simple.Finance.WebApi.DataConverters;

/// <summary>
/// Nullable counterpart of <see cref="UtcDateTimeConverter"/>
/// </summary>
internal class NullableUtcDateTimeConverter : JsonConverter<DateTime?>
{
    /// <summary>
    /// Reads the incoming date as UTC; a JSON null stays null, meaning the date was never set
    /// </summary>
    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.TokenType == JsonTokenType.Null ? null : UtcDateTimeConverter.toUtc(reader.GetDateTime());

    /// <summary>
    /// Writes the date with an explicit 'Z', or a JSON null when there is no date
    /// </summary>
    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
    {
        if (value is null) writer.WriteNullValue();
        else writer.WriteStringValue(UtcDateTimeConverter.toUtc(value.Value));
    }
}
