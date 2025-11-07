using DocLink.Models;
using DocLink.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using QRCoder;
using System;
using System.Text;
using System.Threading.Tasks;

namespace DocLink.Controllers
{
    // Restrict access to authenticated users
    [Authorize]
    public class AccountController : Controller
    {
        // Private fields for dependency injection
        private readonly UserManager<User> _userManager;
        private readonly SignInManager<User> _signInManager;
        private readonly ILogger<AccountController> _logger;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _context;
        private readonly IEmailSender _emailSender;

        // Constructor to initialize dependencies
        public AccountController(
            UserManager<User> userManager,
            SignInManager<User> signInManager,
            RoleManager<IdentityRole> roleManager,
            ILogger<AccountController> logger,
            ApplicationDbContext context,
            IEmailSender emailSender)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _roleManager = roleManager;
            _logger = logger;
            _context = context;
            _emailSender = emailSender;
        }

        // GET: Enable Two-Factor Authentication for a user
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> EnableTwoFactorAuthentication(string userId)
        {
            // Find user by ID
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                _logger.LogWarning("User not found for ID: {UserId}", userId);
                return NotFound($"Unable to load user with ID '{userId}'.");
            }

            try
            {
                // Log start of 2FA setup
                _logger.LogInformation("Starting 2FA setup for user: {UserId}, Current AuthenticatorKey: {Key}, ConcurrencyStamp: {Stamp}",
                    user.Id, user.AuthenticatorKey ?? "null", user.ConcurrencyStamp);

                // Get or generate authenticator key
                var authenticatorKey = await _userManager.GetAuthenticatorKeyAsync(user);
                if (string.IsNullOrEmpty(authenticatorKey))
                {
                    // Reset authenticator key if none exists
                    await _userManager.ResetAuthenticatorKeyAsync(user);
                    authenticatorKey = await _userManager.GetAuthenticatorKeyAsync(user);
                    if (string.IsNullOrEmpty(authenticatorKey))
                    {
                        _logger.LogError("Failed to generate authenticator key for user: {UserId}", user.Id);
                        throw new InvalidOperationException("Failed to generate authenticator key.");
                    }
                    _logger.LogInformation("Generated authenticator key: {Key} for user: {UserId}", authenticatorKey, user.Id);
                    user.AuthenticatorKey = authenticatorKey;
                    await _userManager.UpdateAsync(user);
                }

                // Get user email
                var email = await _userManager.GetEmailAsync(user);
                if (string.IsNullOrEmpty(email))
                {
                    _logger.LogError("User email not found for user: {UserId}", user.Id);
                    throw new InvalidOperationException("User email not found.");
                }

                // Generate QR code URI for 2FA
                var authenticatorUri = GenerateQrCodeUri(email, authenticatorKey);

                // Create view model for 2FA setup
                var model = new Enable2faViewModel
                {
                    SharedKey = FormatKey(authenticatorKey),
                    AuthenticatorUri = authenticatorUri,
                    UserId = user.Id
                };

                return View(model);
            }
            catch (Exception ex)
            {
                // Log any errors during 2FA setup
                _logger.LogError(ex, "Error during 2FA setup for user: {UserId}", user.Id);
                throw;
            }
        }

        // POST: Enable Two-Factor Authentication
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EnableTwoFactorAuthentication(Enable2faViewModel model)
        {
            // Remove unnecessary model state entries
            ModelState.Remove(nameof(Enable2faViewModel.RecoveryCodes));
            ModelState.Remove(nameof(Enable2faViewModel.StatusMessage));

            // Log POST request
            _logger.LogInformation("EnableTwoFactorAuthentication POST called for user.");

            // Find user by ID
            var user = await _userManager.FindByIdAsync(model.UserId);
            if (user == null)
            {
                _logger.LogWarning("User not found for ID: {UserId}", model.UserId);
                return NotFound($"Unable to load user with ID '{model.UserId}'.");
            }

            // Get authenticator key
            var authenticatorKey = await _userManager.GetAuthenticatorKeyAsync(user);
            if (string.IsNullOrEmpty(authenticatorKey))
            {
                _logger.LogError("Authenticator key is null for user: {UserId}", user.Id);
                return RedirectToAction(nameof(EnableTwoFactorAuthentication), new { userId = model.UserId });
            }

            // Validate model state
            if (!ModelState.IsValid)
            {
                _logger.LogWarning("ModelState invalid. Errors: {Errors}",
                    string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
                model.SharedKey = FormatKey(authenticatorKey);
                model.AuthenticatorUri = GenerateQrCodeUri(user.Email, authenticatorKey);
                model.UserId = user.Id;
                return View(model);
            }

            // Clean and verify 2FA code
            var verificationCode = model.Code?.Replace(" ", "").Replace("-", "");
            _logger.LogInformation("Verifying code: {Code} for user: {UserId}", verificationCode, user.Id);

            var is2faTokenValid = await _userManager.VerifyTwoFactorTokenAsync(
                user, _userManager.Options.Tokens.AuthenticatorTokenProvider, verificationCode);

            _logger.LogInformation("Token verification result: {Result}", is2faTokenValid);

            // Handle invalid 2FA token
            if (!is2faTokenValid)
            {
                _logger.LogWarning("Invalid authenticator code entered for user: {UserId}", user.Id);
                ModelState.AddModelError("Code", "Verification code is invalid.");
                model.SharedKey = FormatKey(authenticatorKey);
                model.AuthenticatorUri = GenerateQrCodeUri(user.Email, authenticatorKey);
                model.UserId = user.Id;
                return View(model);
            }

            // Enable 2FA and update user
            await _userManager.SetTwoFactorEnabledAsync(user, true);
            user.EmailConfirmed = true; // Set EmailConfirmed to true after successful 2FA setup
            await _userManager.UpdateAsync(user);
            await _userManager.UpdateSecurityStampAsync(user);
            _logger.LogInformation("2FA enabled, EmailConfirmed set to true, and security stamp updated for user: {UserId}", user.Id);

            // Generate recovery codes
            var recoveryCodes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
            TempData["RecoveryCodes"] = recoveryCodes?.ToArray() ?? Array.Empty<string>();
            _logger.LogInformation("Generated {Count} recovery codes for user: {UserId}", recoveryCodes?.Count() ?? 0, user.Id);

            // Sign in user
            await _signInManager.SignInAsync(user, isPersistent: false);
            return RedirectToAction(nameof(ShowRecoveryCodes));
        }

        // GET: Login with Two-Factor Authentication
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> LoginWith2fa(bool rememberMe, string? returnUrl = null)
        {
            // Get 2FA user
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                _logger.LogWarning("Unable to load two-factor authentication user.");
                throw new InvalidOperationException("Unable to load two-factor authentication user.");
            }

            // Log user details
            _logger.LogInformation("Loaded user for 2FA login: {UserId}, AuthenticatorKey: {Key}, TwoFactorEnabled: {Enabled}",
                user.Id, user.AuthenticatorKey ?? "null", user.TwoFactorEnabled);

            // Create view model for 2FA login
            var model = new LoginWith2faViewModel
            {
                RememberMe = rememberMe,
                TwoFactorCode = string.Empty,
                ReturnUrl = returnUrl
            };

            return View(model);
        }

        // POST: Login with Two-Factor Authentication
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LoginWith2fa(LoginWith2faViewModel model, bool rememberMe, string? returnUrl = null)
        {
            // Validate model state
            if (!ModelState.IsValid)
            {
                _logger.LogWarning("Invalid ModelState for 2FA login.");
                return View(model);
            }

            // Get 2FA user
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                _logger.LogWarning("Unable to load user for 2FA login with ID: {UserId}", _userManager.GetUserId(User));
                throw new InvalidOperationException($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            // Log server time
            _logger.LogInformation("Server time: {Time}", DateTime.UtcNow.ToString("o"));

            // Clean and verify 2FA code
            var authenticatorCode = model.TwoFactorCode?.Replace(" ", "").Replace("-", "");
            _logger.LogInformation("Verifying 2FA code: {Code} for user: {UserId}, AuthenticatorKey: {Key}",
                authenticatorCode, user.Id, user.AuthenticatorKey ?? "null");

            // Attempt 2FA sign-in
            var result = await _signInManager.TwoFactorAuthenticatorSignInAsync(authenticatorCode, rememberMe, model.RememberMachine);

            if (result.Succeeded)
            {
                // Log successful login
                _logger.LogInformation("User with ID {UserId} logged in with 2FA.", user.Id);
                if (await _userManager.IsInRoleAsync(user, "Doctor") && !user.HasChangedPassword)
                {
                    return RedirectToAction(nameof(ChangePassword));
                }
                if (await _userManager.IsInRoleAsync(user, "Doctor"))
                {
                    return RedirectToAction("DoctorDashboard", "Appointment");
                }
                if (await _userManager.IsInRoleAsync(user, "Patient"))
                {
                    return RedirectToAction("PatientDashboard", "Appointment");
                }
                return RedirectToLocal(returnUrl);
            }

            // Handle locked out account
            if (result.IsLockedOut)
            {
                _logger.LogWarning("User with ID {UserId} account locked out.", user.Id);
                return RedirectToAction(nameof(Lockout));
            }

            // Handle invalid 2FA code
            _logger.LogWarning("Invalid authenticator code entered for user with ID {UserId}.", user.Id);
            ModelState.AddModelError(string.Empty, "Invalid authenticator code.");
            return View(model);
        }

        // GET: Change Password
        [HttpGet]
        public async Task<IActionResult> ChangePassword()
        {
            // Get current user
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                _logger.LogWarning("User not found for ID: {UserId}", _userManager.GetUserId(User));
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            // Create view model for password change
            var model = new ChangePasswordViewModel();
            return View(model);
        }

        // POST: Change Password
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            // Validate model state
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Get current user
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                _logger.LogWarning("User not found for ID: {UserId}", _userManager.GetUserId(User));
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            // Attempt to change password
            var changePasswordResult = await _userManager.ChangePasswordAsync(user, model.OldPassword, model.NewPassword);
            if (!changePasswordResult.Succeeded)
            {
                foreach (var error in changePasswordResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }

            // Update user password status and refresh sign-in
            user.HasChangedPassword = true;
            await _userManager.UpdateAsync(user);
            await _signInManager.RefreshSignInAsync(user);
            _logger.LogInformation("User {UserId} changed their password successfully. HasChangedPassword set to {HasChangedPassword}.", user.Id, user.HasChangedPassword);

            // Redirect based on 2FA status
            if (!user.TwoFactorEnabled)
            {
                return RedirectToAction(nameof(EnableTwoFactorAuthentication), new { userId = user.Id });
            }

            return RedirectToAction("DoctorDashboard", "Appointment");
        }

        // GET: Show Recovery Codes
        [HttpGet]
        public IActionResult ShowRecoveryCodes()
        {
            // Retrieve recovery codes from TempData
            var recoveryCodes = (string[]?)TempData["RecoveryCodes"] ?? throw new InvalidOperationException("Recovery codes not found.");
            var model = new Enable2faViewModel { RecoveryCodes = recoveryCodes.ToList() };
            return View(model);
        }

        // GET: Disable Two-Factor Authentication
        [HttpGet]
        public async Task<IActionResult> DisableTwoFactorAuthentication()
        {
            // Get current user
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            // Check if 2FA is enabled
            if (!await _userManager.GetTwoFactorEnabledAsync(user))
            {
                return RedirectToAction("Index", "Home");
            }

            return View();
        }

        // POST: Disable Two-Factor Authentication
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DisableTwoFactorAuthenticationPost()
        {
            // Get current user
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            // Disable 2FA and reset authenticator key
            await _userManager.SetTwoFactorEnabledAsync(user, false);
            await _userManager.ResetAuthenticatorKeyAsync(user);
            var userId = await _userManager.GetUserIdAsync(user);
            _logger.LogInformation("User with ID {UserId} has disabled 2FA.", userId);

            return RedirectToAction("Index", "Home");
        }

        // GET: Register
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            return View();
        }

        // POST: Register
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            // Validate model state
            if (ModelState.IsValid)
            {
                // Create new user
                var user = new User
                {
                    UserName = model.Email,
                    Email = model.Email,
                    FullName = model.FullName,
                    Phone = model.PhoneNumber,
                    HasChangedPassword = true
                };

                // Attempt to create user
                var result = await _userManager.CreateAsync(user, model.Password);
                if (!result.Succeeded)
                {
                    foreach (var error in result.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                    return View(model);
                }

                // Ensure Patient role exists and assign to user
                if (!await _roleManager.RoleExistsAsync("Patient"))
                {
                    await _roleManager.CreateAsync(new IdentityRole("Patient"));
                }
                await _userManager.AddToRoleAsync(user, "Patient");

                // Sign in user
                await _signInManager.SignInAsync(user, isPersistent: false);
                return RedirectToAction(nameof(EnableTwoFactorAuthentication), new { userId = user.Id });
            }
            return View(model);
        }

        // GET: Generate QR Code
        [HttpGet]
        [AllowAnonymous]
        public IActionResult GenerateQrCode(string authenticatorUri)
        {
            // Create QR code image
            using var qrGenerator = new QRCodeGenerator();
            using var qrCodeData = qrGenerator.CreateQrCode(authenticatorUri, QRCodeGenerator.ECCLevel.Q);
            using var qrCode = new PngByteQRCode(qrCodeData);
            var qrCodeImage = qrCode.GetGraphic(20);
            return File(qrCodeImage, "image/png");
        }

        // POST: Confirm Recovery Codes
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RecoveryCodesConfirmed()
        {
            // Get current user
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            // Redirect based on user role
            if (await _userManager.IsInRoleAsync(user, "Doctor"))
            {
                return RedirectToAction("DoctorDashboard", "Appointment");
            }
            if (await _userManager.IsInRoleAsync(user, "Patient"))
            {
                return RedirectToAction("PatientDashboard", "Appointment");
            }
            return RedirectToAction("Index", "Home");
        }

        // GET: Login
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            // Set return URL in ViewData
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        // POST: Login
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            // Set return URL in ViewData
            ViewData["ReturnUrl"] = returnUrl;

            // Validate model state
            if (!ModelState.IsValid) return View(model);

            // Find user by email
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                return View(model);
            }

            // Attempt password sign-in
            var result = await _signInManager.PasswordSignInAsync(user.UserName, model.Password, model.RememberMe, lockoutOnFailure: true);

            if (result.Succeeded)
            {
                // Log successful login
                _logger.LogInformation("User logged in: {UserId}", user.Id);
                if (await _userManager.IsInRoleAsync(user, "Doctor") && !user.HasChangedPassword)
                {
                    await _signInManager.SignInAsync(user, isPersistent: false);
                    return RedirectToAction(nameof(ChangePassword));
                }
                if (!user.TwoFactorEnabled)
                {
                    await _signInManager.SignInAsync(user, isPersistent: false);
                    return RedirectToAction(nameof(EnableTwoFactorAuthentication), new { userId = user.Id });
                }
                return RedirectToAction(nameof(LoginWith2fa), new { returnUrl, model.RememberMe });
            }

            // Handle 2FA requirement
            if (result.RequiresTwoFactor)
            {
                return RedirectToAction(nameof(LoginWith2fa), new { returnUrl, model.RememberMe });
            }

            // Handle locked out account
            if (result.IsLockedOut)
            {
                _logger.LogWarning("User account locked out: {UserId}", user.Id);
                return RedirectToAction(nameof(Lockout));
            }

            // Handle invalid login
            ModelState.AddModelError(string.Empty, "Invalid login attempt.");
            return View(model);
        }

        // POST: Logout
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            // Sign out user
            await _signInManager.SignOutAsync();
            _logger.LogInformation("User logged out.");
            return RedirectToAction("Index", "Home");
        }

        // GET: Lockout
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Lockout()
        {
            return View();
        }

        // GET: Forgot Password
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPassword()
        {
            // Log GET request
            _logger.LogInformation("ForgotPassword GET action called.");
            return View();
        }

        // POST: Forgot Password
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            // Validate model state
            if (!ModelState.IsValid)
            {
                _logger.LogWarning("Invalid ModelState for ForgotPassword POST: {Errors}",
                    string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
                return View(model);
            }

            // Find user by email
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                _logger.LogInformation("No user found with email: {Email}", model.Email);
                ViewData["DebugMessage"] = "No user found with this email (debug only).";
                return RedirectToAction(nameof(ForgotPasswordConfirmation));
            }

            // Check if email is confirmed
            if (!(await _userManager.IsEmailConfirmedAsync(user)))
            {
                _logger.LogInformation("User with email {Email} has not confirmed their email.", model.Email);
                ViewData["DebugMessage"] = "Email not confirmed (debug only).";
                return RedirectToAction(nameof(ForgotPasswordConfirmation));
            }

            // Generate password reset token
            var code = await _userManager.GeneratePasswordResetTokenAsync(user);
            _logger.LogInformation("Generated password reset token for user {UserId} with email {Email}.", user.Id, model.Email);

            // Generate callback URL for password reset
            var callbackUrl = Url.Action(
                nameof(ResetPassword),
                "Account",
                new { userId = user.Id, code = code },
                protocol: Request.Scheme);
            _logger.LogInformation("Generated callback URL: {CallbackUrl}", callbackUrl);

            // Send password reset email
            await _emailSender.SendEmailAsync(
                model.Email,
                "Reset Password",
                $"Please reset your password by clicking <a href='{callbackUrl}'>here</a>.");

            _logger.LogInformation("Password reset email sent to {Email}.", model.Email);
            return RedirectToAction(nameof(ForgotPasswordConfirmation));
        }

        // GET: Forgot Password Confirmation
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPasswordConfirmation()
        {
            return View();
        }

        // GET: Reset Password
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPassword(string code = null)
        {
            // Validate reset code
            if (code == null)
            {
                return BadRequest("A code must be supplied for password reset.");
            }
            var model = new ResetPasswordViewModel { Code = code };
            return View(model);
        }

        // POST: Reset Password
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            // Validate model state
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Find user by email
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                return RedirectToAction(nameof(ResetPasswordConfirmation));
            }

            // Attempt password reset
            var result = await _userManager.ResetPasswordAsync(user, model.Code, model.Password);
            if (result.Succeeded)
            {
                // Update password status
                user.HasChangedPassword = true;
                await _userManager.UpdateAsync(user);
                _logger.LogInformation("User {UserId} reset their password successfully.", user.Id);
                return RedirectToAction(nameof(ResetPasswordConfirmation));
            }

            // Handle errors
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }

        // GET: Reset Password Confirmation
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPasswordConfirmation()
        {
            return View();
        }

        // GET: Edit Profile (Patient Only)
        [HttpGet]
        [Authorize(Policy = "PatientOnly")]
        public async Task<IActionResult> EditProfile()
        {
            // Get current user
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                _logger.LogWarning("User not found for ID: {UserId}", _userManager.GetUserId(User));
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            // Create view model for profile editing
            var model = new PatientProfileViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                Phone = user.Phone
            };

            return View(model);
        }

        // POST: Edit Profile (Patient Only)
        [HttpPost]
        [Authorize(Policy = "PatientOnly")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProfile(PatientProfileViewModel model)
        {
            // Validate model state
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Get current user
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                _logger.LogWarning("User not found for ID: {UserId}", _userManager.GetUserId(User));
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            // Update user profile
            user.FullName = model.FullName;
            user.Email = model.Email;
            user.UserName = model.Email;
            user.Phone = model.Phone;

            // Save changes
            var result = await _userManager.UpdateAsync(user);
            if (result.Succeeded)
            {
                _logger.LogInformation("User {UserId} updated profile successfully.", user.Id);
                return RedirectToAction("PatientDashboard", "Appointment");
            }

            // Handle errors
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        // Format authenticator key for display
        private string FormatKey(string unformattedKey)
        {
            var result = new StringBuilder();
            int currentPosition = 0;
            while (currentPosition + 4 < unformattedKey.Length)
            {
                result.Append(unformattedKey.Substring(currentPosition, 4)).Append(" ");
                currentPosition += 4;
            }

            if (currentPosition < unformattedKey.Length)
            {
                result.Append(unformattedKey.Substring(currentPosition));
            }

            return result.ToString().ToLowerInvariant();
        }

        // Generate QR code URI for 2FA
        private string GenerateQrCodeUri(string email, string unformattedKey)
        {
            return string.Format(
                "otpauth://totp/{0}:{1}?secret={2}&issuer={0}&digits=6",
                Uri.EscapeDataString("DocLink"),
                Uri.EscapeDataString(email),
                unformattedKey);
        }

        // Redirect to local URL or home
        private IActionResult RedirectToLocal(string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Index", "Home");
        }
    }
}