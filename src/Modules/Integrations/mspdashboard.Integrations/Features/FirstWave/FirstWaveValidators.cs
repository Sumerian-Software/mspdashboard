using FluentValidation;
using mspdashboard.Integrations.Vendors;

namespace mspdashboard.Integrations.Features.FirstWave;

public sealed class SaveNinjaOneConnectionRequestValidator : AbstractValidator<SaveNinjaOneConnectionRequest> {
    public SaveNinjaOneConnectionRequestValidator() {
        RuleFor(x => x.InstanceUrl).NotEmpty().MaximumLength(500).Must(BeHttpUrl)
            .WithMessage("'{PropertyName}' must be an absolute http or https URL.");
        RuleFor(x => x.ClientId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ClientSecret).MaximumLength(1000);
    }

    private static bool BeHttpUrl(string? value) =>
        UrlRules.TryNormalizeAbsoluteHttpUrl(value, "URL", out _, out _);
}

public sealed class SaveMicrosoftGraphConnectionRequestValidator : AbstractValidator<SaveMicrosoftGraphConnectionRequest> {
    public SaveMicrosoftGraphConnectionRequestValidator() {
        RuleFor(x => x.DirectoryTenantId).NotEmpty().MaximumLength(100);
        RuleFor(x => x.ClientId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ClientSecret).MaximumLength(1000);
    }
}

public sealed class SaveHuntressConnectionRequestValidator : AbstractValidator<SaveHuntressConnectionRequest> {
    public SaveHuntressConnectionRequestValidator() {
        RuleFor(x => x.ApiBaseUrl).MaximumLength(500);
        RuleFor(x => x.ApiKey).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ApiSecret).MaximumLength(1000);
    }
}

public sealed class SaveConnectWiseConnectionRequestValidator : AbstractValidator<SaveConnectWiseConnectionRequest> {
    public SaveConnectWiseConnectionRequestValidator() {
        RuleFor(x => x.InstanceUrl).NotEmpty().MaximumLength(500).Must(BeHttpUrl)
            .WithMessage("'{PropertyName}' must be an absolute http or https URL.");
        RuleFor(x => x.CompanyId).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PublicKey).NotEmpty().MaximumLength(200);
        RuleFor(x => x.PrivateKey).MaximumLength(1000);
        RuleFor(x => x.ClientId).MaximumLength(200);
    }

    private static bool BeHttpUrl(string? value) =>
        UrlRules.TryNormalizeAbsoluteHttpUrl(value, "URL", out _, out _);
}

public sealed class SaveAutotaskConnectionRequestValidator : AbstractValidator<SaveAutotaskConnectionRequest> {
    public SaveAutotaskConnectionRequestValidator() {
        RuleFor(x => x.Username).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Secret).MaximumLength(1000);
        RuleFor(x => x.ApiIntegrationCode).MaximumLength(200);
    }
}

public sealed class SaveItGlueConnectionRequestValidator : AbstractValidator<SaveItGlueConnectionRequest> {
    public SaveItGlueConnectionRequestValidator() {
        RuleFor(x => x.ApiBaseUrl).MaximumLength(500);
        RuleFor(x => x.ApiKey).MaximumLength(1000);
    }
}

public sealed class SaveQuickBooksConnectionRequestValidator : AbstractValidator<SaveQuickBooksConnectionRequest> {
    public SaveQuickBooksConnectionRequestValidator() {
        RuleFor(x => x.ClientId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ClientSecret).MaximumLength(1000);
        RuleFor(x => x.Environment).NotEmpty().MaximumLength(20);
        RuleFor(x => x.RedirectUri).MaximumLength(500);
    }
}
