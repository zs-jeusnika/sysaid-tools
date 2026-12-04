using System.Text.Json;

namespace SysAid.Mcp.Application.Common.Validation;

public enum FieldType
{
    Integer,
    Number,
    Text,
    Boolean,
    DateTime,
    Object,
}

/// <summary>
/// The shape SysAid accepts for one write field, per the API reference.
/// </summary>
public sealed record FieldSpec(FieldType Type, bool Nullable = false, int? MaxLength = null, IReadOnlyList<string>? Values = null)
{
    public static FieldSpec Integer(bool nullable = false) => new(FieldType.Integer, nullable);

    public static FieldSpec Number(bool nullable = false) => new(FieldType.Number, nullable);

    public static FieldSpec Text(bool nullable = false, int? maxLength = null) => new(FieldType.Text, nullable, maxLength);

    public static FieldSpec OneOf(params string[] values) => new(FieldType.Text, Values: values);

    public static FieldSpec Boolean() => new(FieldType.Boolean);

    public static FieldSpec DateTime(bool nullable = false) => new(FieldType.DateTime, nullable);

    public static FieldSpec Object() => new(FieldType.Object);

    /// <summary>
    /// Returns why <paramref name="value"/> does not fit, or null when it does.
    /// </summary>
    public string? Check(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Null)
        {
            return Nullable ? null : "cannot be null";
        }

        return Type switch
        {
            FieldType.Integer => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _) ? null : "must be an integer id or value",
            FieldType.Number => value.ValueKind == JsonValueKind.Number ? null : "must be a number",
            FieldType.Boolean => value.ValueKind is JsonValueKind.True or JsonValueKind.False ? null : "must be true or false",
            FieldType.DateTime => value.ValueKind == JsonValueKind.String && value.TryGetDateTimeOffset(out _) ? null : "must be an ISO 8601 date-time",
            FieldType.Object => value.ValueKind == JsonValueKind.Object ? null : "must be an object",
            _ => CheckText(value),
        };
    }

    private string? CheckText(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            return "must be text";
        }

        string text = value.GetString()!;
        if (Values is not null && !Values.Contains(text, StringComparer.Ordinal))
        {
            return $"must be one of: {string.Join(", ", Values)}";
        }

        return text.Length > MaxLength ? $"must be at most {MaxLength} characters" : null;
    }
}
