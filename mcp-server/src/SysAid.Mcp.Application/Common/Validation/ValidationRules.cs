using System.Text.Json;
using FluentValidation;

namespace SysAid.Mcp.Application.Common.Validation;

/// <summary>
/// Rules shared by several request validators.
/// </summary>
public static class ValidationRules
{
    public static IRuleBuilderOptions<T, int> ValidLimit<T>(this IRuleBuilder<T, int> rule, int maxLimit)
        => rule.InclusiveBetween(1, maxLimit).WithMessage($"'limit' must be between 1 and {maxLimit}.");

    public static IRuleBuilderOptions<T, int> ValidOffset<T>(this IRuleBuilder<T, int> rule)
        => rule.GreaterThanOrEqualTo(0).WithMessage("'offset' must be zero or greater.");

    public static IRuleBuilderOptions<T, long> ValidId<T>(this IRuleBuilder<T, long> rule)
        => rule.GreaterThan(0).WithMessage("'id' must be a positive number.");

    public static IRuleBuilderOptions<T, int> ValidVersion<T>(this IRuleBuilder<T, int> rule)
        => rule.GreaterThan(0).WithMessage("'version' must be the positive version from the last read of the entity.");

    /// <summary>
    /// Every value must be one of <paramref name="allowed"/> .
    /// </summary>
    public static IRuleBuilderOptions<T, IReadOnlyList<string>?> AllIn<T>(
        this IRuleBuilder<T, IReadOnlyList<string>?> rule,
        string name,
        params string[] allowed)
        => rule.Must(values => values is null || values.All(value => allowed.Contains(value, StringComparer.Ordinal)))
            .WithMessage($"'{name}' accepts only: {string.Join(", ", allowed)}.");

    /// <summary>
    /// The value, when sent, must be one of <paramref name="allowed"/> .
    /// </summary>
    public static IRuleBuilderOptions<T, string?> OneOf<T>(this IRuleBuilder<T, string?> rule, string name, params string[] allowed)
        => rule.Must(value => value is null || allowed.Contains(value, StringComparer.Ordinal))
            .WithMessage($"'{name}' must be one of: {string.Join(", ", allowed)}.");

    /// <summary>
    /// Only fields from <paramref name="allowed"/> may be sent, each with a value of its <see cref="FieldSpec"/>.
    /// </summary>
    public static IRuleBuilderOptionsConditions<T, IReadOnlyDictionary<string, JsonElement>> MatchFields<T>(
        this IRuleBuilder<T, IReadOnlyDictionary<string, JsonElement>> rule,
        string name,
        IReadOnlyDictionary<string, FieldSpec> allowed)
        => rule.Custom((fields, context) =>
        {
            foreach ((string field, JsonElement value) in fields)
            {
                if (!allowed.TryGetValue(field, out FieldSpec? spec))
                {
                    context.AddFailure(name, $"'{name}.{field}' is not a field this server sends. Allowed: {string.Join(", ", allowed.Keys)}.");
                }
                else if (spec.Check(value) is { } problem)
                {
                    context.AddFailure(name, $"'{name}.{field}' {problem}.");
                }
            }
        });

    /// <summary>
    /// The field must be present as a non-empty JSON string.
    /// </summary>
    public static IRuleBuilderOptions<T, IReadOnlyDictionary<string, JsonElement>> RequiresText<T>(
        this IRuleBuilder<T, IReadOnlyDictionary<string, JsonElement>> rule,
        string name,
        string field)
        => rule.Must(fields => fields.TryGetValue(field, out JsonElement value)
                && value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(value.GetString()))
            .WithMessage($"'{name}.{field}' is required.");
}
