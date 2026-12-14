namespace Conquest.Infrastructure.Email;

public sealed class EmailOptions
{
    /// <summary>When false, messages stay in the outbox.</summary>
    public bool Enabled { get; set; } = true;

    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool UseTls { get; set; } = true;
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public string From { get; set; } = "";

    /// <summary>Address of the web app, used in the links sent by e-mail.</summary>
    public string PublicUrl { get; set; } = "";
}
