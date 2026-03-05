using EShop.Domain.Entities.Abstracts;

namespace EShop.Domain.Entities.Concretes;

public class AppUser : BaseEntity
{
    public string? Name { get; set; }
    public string? Surname { get; set; }
    public string? ImageUrl { get; set; }

    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? Username { get; set; }
    public string? Role { get; set; }

    public bool IsEmailConfirmed { get; set; } = false;
    public string? EmailConfirmToken { get; set; }
    public DateTime? EmailConfirmTokenExpires { get; set; }

    public string? ResetPasswordToken { get; set; }
    public DateTime? ResetPasswordTokenExpires { get; set; }

    public virtual ICollection<Order> Orders { get; set; } 
}