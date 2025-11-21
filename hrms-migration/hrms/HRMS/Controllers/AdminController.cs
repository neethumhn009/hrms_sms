using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AdminController : ControllerBase
    {
        // private readonly IAuthService _authService;
        // private readonly SignInManager<User> _signInManager;

        // public AdminController(IAuthService authService, SignInManager<User> signInManager)
        // {
        //     _authService = authService;
        //     _signInManager = signInManager;
        // }

        // [HttpPost("register")]
        // public async Task<IActionResult> Register([FromBody] RegisterDto model)
        // {
        //     var result = await _authService.RegisterAsync(model);
        //     if (result == "Success")
        //         return Ok(new { Message = "OTP sent to your email. Please verify to set password." });

        //     return BadRequest(new { Message = result });
        // }

    }
}
