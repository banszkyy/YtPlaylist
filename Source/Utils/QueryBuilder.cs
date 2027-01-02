using System.Collections;
using System.Text;
using System.Web;

namespace YtPlaylist;

sealed class QueryBuilder : IEnumerable<KeyValuePair<string, string>>
{
    readonly OrderedDictionary<string, string> parameters = [];

    public QueryBuilder Add<T>(string key, T? value)
    {
        parameters.Add(key, value?.ToString() ?? string.Empty);
        return this;
    }

    public QueryBuilder AddIf<T>(string key, T? value)
    {
        string? v = value?.ToString();
        if (v is not null) parameters.Add(key, v);
        return this;
    }

    public QueryBuilder AddIf<T>(string key, T? value, bool condition)
    {
        if (condition) parameters.Add(key, value?.ToString() ?? string.Empty);
        return this;
    }

    public IEnumerator<KeyValuePair<string, string>> GetEnumerator() => parameters.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => parameters.GetEnumerator();

    public override string ToString()
    {
        StringBuilder res = new();

        bool separator = false;
        foreach ((string key, string value) in parameters)
        {
            if (separator) res.Append('&');
            res.Append(HttpUtility.UrlEncode(key));
            res.Append('=');
            res.Append(HttpUtility.UrlEncode(value.ToString()));
            separator = true;
        }

        return res.ToString();
    }
}