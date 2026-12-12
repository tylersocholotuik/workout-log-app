using WorkoutLogAPI.Data;
using WorkoutLogAPI.DTOs.Users;
using WorkoutLogAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace WorkoutLogAPI.Services;

public class UserSettingsService(WorkoutDbContext dbContext)
{
    public async Task<UserSettings> GetUserSettingsByUserIdAsync(string userId)
    {
        var settings = await dbContext.UserSettings.FirstOrDefaultAsync(us => us.UserId == userId);

        if (settings == null)
        {
            throw new KeyNotFoundException("User settings for this user ID were not found.");
        }

        return settings;
    }

    public async Task<UserSettings> UpdateUserSettingsAsync(string userId, PatchUserSettingsDto dto)
    {
        var settings = await GetUserSettingsByUserIdAsync(userId);

        // Update only the properties that are provided in the DTO
        if (dto.Theme is { } theme) settings.Theme = theme;
        if (dto.WeightUnit is { } weightUnit) settings.WeightUnit = weightUnit;
        if (dto.DistanceUnit is { } distanceUnit) settings.DistanceUnit = distanceUnit;
        if (dto.EffortType is { } effortType) settings.EffortType = effortType;
        if (dto.ShowOneRepMax is { } showOneRepMax) settings.ShowOneRepMax = showOneRepMax;

        await dbContext.SaveChangesAsync();

        return settings;
    }
}
