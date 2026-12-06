using Microsoft.Extensions.Logging.Abstractions;
using WorkoutLogAPI.Data;
using WorkoutLogAPI.DTOs.Users;
using WorkoutLogAPI.Enums;
using WorkoutLogAPI.Exceptions;
using WorkoutLogAPI.Models;
using WorkoutLogAPI.Services;
using WorkoutLogAPI.Tests.TestHelpers;

namespace WorkoutLogAPI.Tests.Services;

public class ExerciseSettingsServiceTests
{
    private static (WorkoutDbContext context, ExerciseSettingsService service) CreateSut()
    {
        var context = InMemoryDbContextFactory.Create();
        var userSettingsService = new UserSettingsService(context, NullLogger<UserSettingsService>.Instance);
        var service = new ExerciseSettingsService(context, userSettingsService, NullLogger<ExerciseSettingsService>.Instance);
        return (context, service);
    }

    // Seeds the global UserSettings record that UpsertExerciseSettingsAsync compares against to
    // decide whether a field should be normalized to null (i.e. deferred to the global default).
    private static UserSettings SeedUserSettings(
        WorkoutDbContext context,
        string userId = "user-1",
        WeightUnit weightUnit = WeightUnit.Lbs,
        DistanceUnit distanceUnit = DistanceUnit.Meters,
        EffortRatingType effortType = EffortRatingType.Rpe,
        bool showOneRepMax = true)
    {
        var settings = new UserSettings
        {
            UserId = userId,
            WeightUnit = weightUnit,
            DistanceUnit = distanceUnit,
            EffortType = effortType,
            ShowOneRepMax = showOneRepMax
        };
        context.UserSettings.Add(settings);
        context.SaveChanges();
        return settings;
    }

    private static Exercise SeedExercise(
        WorkoutDbContext context, string name = "Bench Press", ExerciseType exerciseType = ExerciseType.Reps)
    {
        var exercise = new Exercise { Name = name, ExerciseType = exerciseType };
        context.Exercises.Add(exercise);
        context.SaveChanges();
        return exercise;
    }

    private static ExerciseSettings SampleSettings(string userId, int exerciseId) =>
        new()
        {
            UserId = userId,
            ExerciseId = exerciseId,
            WeightUnit = WeightUnit.Kg,
            DistanceUnit = null,
            EffortType = EffortRatingType.Rpe,
            ShowOneRepMax = true
        };

