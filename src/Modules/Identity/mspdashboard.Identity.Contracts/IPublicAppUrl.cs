namespace mspdashboard.Identity.Contracts;

/// <summary>
/// Public origin used in invite and password-reset links.
/// </summary>
public interface IPublicAppUrl {
    string GetBaseUrl();
}
