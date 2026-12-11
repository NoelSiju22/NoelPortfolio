namespace Portfolio.Services;

public sealed class SmtpSettings
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = string.Empty;
    public string ToAddress { get; set; } = "noelsiju46@gmail.com";
}

public sealed class OwnerSettings
{
    public string Email { get; set; } = "noelsiju46@gmail.com";
    public string Password { get; set; } = string.Empty;
}
