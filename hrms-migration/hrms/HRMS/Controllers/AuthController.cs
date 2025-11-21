using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        // private readonly IAuthService _authService;
        // private readonly SignInManager<User> _signInManager;

        // public AuthController(IAuthService authService, SignInManager<User> signInManager)
        // {
        //     _authService = authService;
        //     _signInManager = signInManager;
        // }

        // // Register, Generate OTP & send to email
        // [HttpPost("register")]
        // public async Task<IActionResult> Register([FromBody] RegisterDto model)
        // {
        //     var result = await _authService.RegisterAsync(model);
        //     if (result == "Success")
        //         return Ok(new { Message = "OTP sent to your email. Please verify to set password." });

        //     return BadRequest(new { Message = result });
        // }

        // // Verify OTP , Confirm OTP ,set password
        // [HttpPost("verify-otp")]
        // public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpDto model)
        // {
        //     var result = await _authService.VerifyOtpAndSetPasswordAsync(model);
        //     if (result == "Success")
        //         return Ok(new { Message = "Account verified successfully. You can now login." });

        //     return BadRequest(new { Message = result });
        // }

        // [HttpPost("login")]
        // public async Task<IActionResult> Login([FromBody] LoginDto model)
        // {
        //     var result = await _authService.LoginAsync(model);
        //     if (result == "Success")
        //         return Ok(new { Message = "Login successful." });

        //     return Unauthorized(new { Message = result });
        // }
    
        // [HttpPost("logout")]
        // public async Task<IActionResult> Logout()
        // {
        //     await _signInManager.SignOutAsync();
        //     return Ok("User logged out successfully.");
        // }
    }
}