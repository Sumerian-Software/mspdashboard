using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace mspdashboard.Core.Infrastructure;

public static class Problems {
    public static ProblemDetails Conflict(string detail) {
        return new ProblemDetails {
            Status = StatusCodes.Status409Conflict,
            Title = "Conflict",
            Detail = detail
        };
    }
}
