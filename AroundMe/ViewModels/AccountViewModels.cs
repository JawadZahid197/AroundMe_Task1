using System.ComponentModel.DataAnnotations;

namespace AroundMe.ViewModels;

public class NewPasswordModel
{
    public const string Pattern = @"(?=.*[A-Z])(?=.*[a-z])(?=.*[0-9])(?=.*[!-/:-@\[-`{-~]).{8,128}";

    [Required, StringLength(128, MinimumLength = 8), DataType(DataType.Password)]
    [RegularExpression(Pattern,
        ErrorMessage = "Use 8–128 characters with uppercase, lowercase, a digit and a punctuation symbol.")]
    public string Password { get; set; } = "";

    [Required, Compare(nameof(Password)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public class RegisterViewModel : NewPasswordModel
{
    [Required, StringLength(100)]
    public string FullName { get; set; } = "";

    [Required, StringLength(80)]
    public string Username { get; set; } = "";

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    [StringLength(100)]
    public string? City { get; set; }

}

public class EmailRequest
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";
}

public class ResetModel : NewPasswordModel
{
    [Required] public string Id { get; set; } = "";
    [Required] public string Code { get; set; } = "";
}

public class LoginViewModel : EmailRequest
{
    public bool RememberMe { get; set; }
    [Required, StringLength(256), DataType(DataType.Password)]
    public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}
