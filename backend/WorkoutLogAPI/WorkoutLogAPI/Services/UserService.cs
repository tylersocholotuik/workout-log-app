using WorkoutLogAPI.Data;
using WorkoutLogAPI.DTOs.Users;
using WorkoutLogAPI.Exceptions;
using WorkoutLogAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace WorkoutLogAPI.Services;

public class UserService(WorkoutDbContext context, EmailService emailService, ILogger<UserService> logger)
{
    public async Task<User> GetUserByEmailAsync(string email)
    {
        var user = await context.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user == null)
        {
            // A missing user is an expected outcome for callers like the forgot-password
            // flow, not a failure
            throw new KeyNotFoundException("A user with this email was not found.");
        }

        return user;
    }

    public async Task<User> GetUserByIdAsync(string userId)
    {
        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null)
        {
            throw new KeyNotFoundException("A user with this ID was not found.");
        }

        return user;
    }

    public async Task<User> UpdateUserAsync(string userId, PatchUserDto dto)
    {
        var user = await GetUserByIdAsync(userId);

        // Update only the properties that are provided in the DTO
        if (dto.Email is { } email)
        {
            var emailExists = await context.Users.AnyAsync(u => u.Email == email && u.Id != userId);

            if (emailExists)
            {
                throw new ConflictException("A user with this email already exists");
            }

            // Capture the original email before any changes for potential email change confirmation
            var originalEmail = user.Email;

            if (email != originalEmail)
            {
                user.Email = email;
                user.IsEmailVerified = false;

                // Send a confirmation email about the email change.
                // Do not throw an exception here to avoid interrupting the update process.
                try
                {
                    var userFullName = $"{user.FirstName} {user.LastName}";
                    await emailService.SendEmailChangeConfirmationAsync(originalEmail, email, userFullName);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error sending email change confirmation to original email {OriginalEmail}: {Message}", originalEmail, ex.Message);
                }
            }
        }

        if (dto.FirstName is { } firstName) user.FirstName = firstName;
        if (dto.LastName is { } lastName) user.LastName = lastName;
        if (dto.DisplayName is { } displayName) user.DisplayName = displayName;

        await context.SaveChangesAsync();

        return user;
    }

    public async Task UpdatePasswordAsync(string userId, string newPasswordHash)
    {
        var user = await GetUserByIdAsync(userId);

        user.PasswordHash = newPasswordHash;
        user.PasswordChangedAt = DateTime.UtcNow;
        user.FailedLoginAttempts = 0; // Reset failed login attempts on password change
        user.IsLocked = false; // Unlock the account on password change

        context.Users.Update(user);

        await context.SaveChangesAsync();
    }

    // Separate method for an authenticated user to change their password, which includes verifying the current password.
    // This is different from UpdatePasswordAsync, which is used for password resets and does not require the current password.
    // Failed login attempts and account lockout do not apply here, as the user is already authenticated.
    public async Task ChangePasswordAsync(string userId, string currentPassword, string newPassword)
    {
        var user = await GetUserByIdAsync(userId);

        if (!BCrypt.Net.BCrypt.Verify(currentPassword, user.PasswordHash))
        {
            throw new InvalidOperationException("Current password is incorrect");
        }

        var newPasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        user.PasswordHash = newPasswordHash;
        user.PasswordChangedAt = DateTime.UtcNow;

        await context.SaveChangesAsync();

        // Send a confirmation email about the password change
        // Do not throw an exception if the email fails to send so that the password change process is not interrupted.
        try
        {
            var userFullName = $"{user.FirstName} {user.LastName}";
            await emailService.SendPasswordChangeConfirmationEmailAsync(user.Email, userFullName);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error sending password change confirmation email to user ID {UserId}: {Message}", userId, ex.Message);
        }
    }
}
