using AspNet.Security.OAuth.GitHub;
using Microsoft.Extensions.Configuration;
namespace ProofCV.Infrastructure.Integrations.GitHub;

// ======[ GitHubOAuthSetup ]=========  connection only, never used to sign in; the token is not stored
public static class GitHubOAuthSetup
{
    public const string Scheme = "GitHub";
    public const string SignInScheme = "External";
    public static bool IsConfigured(IConfiguration cfg) =>
        !string.IsNullOrWhiteSpace(cfg["Authentication:GitHub:ClientId"]) && !string.IsNullOrWhiteSpace(cfg["Authentication:GitHub:ClientSecret"]);

    public static void Apply(GitHubAuthenticationOptions o, IConfiguration cfg)
    {
        o.ClientId = cfg["Authentication:GitHub:ClientId"] ?? ""; o.ClientSecret = cfg["Authentication:GitHub:ClientSecret"] ?? "";
        o.Scope.Clear(); o.Scope.Add("read:user"); o.SaveTokens = false; o.SignInScheme = SignInScheme; o.CallbackPath = "/signin-github";
    }
}
