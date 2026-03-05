namespace EShop.Application.Services.Abstracts;

public interface IEmailService
{
    Task SendAsync(string toEmail, string subject, string htmlBody);
}