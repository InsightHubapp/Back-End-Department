using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace InsightHub.Application.ViewModels;

/// <summary>
/// Reads "yyyy-MM-dd". Older versions of the mobile app send local midnight converted to UTC instead, which can fall
/// on the day before, so a value with a time goes to the nearest midnight.
/// </summary>
public class BirthDateJsonConverter : JsonConverter<DateOnly>
{
    private const string Format = "yyyy-MM-dd";

    public override DateOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;

        if (DateOnly.TryParseExact(text, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;

        if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)
            && time.Year < DateTime.MaxValue.Year)
            return DateOnly.FromDateTime(time.DateTime.AddHours(12));

        throw new JsonException($"The date must look like {Format}.");
    }

    public override void Write(Utf8JsonWriter writer, DateOnly value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString(Format, CultureInfo.InvariantCulture));
}

public class BirthDateRangeAttribute : ValidationAttribute
{
    public BirthDateRangeAttribute() : base("The birth date is not valid.") { }

    // One day of tolerance, because it may already be tomorrow where the user is.
    public override bool IsValid(object? value) =>
        value is not DateOnly date
        || (date.Year >= 1900 && date <= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)));
}
