using mspdashboard.Identity.Contracts;

namespace mspdashboard.Host.Email;

public static class EmailServiceCollectionExtensions {
    public static WebApplicationBuilder AddDashboardEmail(this WebApplicationBuilder builder) {
        builder.Services.Configure<PostmarkOptions>(options => {
            builder.Configuration.GetSection(PostmarkOptions.SectionName).Bind(options);
            options.ServerToken = FirstNonEmpty(
                options.ServerToken,
                builder.Configuration["POSTMARK_SERVER_TOKEN"]);
            options.FromEmail = FirstNonEmpty(
                options.FromEmail,
                builder.Configuration["Postmark:From"],
                builder.Configuration["POSTMARK_FROM_EMAIL"],
                builder.Configuration["POSTMARK_FROM"]);
            options.FromName = FirstNonEmpty(
                options.FromName,
                builder.Configuration["POSTMARK_FROM_NAME"],
                "MSP Dashboard");
            if (string.IsNullOrWhiteSpace(options.MessageStream)) {
                options.MessageStream = FirstNonEmpty(
                    builder.Configuration["POSTMARK_MESSAGE_STREAM"],
                    "outbound")!;
            }
        });

        builder.Services.AddHttpClient(PostmarkEmailSender.HttpClientName, client => {
            client.BaseAddress = new Uri("https://api.postmarkapp.com/");
            client.Timeout = TimeSpan.FromSeconds(15);
        });

        builder.Services.AddSingleton<IPublicAppUrl, PublicAppUrl>();

        var token = FirstNonEmpty(
            builder.Configuration["Postmark:ServerToken"],
            builder.Configuration["POSTMARK_SERVER_TOKEN"]);
        var fromEmail = FirstNonEmpty(
            builder.Configuration["Postmark:FromEmail"],
            builder.Configuration["Postmark:From"],
            builder.Configuration["POSTMARK_FROM_EMAIL"],
            builder.Configuration["POSTMARK_FROM"]);

        if (!string.IsNullOrWhiteSpace(token) && !string.IsNullOrWhiteSpace(fromEmail)) {
            builder.Services.AddSingleton<IEmailSender, PostmarkEmailSender>();
        } else {
            builder.Services.AddSingleton<IEmailSender, LoggingEmailSender>();
        }

        return builder;
    }

    public static void LogDashboardEmailMode(this WebApplication app) {
        var token = FirstNonEmpty(
            app.Configuration["Postmark:ServerToken"],
            app.Configuration["POSTMARK_SERVER_TOKEN"]);
        var fromEmail = FirstNonEmpty(
            app.Configuration["Postmark:FromEmail"],
            app.Configuration["Postmark:From"],
            app.Configuration["POSTMARK_FROM_EMAIL"],
            app.Configuration["POSTMARK_FROM"]);

        if (!string.IsNullOrWhiteSpace(token) && !string.IsNullOrWhiteSpace(fromEmail)) {
            app.Logger.LogInformation("Transactional email uses Postmark from {FromEmail}.", fromEmail);
            return;
        }

        if (!string.IsNullOrWhiteSpace(token) && string.IsNullOrWhiteSpace(fromEmail)) {
            app.Logger.LogWarning(
                "Postmark server token is set but Postmark:FromEmail is missing. Email will be logged and not sent.");
            return;
        }

        app.Logger.LogInformation(
            "Postmark is not configured. Outbound email will be logged and not sent.");
    }

    private static string? FirstNonEmpty(params string?[] values) {
        foreach (var value in values) {
            if (!string.IsNullOrWhiteSpace(value)) {
                return value;
            }
        }

        return null;
    }
}
