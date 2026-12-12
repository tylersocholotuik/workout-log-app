using WorkoutLogAPI.Models;
using WorkoutLogAPI.Data;
using WorkoutLogAPI.Exceptions;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace WorkoutLogAPI.Services;

public class AuthService(
    IConfiguration configuration,
    ILogger<AuthService> logger,
    WorkoutDbContext context,
    EmailService emailService,
    UserService userService)
{
    public async Task<User> CreateUserAsync(string email, string firstName, string lastName, string? displayName, string password)
    {
        var existingUser = await context.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (existingUser != null)
        {
            throw new ConflictException("A user with this email already exists");
        }

        var passwordHash = BCrypt.Net.BCrypt.HashPassword(password);

        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            DisplayName = displayName,
            PasswordHash = passwordHash,
            FailedLoginAttempts = 0,
            IsLocked = false,
            IsAdmin = false,
            CreatedAt = DateTime.UtcNow
        };
        
        // Create default user settings for the new user
        var userSettings = new UserSettings
        {
            UserId = user.Id
        };

        context.Users.Add(user);
        context.UserSettings.Add(userSettings);

        await context.SaveChangesAsync();

        return user;
    }

    public async Task<User> AuthenticateUserAsync(string email, string password)
    {
        User user;
        try
        {
            user = await userService.GetUserByEmailAsync(email);
        }
        catch (KeyNotFoundException)
        {
            // Deliberately reuse the same generic message as a wrong password below, so the
            // response doesn't reveal whether the email is registered (prevents account enumeration).
            throw new InvalidOperationException("Invalid email or password");
        }
        
        if (user.IsLocked)
        {
            logger.LogWarning("Login attempt for locked account: {Email}", email);
            throw new InvalidOperationException("Your account is locked due to multiple failed login attempts. Please reset your password or contact support.");
        }
        
        var isPasswordValid = BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);
        if (!isPasswordValid)
        {
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= 5)
            {
                user.IsLocked = true;
                logger.LogWarning("Account locked due to too many failed login attempts: {Email}", user.Email);
            }

            await context.SaveChangesAsync();

            throw new InvalidOperationException("Invalid email or password");
        }

        user.FailedLoginAttempts = 0;
        user.LastLoginAt = DateTime.UtcNow;

        await context.SaveChangesAsync();

        return user;
    }
    
    public async Task GenerateAndSendPasswordResetTokenAsync(string email)
    {
        User user;
        try
        {
            user = await userService.GetUserByEmailAsync(email);
        }
        catch (KeyNotFoundException)
        {
            // Don't throw an error message here to avoid revealing whether the email is registered or not.
            logger.LogInformation("Password reset requested for an unregistered email");
            return;
        }

        var userFullName = $"{user.FirstName} {user.LastName}";

        // Remove all existing password reset tokens for this user to ensure only one valid token exists at a time
        var existingTokens = await context.PasswordResetTokens
            .Where(t => t.UserId == user.Id)
            .ToListAsync();

        if (existingTokens.Count > 0)
        {
            context.PasswordResetTokens.RemoveRange(existingTokens);
        }

        // Generate a secure random token
        var resetToken = GenerateSecureToken();

        // Hash the token before storing it in the database
        var resetTokenHash = HashToken(resetToken);

        // Get the token expiration time from configuration (default to 15 minutes if not set)
        var expirationMinutes = configuration.GetValue("PasswordReset:TokenExpirationInMinutes", 15);

        var passwordResetToken = new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = resetTokenHash,
            ExpiresAt = DateTime.UtcNow.AddMinutes(expirationMinutes)
        };

        context.PasswordResetTokens.Add(passwordResetToken);

        await context.SaveChangesAsync();

        // Send the password reset email (EmailService logs its own failures and rethrows)
        await emailService.SendPasswordResetEmailAsync(email, userFullName, resetToken, expirationMinutes);
    }

    public async Task ResetPasswordAsync(string newPassword, string token)
    {
        var tokenHash = HashToken(token);
        
        var passwordResetToken = await context.PasswordResetTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash && t.ExpiresAt > DateTime.UtcNow);

        if (passwordResetToken == null)
        {
            throw new InvalidOperationException("Invalid or expired password reset token.");
        }
        
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        
        await userService.UpdatePasswordAsync(passwordResetToken.UserId, passwordHash);
        
        // Remove the used token from the database
        context.PasswordResetTokens.Remove(passwordResetToken);

        await context.SaveChangesAsync();

        // Send a best-effort confirmation email about the password change - don't throw if it
        // fails, so a delivery problem doesn't fail the password reset itself.
        try 
        {
            var user = await userService.GetUserByIdAsync(passwordResetToken.UserId);
            var userFullName = $"{user.FirstName} {user.LastName}";
            await emailService.SendPasswordResetConfirmationEmailAsync(user.Email, userFullName);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error sending password reset confirmation email for user ID {UserId}: {Message}", passwordResetToken.UserId, ex.Message);
        }
    }
    
    private static string GenerateSecureToken(int length = 32)
    {
        // Generate a secure random token of the specified length (default is 32 bytes)
        var tokenBytes = new byte[length];
        
        // Use a cryptographically secure random number generator
        RandomNumberGenerator.Fill(tokenBytes);
        
        // Convert the byte array to a URL-safe Base64 string
        return WebEncoders.Base64UrlEncode(tokenBytes);
    }

    private static string HashToken(string token)
    {
        var tokenBytes = Encoding.UTF8.GetBytes(token);
        var hashBytes = SHA256.HashData(tokenBytes);
        
        return Convert.ToHexString(hashBytes);
    }
    
}
