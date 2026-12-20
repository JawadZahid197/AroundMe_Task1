using System.Net;
using System.Net.Mail;
using AroundMe.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace AroundMe.Services;

public sealed class AccountMail(IConfiguration config, IWebHostEnvironment env,
    UserManager<ApplicationUser> users, ILogger<AccountMail> logger)
{
    public bool Enabled => !env.IsDevelopment() || config.GetValue<bool>("Mail:Enabled");

    public static void Validate(IConfiguration config, IWebHostEnvironment env)
    {
        if (env.IsDevelopment() && !config.GetValue<bool>("Mail:Enabled")) return;
        if (!Uri.TryCreate(config["PublicUrl"], UriKind.Absolute, out var origin) ||
            (origin.Scheme != "https" && !(env.IsDevelopment() && origin.IsLoopback && origin.Scheme == "http")) ||
            origin.Query != "" || origin.Fragment != "" || origin.UserInfo != "")
            throw new InvalidOperationException("Configure PublicUrl with the site's HTTPS address.");
        if (env.IsDevelopment() && config.GetValue<bool>("Mail:Pickup")) return;
        foreach (var key in new[] { "Host", "From", "Username", "Password" })
            if (string.IsNullOrWhiteSpace(config["Mail:" + key]))
                throw new InvalidOperationException($"Missing Mail:{key} configuration.");
        _ = new MailAddress(config["Mail:From"]!);
    }

    public async Task SendAsync(ApplicationUser user, bool confirm)
    {
        var token = confirm ? await users.GenerateEmailConfirmationTokenAsync(user)
                            : await users.GeneratePasswordResetTokenAsync(user);
        var action = confirm ? "Confirm" : "Reset";
        var link = QueryHelpers.AddQueryString(
            $"{config["PublicUrl"]!.TrimEnd('/')}/Account/{action}", "id", user.Id);
        link = QueryHelpers.AddQueryString(link, "code", token);
        try
        {
            using var message = new MailMessage(config["Mail:From"] ?? "local@example.test", user.Email!);
            message.Subject = confirm ? "Confirm your AroundMe email" : "Reset your AroundMe password";
            message.Body = $"{message.Subject} within one hour by opening this link:\n\n{link}\n\nIf you didn't request this, ignore this message.";
            using var smtp = new SmtpClient();
            if (env.IsDevelopment() && config.GetValue<bool>("Mail:Pickup"))
            {
                smtp.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
                smtp.PickupDirectoryLocation = Directory.CreateDirectory(Path.GetFullPath("App_Data/Mail")).FullName;
            }
            else
            {
                smtp.Host = config["Mail:Host"]!;
                smtp.Port = config.GetValue("Mail:Port", 587);
                smtp.EnableSsl = true;
                smtp.Credentials = new NetworkCredential(config["Mail:Username"], config["Mail:Password"]);
            }
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await smtp.SendMailAsync(message, timeout.Token);
        }
        catch (Exception e) when (e is SmtpException or OperationCanceledException or FormatException or IOException)
        {
            logger.LogError("Account mail delivery failed ({Failure}). Check mail configuration.", e.GetType().Name);
        }
    }
}
