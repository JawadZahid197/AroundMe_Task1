using System.ComponentModel.DataAnnotations;

namespace AroundMe.ViewModels;

public class EmailSignup
{
    [Required, EmailAddress, StringLength(100)]
    public string Email { get; set; } = "";
}

public class EmailCode : EmailSignup
{
    [Required, RegularExpression(@"^[0-9]{6}$", ErrorMessage = "Enter the six digits from the email.")]
    public string Code { get; set; } = "";
}

public class RegisterViewModel
{
    [Required, StringLength(64, MinimumLength = 64)]
    public string Ticket { get; set; } = "";

    [Required, StringLength(100)]
    public string FullName { get; set; } = "";

    [Required, StringLength(50)]
    public string Username { get; set; } = "";

    [Required, EmailAddress, StringLength(100)]
    public string Email { get; set; } = "";

    [StringLength(100)]
    public string? City { get; set; }

    [Required, StringLength(128, MinimumLength = 12), DataType(DataType.Password)]
    [RegularExpression(@"^(?=.*[A-Z])(?=.*[a-z])(?=.*[0-9])(?=.*[!-/:-@\[-`{-~]).+$",
        ErrorMessage = "Include an uppercase letter, a lowercase letter, a number and a symbol.")]
    public string Password { get; set; } = "";

    [Compare(nameof(Password)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}
