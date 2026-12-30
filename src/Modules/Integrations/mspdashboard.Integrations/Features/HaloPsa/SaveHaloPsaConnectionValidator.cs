using FluentValidation;

namespace mspdashboard.Integrations.Features.HaloPsa;

public sealed class SaveHaloPsaConnectionRequestValidator : AbstractValidator<SaveHaloPsaConnectionRequest> {
    public SaveHaloPsaConnectionRequestValidator() {
        RuleFor(x => x.InstanceUrl)
            .NotEmpty()
            .MaximumLength(500)
            .Must(BeAbsoluteHttpUrl)
            .WithMessage("'{PropertyName}' must be an absolute http or https URL.");
        RuleFor(x => x.ClientId).NotEmpty().MaximumLength(200);
        // A blank secret on update means "keep the stored secret".
        RuleFor(x => x.ClientSecret).MaximumLength(1000);
    }

    private static bool BeAbsoluteHttpUrl(string? instanceUrl) {
        if (string.IsNullOrWhiteSpace(instanceUrl)) {
            return false;
        }

        return Uri.TryCreate(instanceUrl.Trim(), UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
               && string.IsNullOrEmpty(uri.UserInfo);
    }
}
