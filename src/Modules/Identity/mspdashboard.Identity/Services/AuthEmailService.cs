using System.Net;
using Microsoft.Extensions.Logging;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Entities;

namespace mspdashboard.Identity.Services;

public sealed class AuthEmailService : IAuthEmailService {
    private readonly IEmailSender _email;
    private readonly IPublicAppUrl _publicAppUrl;
    private readonly ITenantLookup _tenants;
    private readonly ILogger<AuthEmailService> _logger;

    public AuthEmailService(
        IEmailSender email,
        IPublicAppUrl publicAppUrl,
        ITenantLookup tenants,
        ILogger<AuthEmailService> logger) {
        _email = email;
        _publicAppUrl = publicAppUrl;
        _tenants = tenants;
        _logger = logger;
    }

    public async Task SendInviteAsync(ApplicationUser user, CancellationToken cancellationToken) {
        var email = user.Email?.Trim();
        if (string.IsNullOrWhiteSpace(email)) {
            return;
        }

        var tenant = await _tenants.FindActiveByIdAsync(user.TenantId, cancellationToken);
        var company = tenant?.CompanyName ?? "your organization";
        var loginUrl = $"{_publicAppUrl.GetBaseUrl()}/login";
        var name = DisplayName(user);

        var text =
            $"Hello{(string.IsNullOrWhiteSpace(name) ? "" : $" {name}")},{Environment.NewLine}{Environment.NewLine}" +
            $"You have been added to {company} on MSP Dashboard.{Environment.NewLine}{Environment.NewLine}" +
            $"Sign in at {loginUrl} with {email}.{Environment.NewLine}" +
            "Your administrator set your password. If you need to change it, use Forgot password on the sign-in page." +
            $"{Environment.NewLine}{Environment.NewLine}" +
            "If you were not expecting this message, contact your administrator.";

        var html =
            $"<p>Hello{(string.IsNullOrWhiteSpace(name) ? "" : $" {WebUtility.HtmlEncode(name)}")},</p>" +
            $"<p>You have been added to {WebUtility.HtmlEncode(company)} on MSP Dashboard.</p>" +
            $"<p>Sign in at <a href=\"{WebUtility.HtmlEncode(loginUrl)}\">{WebUtility.HtmlEncode(loginUrl)}</a> with {WebUtility.HtmlEncode(email)}.</p>" +
            "<p>Your administrator set your password. If you need to change it, use Forgot password on the sign-in page.</p>" +
            "<p>If you were not expecting this message, contact your administrator.</p>";

        await SendSafeAsync(
            new EmailMessage(email, $"You've been added to {company}", text, html),
            cancellationToken);
    }

    public async Task SendPasswordResetAsync(
        ApplicationUser user,
        string resetCode,
        string resetPageUrl,
        CancellationToken cancellationToken) {
        var email = user.Email?.Trim();
        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(resetCode) ||
            string.IsNullOrWhiteSpace(resetPageUrl)) {
            return;
        }

        var tenant = await _tenants.FindActiveByIdAsync(user.TenantId, cancellationToken);
        var company = tenant?.CompanyName ?? "MSP Dashboard";

        var text =
            $"Reset your password for {company}.{Environment.NewLine}{Environment.NewLine}" +
            $"Reset code: {resetCode}{Environment.NewLine}{Environment.NewLine}" +
            $"Enter that code at {resetPageUrl} with this email address and a new password.{Environment.NewLine}{Environment.NewLine}" +
            "This code expires in one hour. If you did not ask for a reset, ignore this email.";

        var html =
            $"<p>Reset your password for {WebUtility.HtmlEncode(company)}.</p>" +
            $"<p>Reset code: <strong>{WebUtility.HtmlEncode(resetCode)}</strong></p>" +
            $"<p>Enter that code at <a href=\"{WebUtility.HtmlEncode(resetPageUrl)}\">{WebUtility.HtmlEncode(resetPageUrl)}</a> with this email address and a new password.</p>" +
            "<p>This code expires in one hour. If you did not ask for a reset, ignore this email.</p>";

        await SendSafeAsync(
            new EmailMessage(email, "Reset your MSP Dashboard password", text, html),
            cancellationToken);
    }

    private async Task SendSafeAsync(EmailMessage message, CancellationToken cancellationToken) {
        try {
            await _email.SendAsync(message, cancellationToken);
        } catch (Exception ex) {
            _logger.LogError(ex, "Failed to send email to {To} with subject {Subject}.", message.To, message.Subject);
        }
    }

    private static string? DisplayName(ApplicationUser user) {
        var name = $"{user.FirstName} {user.LastName}".Trim();
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }
}
