using EventFlow.Domain.Common;

namespace EventFlow.Domain.ValueObjects;

public sealed class WebhookUrl : ValueObject
{
    public string Value { get; }

    private WebhookUrl(string value)
    {
        Value = value;
    }

    public static WebhookUrl Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Webhook URL cannot be empty.");

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            throw new ArgumentException("Invalid webhook URL.");

        if (uri.Scheme != Uri.UriSchemeHttp &&
            uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException(
                "Only HTTP and HTTPS URLs are supported.");
        }

        if (string.IsNullOrWhiteSpace(uri.Host))
            throw new ArgumentException("Webhook URL must contain a host.");

        return new WebhookUrl(uri.ToString());
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}