    [Fact]
    public async Task GetUserExerciseSettingsAsync_WhenSettingsExist_ReturnsThemWithExercisePopulated()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);
        context.ExerciseSettings.Add(SampleSettings("user-1", exercise.Id));
        await context.SaveChangesAsync();

        var result = await service.GetUserExerciseSettingsAsync("user-1");

        var settings = Assert.Single(result);
        Assert.Equal(exercise.Id, settings.ExerciseId);
        Assert.Equal(exercise.Name, settings.Exercise.Name);
    }

    [Fact]
    public async Task GetUserExerciseSettingsAsync_WhenNoSettingsExist_ReturnsEmptyList()
    {
        var (_, service) = CreateSut();

        var result = await service.GetUserExerciseSettingsAsync("user-1");

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetUserExerciseSettingsAsync_IgnoresOtherUsersSettings()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);
        context.ExerciseSettings.Add(SampleSettings("other-user", exercise.Id));
        await context.SaveChangesAsync();

        var result = await service.GetUserExerciseSettingsAsync("user-1");

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetExerciseSettingsByExerciseIdAsync_WhenSettingsExist_ReturnsThemWithExercisePopulated()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);
        context.ExerciseSettings.Add(SampleSettings("user-1", exercise.Id));
        await context.SaveChangesAsync();

        var result = await service.GetExerciseSettingsByExerciseIdAsync("user-1", exercise.Id);

        Assert.Equal(WeightUnit.Kg, result!.WeightUnit);
        Assert.Equal(exercise.Name, result.Exercise.Name);
    }

    [Fact]
    public async Task GetExerciseSettingsByExerciseIdAsync_WhenSettingsDoNotExist_ReturnsNull()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);

        var result = await service.GetExerciseSettingsByExerciseIdAsync("user-1", exercise.Id);

        Assert.Null(result);
    }

    [Fact]
    public async Task UpsertExerciseSettingsAsync_WhenSettingsDoNotExist_CreatesNewSettings()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);
        SeedUserSettings(context);

        // Values intentionally differ from the seeded global defaults (Lbs/Meters/Rpe/true) so this
        // test exercises creation mechanics without being entangled with normalization behavior,
        // which has its own dedicated tests below.
        var result = await service.UpsertExerciseSettingsAsync(
            "user-1", exercise.Id, new ExerciseSettingsRequest(WeightUnit.Kg, null, EffortRatingType.Rir, false));

        Assert.Equal(WeightUnit.Kg, result.WeightUnit);
        Assert.Equal(EffortRatingType.Rir, result.EffortType);
        Assert.False(result.ShowOneRepMax);
        Assert.Single(context.ExerciseSettings);
    }

    [Fact]
    public async Task UpsertExerciseSettingsAsync_WhenSettingsDoNotExist_PopulatesExerciseNavigationProperty()
    {
        // Regression guard: the newly created ExerciseSettings is returned directly rather than
        // re-queried, so the Exercise navigation property must be assigned explicitly.
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);
        SeedUserSettings(context);

        var result = await service.UpsertExerciseSettingsAsync(
            "user-1", exercise.Id, new ExerciseSettingsRequest(WeightUnit.Kg, null, EffortRatingType.Rir, false));

        Assert.NotNull(result.Exercise);
        Assert.Equal(exercise.Name, result.Exercise.Name);
    }

    [Fact]
    public async Task UpsertExerciseSettingsAsync_WhenSettingsExist_UpdatesExistingSettings()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);
        SeedUserSettings(context);
        context.ExerciseSettings.Add(SampleSettings("user-1", exercise.Id));
        await context.SaveChangesAsync();

        var result = await service.UpsertExerciseSettingsAsync(
            "user-1", exercise.Id, new ExerciseSettingsRequest(null, null, EffortRatingType.Rir, false));

        Assert.Null(result.WeightUnit);
        Assert.Equal(EffortRatingType.Rir, result.EffortType);
        Assert.False(result.ShowOneRepMax);
        Assert.Single(context.ExerciseSettings);
    }

    [Fact]
    public async Task UpsertExerciseSettingsAsync_WhenSettingsExist_PopulatesExerciseNavigationProperty()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);
        SeedUserSettings(context);
        context.ExerciseSettings.Add(SampleSettings("user-1", exercise.Id));
        await context.SaveChangesAsync();

        var result = await service.UpsertExerciseSettingsAsync(
            "user-1", exercise.Id, new ExerciseSettingsRequest(null, null, EffortRatingType.Rir, false));

        Assert.NotNull(result.Exercise);
        Assert.Equal(exercise.Name, result.Exercise.Name);
    }

    [Fact]
    public async Task UpsertExerciseSettingsAsync_WhenExerciseDoesNotExist_ThrowsKeyNotFoundException()
    {
        var (_, service) = CreateSut();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => service.UpsertExerciseSettingsAsync(
                "user-1", 999, new ExerciseSettingsRequest(WeightUnit.Kg, null, EffortRatingType.Rpe, true)));
    }

    [Fact]
    public async Task UpsertExerciseSettingsAsync_WithWeightUnitOnCardioExercise_ThrowsFieldValidationException()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context, exerciseType: ExerciseType.Cardio);

        var ex = await Assert.ThrowsAsync<FieldValidationException>(
            () => service.UpsertExerciseSettingsAsync(
                "user-1", exercise.Id, new ExerciseSettingsRequest(WeightUnit.Kg, null, null, null)));

        Assert.Contains(
            $"Exercise '{exercise.Name}' is of type 'Cardio' and should not have a weight unit specified.",
            ex.Errors[exercise.Id.ToString()]);
    }

    [Fact]
    public async Task UpsertExerciseSettingsAsync_WithShowOneRepMaxTrueOnCardioExercise_ThrowsFieldValidationException()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context, exerciseType: ExerciseType.Cardio);

        var ex = await Assert.ThrowsAsync<FieldValidationException>(
            () => service.UpsertExerciseSettingsAsync(
                "user-1", exercise.Id, new ExerciseSettingsRequest(null, null, null, true)));

        Assert.Contains(
            $"Exercise '{exercise.Name}' is of type 'Cardio' and should not have ShowOneRepMax set to true.",
            ex.Errors[exercise.Id.ToString()]);
    }

    [Fact]
    public async Task UpsertExerciseSettingsAsync_WithRirEffortTypeOnTimeExercise_ThrowsFieldValidationException()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context, exerciseType: ExerciseType.Time);

        var ex = await Assert.ThrowsAsync<FieldValidationException>(
            () => service.UpsertExerciseSettingsAsync(
                "user-1", exercise.Id, new ExerciseSettingsRequest(null, null, EffortRatingType.Rir, null)));

        Assert.Contains(
            $"Exercise '{exercise.Name}' is of type 'Time' and should not use an RIR effort rating.",
            ex.Errors[exercise.Id.ToString()]);
    }

    [Fact]
    public async Task UpsertExerciseSettingsAsync_WithValidOverridesForRepsExercise_DoesNotThrow()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);
        SeedUserSettings(context);

        var result = await service.UpsertExerciseSettingsAsync(
            "user-1", exercise.Id, new ExerciseSettingsRequest(WeightUnit.Kg, null, EffortRatingType.Rpe, true));

        Assert.Equal(WeightUnit.Kg, result.WeightUnit);
    }

    [Fact]
    public async Task UpsertExerciseSettingsAsync_WhenCreatingSettingsThatAllMatchGlobalDefaults_ThrowsFieldValidationException()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);
        SeedUserSettings(
            context, weightUnit: WeightUnit.Lbs, effortType: EffortRatingType.Rpe, showOneRepMax: true);

        // Every field in the request matches the user's current global defaults, so none of them
        // represent a genuine per-exercise override. There is nothing to create, so this should
        // fail rather than silently insert an all-null row.
        var ex = await Assert.ThrowsAsync<FieldValidationException>(
            () => service.UpsertExerciseSettingsAsync(
                "user-1", exercise.Id, new ExerciseSettingsRequest(WeightUnit.Lbs, null, EffortRatingType.Rpe, true)));

        Assert.Contains(
            "At least one setting must differ from the user's default settings to create an override.",
            ex.Errors["settingsRequest"]);
        Assert.Empty(context.ExerciseSettings);
    }

    [Fact]
    public async Task UpsertExerciseSettingsAsync_WhenOnlySomeFieldsMatchGlobalDefaults_NormalizesOnlyMatchingFields()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);
        SeedUserSettings(
            context, weightUnit: WeightUnit.Lbs, effortType: EffortRatingType.Rpe, showOneRepMax: true);

        // WeightUnit genuinely differs from the global default and should be preserved as an
        // override, while EffortType and ShowOneRepMax match the default and should be nulled.
        var result = await service.UpsertExerciseSettingsAsync(
            "user-1", exercise.Id, new ExerciseSettingsRequest(WeightUnit.Kg, null, EffortRatingType.Rpe, true));

        Assert.Equal(WeightUnit.Kg, result.WeightUnit);
        Assert.Null(result.EffortType);
        Assert.Null(result.ShowOneRepMax);
    }

    [Fact]
    public async Task UpsertExerciseSettingsAsync_WhenUpdatingExistingSettingsToMatchGlobalDefaults_DeletesSettingsAndReturnsNull()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);
        SeedUserSettings(
            context, weightUnit: WeightUnit.Lbs, effortType: EffortRatingType.Rpe, showOneRepMax: true);
        context.ExerciseSettings.Add(SampleSettings("user-1", exercise.Id));
        await context.SaveChangesAsync();

        // The user is reverting every previously-set override back to the global default,
        // leaving nothing to override, so the row should be deleted rather than stored all-null.
        var result = await service.UpsertExerciseSettingsAsync(
            "user-1", exercise.Id, new ExerciseSettingsRequest(WeightUnit.Lbs, null, EffortRatingType.Rpe, true));

        Assert.Null(result);
        Assert.Empty(context.ExerciseSettings);
    }

    [Fact]
    public async Task DeleteExerciseSettingsAsync_WhenSettingsExist_RemovesThem()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);
        context.ExerciseSettings.Add(SampleSettings("user-1", exercise.Id));
        await context.SaveChangesAsync();

        await service.DeleteExerciseSettingsAsync("user-1", exercise.Id);

        Assert.Empty(context.ExerciseSettings);
    }

    [Fact]
    public async Task DeleteExerciseSettingsAsync_WhenSettingsDoNotExist_ThrowsKeyNotFoundException()
    {
        var (context, service) = CreateSut();
        var exercise = SeedExercise(context);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => service.DeleteExerciseSettingsAsync("user-1", exercise.Id));
    }
}
