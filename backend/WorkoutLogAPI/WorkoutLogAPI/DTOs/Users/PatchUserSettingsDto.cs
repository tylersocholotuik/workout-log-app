using System.ComponentModel.DataAnnotations;
using WorkoutLogAPI.Enums;

namespace WorkoutLogAPI.DTOs.Users;

// All properties are nullable: null means "leave this field unchanged" (JSON merge
// patch semantics), as opposed to UserSettingsDto, whose fields are always populated.
public record PatchUserSettingsDto(
    [param: EnumDataType(typeof(Theme), ErrorMessage = "Invalid theme.")]
    Theme? Theme,
    [param: EnumDataType(typeof(WeightUnit), ErrorMessage = "Invalid weight unit.")]
    WeightUnit? WeightUnit,
    [param: EnumDataType(typeof(DistanceUnit), ErrorMessage = "Invalid distance unit.")]
    DistanceUnit? DistanceUnit,
    [param: EnumDataType(typeof(EffortRatingType), ErrorMessage = "Invalid effort rating type.")]
    EffortRatingType? EffortType,
    bool? ShowOneRepMax
);
