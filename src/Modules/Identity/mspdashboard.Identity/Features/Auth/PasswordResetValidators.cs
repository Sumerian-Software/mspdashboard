using FluentValidation;

namespace mspdashboard.Identity.Features.Auth;

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest> {
    public ForgotPasswordRequestValidator() {
        RuleFor(x => x.Email)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(x => x.TenantSubdomain)
            .MaximumLength(100);
    }
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest> {
    public ResetPasswordRequestValidator() {
        RuleFor(x => x.Email)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(x => x.Token)
            .NotEmpty()
            .MaximumLength(2048);

        RuleFor(x => x.Password)
            .NotEmpty();

        RuleFor(x => x.TenantSubdomain)
            .MaximumLength(100);
    }
}
