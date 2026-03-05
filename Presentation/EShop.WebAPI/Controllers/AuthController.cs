using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using System.Security.Claims;

using EShop.Application.DTOS.Auth;
using EShop.Application.Repositories;
using EShop.Application.Services.Abstracts;
using EShop.Domain.Entities.Concretes;

namespace EShop.WebAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
public class AuthController : ControllerBase
{
    private readonly IAppUserReadRepository _appUserReadRepository;
    private readonly IAppUserWriteRepository _appUserWriteRepository;
    private readonly ITokenService _tokenService;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;

    public AuthController(
        IAppUserReadRepository appUserReadRepository,
        IAppUserWriteRepository appUserWriteRepository,
        ITokenService tokenService,
        IEmailService emailService,
        IConfiguration configuration)
    {
        _appUserReadRepository = appUserReadRepository;
        _appUserWriteRepository = appUserWriteRepository;
        _tokenService = tokenService;
        _emailService = emailService;
        _configuration = configuration;
    }

    // =========================
    // LOGIN
    // =========================
    [HttpPost("[action]")]
    public async Task<IActionResult> Login([FromBody] LoginDTO loginDTO)
    {
        var user = await _appUserReadRepository.GetUserByUsernameAndPassword(loginDTO.Username, loginDTO.Password);

        if (user is null)
            return BadRequest("Invalid username or password");

        if (!user.IsEmailConfirmed)
            return StatusCode(403, "Email confirm edilməyib. Zəhmət olmasa emailini təsdiqlə.");

        var token = _tokenService.CreateToken(user);
        return Ok(new { token });
    }

    // =========================
    // REGISTER (Confirm Email mail göndərir)
    // =========================
    [HttpPost("[action]")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        // Email təkrarı
        var existByEmail = await _appUserReadRepository.GetUserByEmail(request.Email);
        if (existByEmail is not null)
            return BadRequest("Bu email artıq qeydiyyatdan keçib.");

        // Username təkrarı
        var existByUsername = await _appUserReadRepository.GetUserByUsername(request.Username);
        if (existByUsername is not null)
            return BadRequest("Bu username artıq istifadə olunur.");

        var token = Guid.NewGuid().ToString("N");

        var newUser = new AppUser
        {
            Username = request.Username,
            Email = request.Email,
            Password = request.Password,
            Role = "User",

            IsEmailConfirmed = false,
            EmailConfirmToken = token,
            EmailConfirmTokenExpires = DateTime.UtcNow.AddHours(24)
        };

        await _appUserWriteRepository.AddAsync(newUser);
        await _appUserWriteRepository.SaveChangeAsync();

        var apiBase = _configuration["AppUrls:ApiBase"] ?? "http://localhost:5281";
        var confirmLink =
            $"{apiBase}/api/Auth/ConfirmEmail?email={Uri.EscapeDataString(newUser.Email)}&token={token}";

        await _emailService.SendAsync(
            newUser.Email,
            "EShop - Email təsdiqi",
            $"<p>Emaili təsdiqləmək üçün link:</p><p><a href='{confirmLink}'>{confirmLink}</a></p>"
        );

        return Ok("Register oldu. Emailə confirm linki göndərildi.");
    }

    // =========================
    // CONFIRM EMAIL
    // =========================
    [HttpGet("[action]")]
    public async Task<IActionResult> ConfirmEmail([FromQuery] string email, [FromQuery] string token)
    {
        var user = await _appUserReadRepository.GetUserByEmail(email);
        if (user is null) return NotFound("User tapılmadı.");

        if (user.IsEmailConfirmed) return Ok("Email artıq təsdiqlənib.");

        if (user.EmailConfirmToken != token) return BadRequest("Token yanlışdır.");

        if (user.EmailConfirmTokenExpires is null || user.EmailConfirmTokenExpires < DateTime.UtcNow)
            return BadRequest("Token vaxtı bitib.");

        user.IsEmailConfirmed = true;
        user.EmailConfirmToken = null;
        user.EmailConfirmTokenExpires = null;

        await _appUserWriteRepository.SaveChangeAsync();

        return Ok("Email təsdiqləndi. İndi login ola bilərsən.");
    }

