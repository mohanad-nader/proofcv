using System.ComponentModel.DataAnnotations;

namespace ProofCV.Web.Controllers;

public sealed class RegisterVm
{
    [Required(ErrorMessage = "Please enter your display name."), StringLength(100, MinimumLength = 2, ErrorMessage = "Display name must be between 2 and 100 characters.")] public string DisplayName { get; set; } = "";
    [Required(ErrorMessage = "Please enter your email address."), EmailAddress(ErrorMessage = "Please enter a valid email address (for example, name@example.com)."), StringLength(256, ErrorMessage = "Email address is too long.")] public string Email { get; set; } = "";
    [Required(ErrorMessage = "Please enter a password."), StringLength(100, MinimumLength = 10, ErrorMessage = "Password must be at least 10 characters long."), DataType(DataType.Password)] public string Password { get; set; } = "";
    [Required(ErrorMessage = "Please confirm your password."), Compare(nameof(Password), ErrorMessage = "Passwords do not match."), DataType(DataType.Password)] public string ConfirmPassword { get; set; } = "";
    [Required(ErrorMessage = "Please choose an account type."), RegularExpression("^(Candidate|Recruiter)$", ErrorMessage = "Choose Candidate or Recruiter.")] public string AccountType { get; set; } = RoleNames.Candidate;
}
public sealed class LoginVm
{
    [Required(ErrorMessage = "Please enter your email address."), EmailAddress(ErrorMessage = "Please enter a valid email address.")] public string Email { get; set; } = "";
    [Required(ErrorMessage = "Please enter your password."), DataType(DataType.Password)] public string Password { get; set; } = "";
    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
    public bool ShowResend { get; set; }
}
public sealed class EmailOnlyVm
{
    [Required(ErrorMessage = "Please enter your email address."), EmailAddress(ErrorMessage = "Please enter a valid email address.")] public string Email { get; set; } = "";
    public bool Sent { get; set; }
}
public sealed class ResetPasswordVm
{
    [Required(ErrorMessage = "Please enter your email address."), EmailAddress(ErrorMessage = "Please enter a valid email address.")] public string Email { get; set; } = "";
    [Required] public string Token { get; set; } = "";
    [Required(ErrorMessage = "Please enter a new password."), StringLength(100, MinimumLength = 10, ErrorMessage = "Password must be at least 10 characters long."), DataType(DataType.Password)] public string Password { get; set; } = "";
    [Required(ErrorMessage = "Please confirm your new password."), Compare(nameof(Password), ErrorMessage = "Passwords do not match."), DataType(DataType.Password)] public string ConfirmPassword { get; set; } = "";
}
public sealed class SettingsVm
{
    public string Email { get; set; } = "";
    [Required(ErrorMessage = "Please enter your display name."), StringLength(100, MinimumLength = 2, ErrorMessage = "Display name must be between 2 and 100 characters.")] public string DisplayName { get; set; } = "";
    public bool EmailNotificationsEnabled { get; set; }
}
public sealed class ChangePasswordVm
{
    [Required(ErrorMessage = "Please enter your current password."), DataType(DataType.Password)] public string CurrentPassword { get; set; } = "";
    [Required(ErrorMessage = "Please enter a new password."), StringLength(100, MinimumLength = 10, ErrorMessage = "Password must be at least 10 characters long."), DataType(DataType.Password)] public string NewPassword { get; set; } = "";
    [Required(ErrorMessage = "Please confirm your new password."), Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match."), DataType(DataType.Password)] public string ConfirmNewPassword { get; set; } = "";
}
