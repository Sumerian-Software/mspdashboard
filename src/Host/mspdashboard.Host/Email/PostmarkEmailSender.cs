using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using mspdashboard.Identity.Contracts;

namespace mspdashboard.Host.Email;

public sealed class PostmarkEmailSender : IEmailSender {
    public const string HttpClientName = "Postmark";

    private static readonly JsonSerializerOptions JsonOptions = new() {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<PostmarkOptions> _options;
    private readonly ILogger<PostmarkEmailSender> _logger;

    public PostmarkEmailSender(
        IHttpClientFactory httpClientFactory,
        IOptions<PostmarkOptions> options,
        ILogger<PostmarkEmailSender> logger) {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _logger = logger;
    }

    public bool CanSend => true;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default) {
        var options = _options.Value;
        var fromEmail = options.FromEmail?.Trim();
        if (string.IsNullOrWhiteSpace(fromEmail)) {
            throw new InvalidOperationException("Postmark:FromEmail is required when Postmark is configured.");
        }

        var from = string.IsNullOrWhiteSpace(options.FromName)
            ? fromEmail
            : $"{options.FromName.Trim()} <{fromEmail}>";

        var payload = new PostmarkSendRequest(
            from,
            message.To,
            message.Subject,
            message.TextBody,
            message.HtmlBody,
            string.IsNullOrWhiteSpace(options.MessageStream) ? "outbound" : options.MessageStream.Trim());

        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/email") {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        request.Headers.TryAddWithoutValidation("X-Postmark-Server-Token", options.ServerToken);

        using var response = await client.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode) {
            _logger.LogInformation("Sent email to {To} with subject {Subject} through Postmark.", message.To, message.Subject);
            return;
        }

        var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
        _logger.LogError(
            "Postmark rejected email to {To} with status {StatusCode}: {Error}",
            message.To,
            (int)response.StatusCode,
            Truncate(errorBody));
        throw new InvalidOperationException("Postmark rejected the email.");
    }

    private static string Truncate(string value) {
        if (string.IsNullOrEmpty(value)) {
            return string.Empty;
        }

        return value.Length <= 500 ? value : value[..500];
    }

    private sealed record PostmarkSendRequest(
        string From,
        string To,
        string Subject,
        string TextBody,
        string? HtmlBody,
        string MessageStream);
}
