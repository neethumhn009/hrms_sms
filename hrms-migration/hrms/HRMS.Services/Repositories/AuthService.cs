// using HRMS.Entity.DTO;
// using HRMS.Entity.Models;
// using HRMS.Services.Interfaces;
// using Microsoft.AspNetCore.Identity;
// using Microsoft.EntityFrameworkCore;
// using System;
// using System.Collections.Generic;
// using System.Linq;
// using System.Text;
// using System.Threading.Tasks;

// namespace HRMS.Services.Repositories
// {
//     public class AuthService : IAuthService
//     {
//         private readonly ApplicationDbContext _db;
//         private readonly IPasswordHasher<User> _hasher;
//         private readonly IEmailSender _emailSender;

//         public AuthService(ApplicationDbContext db, IPasswordHasher<User> hasher, IEmailSender emailSender)
//         {
//             _db = db;
//             _hasher = hasher;
//             _emailSender = emailSender;
//         }

//         public async Task<string> RegisterAsync(RegisterDto model)
//         {
//             var otp = new Random().Next(100000, 999999).ToString();

//             var user = new User
//             {
//                 AlternateEmail = model.Email,
//                 Otp = otp,
//                 EmailConfirmed = false,
//                 CreatedDate = DateTime.UtcNow,
//                 Role = "Employee",
//                 // store phone in Image? keep PhoneNumber property removed earlier; using AlternateEmail and other fields
//             };

//             _db.Users.Add(user);
//             await _db.SaveChangesAsync();

//             await _emailSender.SendOtpAsync(user.AlternateEmail ?? string.Empty, otp);

//             return "OTP sent to your email";
//         }

//         public async Task<string> VerifyOtpAndSetPasswordAsync(VerifyOtpDto model)
//         {
//             var user = await _db.Users.FirstOrDefaultAsync(u => u.AlternateEmail == model.Email);
//             if (user == null) return "User not found";

//             if (user.Otp != model.Otp) return "Invalid OTP";

//             user.PasswordHash = _hasher.HashPassword(user, model.Password);
//             user.EmailConfirmed = true;
//             user.Otp = null;
//             await _db.SaveChangesAsync();

//             return "Account created successfully";
//         }

//         public async Task<string> LoginAsync(LoginDto model)
//         {
//             var user = await _db.Users.FirstOrDefaultAsync(u => u.AlternateEmail == model.Email);
//             if (user == null) return "Invalid email or password";

//             if (!user.EmailConfirmed)
//                 return "Please verify your email first";

//             var verify = _hasher.VerifyHashedPassword(user, user.PasswordHash ?? string.Empty, model.Password);
//             if (verify == PasswordVerificationResult.Failed) return "Invalid email or password";

//             return "Login successful";
//         }

//         public async Task<string> AdminRegisterAsync(RegisterDto model)
//         {
//             var otp = new Random().Next(100000, 999999).ToString();

//             var user = new User
//             {
//                 AlternateEmail = model.Email,
//                 Otp = otp,
//                 EmailConfirmed = false,
//                 CreatedDate = DateTime.UtcNow,
//                 Role = "Admin",
//             };

//             _db.Users.Add(user);
//             await _db.SaveChangesAsync();

//             await _emailSender.SendOtpAsync(user.AlternateEmail ?? string.Empty, otp);

//             return "OTP sent to your email";
//         }
//     }
// }

