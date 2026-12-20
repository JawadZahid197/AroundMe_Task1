using Microsoft.Extensions.Caching.Memory;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;

namespace AroundMe.Services;

public sealed class SignupMail(IConfiguration config, IWebHostEnvironment environment,
    IMemoryCache cache, ILogger<SignupMail> log)
{
    private sealed class Challenge(string code)
    {
        public string Code { get; } = code;
        public int Attempts { get; set; }
    }

    private static string AddressKey(string email) => email.Trim().ToUpperInvariant();
    private readonly object gate = new();
    public bool Preview => config["Mail:Mode"] == "Preview" && string.IsNullOrWhiteSpace(config["Mail:Host"]);
    public bool Ready => Preview || new[] { "Host", "User", "Password", "From" }
        .All(key => !string.IsNullOrWhiteSpace(config["Mail:" + key]));

    public string? Verify(string email, string code)
    {
        var key = "otp:" + AddressKey(email);
        lock (gate)
        {
            if (!cache.TryGetValue<Challenge>(key, out var issued) || issued == null) return null;
            if (!string.Equals(issued.Code, code, StringComparison.Ordinal))
            {
                if (++issued.Attempts >= 5) cache.Remove(key);
                return null;
            }
            cache.Remove(key);
            var ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            cache.Set("verified:" + ticket, email.Trim(), TimeSpan.FromMinutes(15));
            return ticket;
        }
    }

    public bool IsVerified(string? ticket, string? email) =>
        ticket?.Length == 64 && cache.TryGetValue<string>("verified:" + ticket, out var address)
            && string.Equals(address, email?.Trim(), StringComparison.Ordinal);

    public void Complete(string ticket) => cache.Remove("verified:" + ticket);

    public async Task<bool> SendAsync(string email)
    {
        if (!Ready) return false;
        var key = "mail:" + AddressKey(email);
        var codeKey = "otp:" + AddressKey(email);
        var challenge = new Challenge(RandomNumberGenerator.GetInt32(1_000_000).ToString("D6"));
        lock (gate)
        {
            if (cache.TryGetValue(key, out _)) return true;
            cache.Set(key, true, TimeSpan.FromMinutes(1));
            cache.Set(codeKey, challenge, TimeSpan.FromMinutes(10));
        }
        try
        {
            var body = $"Your AroundMe signup code is {challenge.Code}.\n\n" +
                "This code expires in 10 minutes. Never share it. If you did not request it, ignore this message.";
            if (Preview)
            {
                var folder = Path.GetFullPath(config["Mail:PreviewFolder"] ??
                    Path.Combine(environment.ContentRootPath, "App_Data", "MailPreview"));
                if (Path.GetRelativePath(environment.WebRootPath, folder).Split(Path.DirectorySeparatorChar)[0] != "..")
                    throw new InvalidOperationException("Mail previews must be outside the web root.");
                Directory.CreateDirectory(folder);
                await File.WriteAllTextAsync(Path.Combine(folder, Guid.NewGuid().ToString("N") + ".txt"),
                    "To: " + email + "\nSubject: Confirm your AroundMe email\n\n" + body);
            }
            else
            {
                using var message = new MailMessage(config["Mail:From"]!, email, "Confirm your AroundMe email", body);
                using var smtp = new SmtpClient(config["Mail:Host"], config.GetValue("Mail:Port", 587))
                {
                    EnableSsl = true,
                    Credentials = new NetworkCredential(config["Mail:User"], config["Mail:Password"])
                };
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                await smtp.SendMailAsync(message, timeout.Token);
            }
            return true;
        }
        catch (Exception e)
        {
            cache.Remove(key);
            cache.Remove(codeKey);
            log.LogError("Signup mail failed ({ErrorType}). Check the mail configuration.", e.GetType().Name);
            return false;
        }
    }
}
