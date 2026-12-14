namespace Conquest.Infrastructure.Email;

/// <summary>Turkish e-mail texts, kept in one place like the client's language file.</summary>
internal static class EmailTexts
{
    public static (string Subject, string Body) ConfirmEmail(string userName, string link) =>
        ("Conquest: e-posta adresini doğrula",
         $"Merhaba {userName},\n\nHesabını etkinleştirmek için bağlantıyı aç:\n{link}\n\n"
         + "Bu hesabı sen açmadıysan bu iletiyi yok say.\n");

    public static (string Subject, string Body) AlreadyRegistered(string userName, string link) =>
        ("Conquest: bu adresle zaten hesabın var",
         $"Merhaba {userName},\n\nBu adresle yeni bir hesap açılmak istendi, ama adresin zaten bu hesaba bağlı.\n"
         + $"Parolanı unuttuysan yenisini buradan isteyebilirsin:\n{link}\n\n"
         + "Bu isteği sen yapmadıysan bu iletiyi yok say.\n");

    public static (string Subject, string Body) ChangeEmail(string userName, string link) =>
        ("Conquest: yeni e-posta adresini doğrula",
         $"Merhaba {userName},\n\nHesabının e-posta adresini bu adres yapmak için bağlantıyı aç:\n{link}\n\n"
         + "Bu isteği sen yapmadıysan bu iletiyi yok say.\n");

    public static (string Subject, string Body) ResetPassword(string userName, string link) =>
        ("Conquest: parola sıfırlama",
         $"Merhaba {userName},\n\nYeni parola belirlemek için bağlantıyı aç:\n{link}\n\n"
         + "Bu isteği sen yapmadıysan bu iletiyi yok say.\n");
}
