using WorkoutLogAPI.Data;
using WorkoutLogAPI.Exceptions;
using WorkoutLogAPI.Models;
using WorkoutLogAPI.DTOs.Users;
using WorkoutLogAPI.Validation;
using Microsoft.EntityFrameworkCore;

namespace WorkoutLogAPI.Services;

public class ExerciseSettingsService
{
    private readonly WorkoutDbContext _context;
    private readonly UserSettingsService _userSettingsService;
    private readonly ILogger<ExerciseSettingsService> _logger;

    public ExerciseSettingsService(WorkoutDbContext context, UserSettingsService userSettingsService, ILogger<ExerciseSettingsService> logger)
    {
        _context = context;
        _userSettingsService = userSettingsService;
        _logger = logger;
    }

    public async Task<List<ExerciseSettings>> GetUserExerciseSettingsAsync(string userId)
    {
        try
        {
            return await _context.ExerciseSettings
                .Include(es => es.Exercise)
                .Where(es => es.UserId == userId)
                .ToListAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving exercise settings for user ID {UserId}: {Message}", userId, ex.Message);
            throw;
        }
    }

    // Returns null when the user has no override for this exercise
    public async Task<ExerciseSettings?> GetExerciseSettingsByExerciseIdAsync(string userId, int exerciseId)
    {
        try
        {
            return await _context.ExerciseSettings
                .Include(es => es.Exercise)
                .Where(es => es.UserId == userId && es.ExerciseId == exerciseId)
                .FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving exercise settings for user ID {UserId} and exercise ID {ExerciseId}: {Message}", userId, exerciseId, ex.Message);
            throw;
        }
    }
    
    public async Task<ExerciseSettings?> UpsertExerciseSettingsAsync(string userId, int exerciseId, ExerciseSettingsRequest settingsRequest)
    {
        Exercise? exercise;
        
        try
        {
            exercise = await _context.Exercises.Where(e => e.Id == exerciseId).FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving exercise with ID {ExerciseId}: {Message}", exerciseId, ex.Message);
            throw;
        }
        
        if (exercise == null)
        {
            _logger.LogWarning("Exercise with ID {ExerciseId} not found.", exerciseId);
            throw new KeyNotFoundException("Exercise with this ID was not found.");
        }

        var errors = new Dictionary<string, List<string>>();

        ExerciseCompatibilityValidator.ValidateExclusions(
            errors,
            exerciseId.ToString(),
            exercise.Name,
            exercise.ExerciseType,
            settingsRequest.WeightUnit,
            settingsRequest.DistanceUnit,
            settingsRequest.EffortType,
            settingsRequest.ShowOneRepMax);

        if (errors.Count > 0)
        {
            _logger.LogWarning("Validation failed for exercise settings for user ID {UserId} and exercise ID {ExerciseId}: {Errors}", userId, exerciseId, errors);
            throw new FieldValidationException(errors);
        }

        UserSettings userSettings;

        try
        {
            userSettings = await _userSettingsService.GetUserSettingsByUserIdAsync(userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving user settings for user ID {UserId}: {Message}", userId, ex.Message);
            throw;
        }
        
        // Do not override the user's default settings if they are the same as the user's current settings
        // The ExerciseCard "Save as default for this exercise" button sends all settings, even if they are the same as the user's default settings,
        // so we need to normalize the request to avoid unnecessary overrides
        var normalizedRequest = settingsRequest with
        {
            WeightUnit = settingsRequest.WeightUnit == userSettings.WeightUnit 
                ? null 
                : settingsRequest.WeightUnit,
            DistanceUnit = settingsRequest.DistanceUnit == userSettings.DistanceUnit
                ? null
                : settingsRequest.DistanceUnit,
            EffortType = settingsRequest.EffortType == userSettings.EffortType
                ? null
                : settingsRequest.EffortType,
            ShowOneRepMax = settingsRequest.ShowOneRepMax == userSettings.ShowOneRepMax
                ? null
                : settingsRequest.ShowOneRepMax
        };

        try
        {
            var settings = await _context.ExerciseSettings
                .Where(es => es.UserId == userId && es.ExerciseId == exerciseId)
                .FirstOrDefaultAsync();
            
            var shouldDelete = normalizedRequest.WeightUnit == null &&
                           normalizedRequest.DistanceUnit == null &&
                           normalizedRequest.EffortType == null &&
                           normalizedRequest.ShowOneRepMax == null;

            if (settings == null)
            {
                // In add mode, simply return an error if the user tries to create an override that is identical to their default settings
                if (shouldDelete)
                {
                    errors.Add(nameof(settingsRequest), ["At least one setting must differ from the user's default settings to create an override."]);
                    _logger.LogWarning("Validation failed for exercise settings for user ID {UserId} and exercise ID {ExerciseId}: {Errors}", userId, exerciseId, errors);
                    throw new FieldValidationException(errors);
                }
                
                settings = new ExerciseSettings
                {
                    UserId = userId,
                    ExerciseId = exerciseId,
                    WeightUnit = normalizedRequest.WeightUnit,
                    DistanceUnit = normalizedRequest.DistanceUnit,
                    EffortType = normalizedRequest.EffortType,
                    ShowOneRepMax = normalizedRequest.ShowOneRepMax
                };

                _context.ExerciseSettings.Add(settings);
            }
            else if (shouldDelete)
            {
                // In Edit mode, if the user has an existing override and they try to set all settings to their default values,
                // delete the override
                _context.ExerciseSettings.Remove(settings);
                await _context.SaveChangesAsync();
                return null;
            }
            else
            {
                settings.WeightUnit = normalizedRequest.WeightUnit;
                settings.DistanceUnit = normalizedRequest.DistanceUnit;
                settings.EffortType = normalizedRequest.EffortType;
                settings.ShowOneRepMax = normalizedRequest.ShowOneRepMax;
            }
            
            settings.Exercise = exercise;

            await _context.SaveChangesAsync();

            return settings;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating exercise settings for user ID {UserId} and exercise ID {ExerciseId}: {Message}", userId, exerciseId, ex.Message);
            throw;
        }
    }

    public async Task DeleteExerciseSettingsAsync(string userId, int exerciseId)
    {
        var settings = await GetExerciseSettingsByExerciseIdAsync(userId, exerciseId);

        if (settings == null)
        {
            _logger.LogWarning("Exercise settings for user ID {UserId} and exercise ID {ExerciseId} not found.", userId, exerciseId);
            throw new KeyNotFoundException("Exercise settings for this user ID and exercise ID were not found.");
        }

        try
        {
            _context.ExerciseSettings.Remove(settings);
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting exercise settings for user ID {UserId} and exercise ID {ExerciseId}: {Message}", userId, exerciseId, ex.Message);
            throw;
        }
    }
}