    // =========================
    // FORGOT PASSWORD (mail göndərir)
    // =========================
    [HttpPost("[action]")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        var user = await _appUserReadRepository.GetUserByEmail(request.Email);

        // təhlükəsizlik: email var/yox fərq etməsin
        if (user is null)
            return Ok("Əgər email mövcuddursa, reset linki göndərildi.");

        var token = Guid.NewGuid().ToString("N");

        user.ResetPasswordToken = token;
        user.ResetPasswordTokenExpires = DateTime.UtcNow.AddMinutes(30);

        await _appUserWriteRepository.SaveChangeAsync();

        var apiBase = _configuration["AppUrls:ApiBase"] ?? "http://localhost:5281";
        var resetLink =
            $"{apiBase}/api/Auth/ResetPassword?email={Uri.EscapeDataString(user.Email)}&token={token}";

        await _emailService.SendAsync(
            user.Email,
            "EShop - Şifrə yeniləmə",
            $"<p>Şifrəni yeniləmək üçün link:</p><p><a href='{resetLink}'>{resetLink}</a></p>"
        );

        return Ok("Əgər email mövcuddursa, reset linki göndərildi.");
    }

    // =========================
    // RESET PASSWORD (RePassword ilə)
    // =========================
    [HttpPost("[action]")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        if (request.NewPassword != request.RePassword)
            return BadRequest("Password və RePassword eyni deyil.");

        var user = await _appUserReadRepository.GetUserByEmail(request.Email);
        if (user is null) return BadRequest("Email və ya token yanlışdır.");

        if (user.ResetPasswordToken != request.Token) return BadRequest("Token yanlışdır.");

        if (user.ResetPasswordTokenExpires is null || user.ResetPasswordTokenExpires < DateTime.UtcNow)
            return BadRequest("Token vaxtı bitib.");

        user.Password = request.NewPassword;
        user.ResetPasswordToken = null;
        user.ResetPasswordTokenExpires = null;

        await _appUserWriteRepository.SaveChangeAsync();

        return Ok("Şifrə yeniləndi.");
    }

    // =========================
    // Köhnə AddUser qalır (istəsən silə bilərsən)
    // =========================
    [HttpPost("[action]")]
    public async Task<IActionResult> AddUser([FromBody] AddAppUserDTO userDTO)
    {
        var user = await _appUserReadRepository.GetUserByUsername(userDTO.Username);

        if (user is not null)
            return BadRequest("This user already exist");

        var newUser = new AppUser()
        {
            Name = userDTO.Name,
            Surname = userDTO.Surname,
            Email = userDTO.Email,
            Username = userDTO.Username,
            Password = userDTO.Password,
            Role = userDTO.Role,

            // yeni user-lar üçün (manual add)
            IsEmailConfirmed = true
        };

        await _appUserWriteRepository.AddAsync(newUser);
        await _appUserWriteRepository.SaveChangeAsync();

        return Ok();
    }

    // =========================
    // Admin Action nümunəsi
    // =========================
    [Authorize(Roles = "Admin")]
    [HttpGet("[action]")]
    public IActionResult SomeThing()
    {
        var identity = HttpContext.User.Identity as ClaimsIdentity;
        var claims = identity?.Claims ?? Enumerable.Empty<Claim>();

        var user = new AppUser()
        {
            Username = claims.FirstOrDefault(x => x.Type == ClaimTypes.Name)?.Value,
            Email = claims.FirstOrDefault(x => x.Type == ClaimTypes.Email)?.Value,
            Role = claims.FirstOrDefault(x => x.Type == ClaimTypes.Role)?.Value,
        };

        return Ok(user);
    }

    // =========================
    // REQUEST RECORDS
    // =========================
    public record RegisterRequest(string Username, string Email, string Password);
    public record ForgotPasswordRequest(string Email);
    public record ResetPasswordRequest(string Email, string Token, string NewPassword, string RePassword);
}