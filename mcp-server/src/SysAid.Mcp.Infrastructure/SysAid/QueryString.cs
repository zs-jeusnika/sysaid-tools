using System.Globalization;
using System.Text;

namespace SysAid.Mcp.Infrastructure.SysAid;

/// <summary>
/// Builds a URL query string; parameters without a value are skipped and lists are sent comma-separated.
/// </summary>
public sealed class QueryString
{
    private readonly List<KeyValuePair<string, string>> _parameters = [];

    public QueryString Add(string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            _parameters.Add(new(name, value));
        }

        return this;
    }

    public QueryString Add(string name, int? value) => Add(name, value?.ToString(CultureInfo.InvariantCulture));

    public QueryString Add(string name, bool? value) => Add(name, value is null ? null : value.Value ? "true" : "false");

    public QueryString Add(string name, IEnumerable<string>? values)
        => Add(name, values is null ? null : string.Join(',', values));

    public string AppendTo(string path)
    {
        if (_parameters.Count == 0)
        {
            return path;
        }

        var builder = new StringBuilder(path).Append('?');
        builder.AppendJoin('&', _parameters.Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value)}"));
        return builder.ToString();
    }
}
