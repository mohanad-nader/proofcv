using System.ComponentModel.DataAnnotations;

namespace ProofCV.Web.Controllers;

public sealed class RegisterVm
{
    [Required, StringLength(100, MinimumLength = 2)] public string DisplayName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 10), DataType(DataType.Password)] public string Password { get; set; } = "";
    [Required, Compare(nameof(Password)), DataType(DataType.Password)] public string ConfirmPassword { get; set; } = "";
    [Required, RegularExpression("^(Candidate|Recruiter)$", ErrorMessage = "Choose Candidate or Recruiter.")] public string AccountType { get; set; } = RoleNames.Candidate;
}
public sealed class LoginVm
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
    public bool ShowResend { get; set; }
}
public sealed class EmailOnlyVm { [Required, EmailAddress] public string Email { get; set; } = ""; public bool Sent { get; set; } }
public sealed class ResetPasswordVm
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required] public string Token { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 10), DataType(DataType.Password)] public string Password { get; set; } = "";
    [Required, Compare(nameof(Password)), DataType(DataType.Password)] public string ConfirmPassword { get; set; } = "";
}
public sealed class SettingsVm
{
    public string Email { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 2)] public string DisplayName { get; set; } = "";
    public bool EmailNotificationsEnabled { get; set; }
}
public sealed class ChangePasswordVm
{
    [Required, DataType(DataType.Password)] public string CurrentPassword { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 10), DataType(DataType.Password)] public string NewPassword { get; set; } = "";
    [Required, Compare(nameof(NewPassword)), DataType(DataType.Password)] public string ConfirmNewPassword { get; set; } = "";
}
