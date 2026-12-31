namespace mspdashboard.Host.Infrastructure;

/// <summary>
/// Baseline browser security headers for the API and Blazor client.
/// </summary>
public sealed class SecurityHeadersMiddleware {
    private const string ContentSecurityPolicy =
        "default-src 'self'; " +
        "base-uri 'self'; " +
        "form-action 'self'; " +
        "frame-ancestors 'none'; " +
        "object-src 'none'; " +
        "img-src 'self' data:; " +
        "font-src 'self' data:; " +
        "style-src 'self' 'unsafe-inline'; " +
        "script-src 'self' 'wasm-unsafe-eval'; " +
        "connect-src 'self'; " +
        "worker-src 'self' blob:";

    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next) {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context) {
        context.Response.OnStarting(static state => {
            var response = (HttpResponse)state!;
            var headers = response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers["Content-Security-Policy"] = ContentSecurityPolicy;
            headers.Remove("Server");
            return Task.CompletedTask;
        }, context.Response);

        return _next(context);
    }
}
