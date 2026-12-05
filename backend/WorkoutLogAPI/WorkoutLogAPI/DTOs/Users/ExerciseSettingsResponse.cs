using WorkoutLogAPI.Models;
using WorkoutLogAPI.Enums;

namespace WorkoutLogAPI.DTOs.Users;

public record ExerciseSettingsResponse(
    int ExerciseId,
    string ExerciseName,
    ExerciseType ExerciseType,
    WeightUnit? WeightUnit,
    DistanceUnit? DistanceUnit,
    EffortRatingType? EffortType,
    bool? ShowOneRepMax
)
{
    public static ExerciseSettingsResponse FromExerciseSettings(ExerciseSettings settings) =>
        new(settings.ExerciseId, settings.Exercise.Name, settings.Exercise.ExerciseType, settings.WeightUnit, settings.DistanceUnit,
            settings.EffortType, settings.ShowOneRepMax);
}