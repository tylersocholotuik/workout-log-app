using System.ComponentModel.DataAnnotations;
using WorkoutLogAPI.Models;
using WorkoutLogAPI.Enums;

namespace WorkoutLogAPI.DTOs.Users;

public record ExerciseSettingsRequest(
    [param: EnumDataType(typeof(WeightUnit), ErrorMessage = "Invalid weight unit.")]
    WeightUnit? WeightUnit,
    [param: EnumDataType(typeof(DistanceUnit), ErrorMessage = "Invalid distance unit.")]
    DistanceUnit? DistanceUnit,
    [param: EnumDataType(typeof(EffortRatingType), ErrorMessage = "Invalid effort rating type.")]
    EffortRatingType? EffortType,
    bool? ShowOneRepMax
);