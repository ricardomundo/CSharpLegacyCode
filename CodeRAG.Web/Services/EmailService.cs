using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using CodeRAG.Web.Configuration;

namespace CodeRAG.Web.Services
{
    public interface IEmailService
    {
        Task SendVerificationCodeAsync(string toEmail, string code, string language);
    }

    public class EmailService : IEmailService
    {
        private readonly SmtpOptions _smtp;

        public EmailService(SmtpOptions smtp) => _smtp = smtp;

        public async Task SendVerificationCodeAsync(string toEmail, string code, string language)
        {
            var subject = language == "es"
                ? "Tu código de verificación — CodeRAG"
                : "Your verification code — CodeRAG";

            var body = language == "es"
                ? $"Tu código de verificación es: <strong>{code}</strong><br/>Expira en 10 minutos."
                : $"Your verification code is: <strong>{code}</strong><br/>Expires in 10 minutes.";

            var message = new MimeMessage();
            message.From.Add(MailboxAddress.Parse(_smtp.From));
            message.To.Add(MailboxAddress.Parse(toEmail));
            message.Subject = subject;
            message.Body = new TextPart("html") { Text = body };

            using var client = new SmtpClient();

            var secureOption = _smtp.UseSsl
                ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.None;

            await client.ConnectAsync(_smtp.Host, _smtp.Port, secureOption);

            if (!string.IsNullOrEmpty(_smtp.User))
                await client.AuthenticateAsync(_smtp.User, _smtp.Password);

            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
    }
}
