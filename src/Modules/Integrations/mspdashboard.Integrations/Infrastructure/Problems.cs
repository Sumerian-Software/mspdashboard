using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace mspdashboard.Integrations.Infrastructure;

public static class Problems {
    public static ProblemDetails BadRequest(string detail) {
        return new ProblemDetails {
            Status = StatusCodes.Status400BadRequest,
            Title = "Bad request",
            Detail = detail
        };
    }

    public static ProblemDetails NotFound(string detail) {
        return new ProblemDetails {
            Status = StatusCodes.Status404NotFound,
            Title = "Not found",
            Detail = detail
        };
    }
}
