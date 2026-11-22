using WorkoutLogAPI.Enums;

namespace WorkoutLogAPI.Validation;

public static class ExerciseCompatibilityValidator
{
    public static void ValidateRequiredUnits(
        Dictionary<string, List<string>> errors,
        string exerciseKey,
        string exerciseName,
        ExerciseType exerciseType,
        WeightUnit? weightUnit,
        DistanceUnit? distanceUnit)
    {
        if (weightUnit == null && distanceUnit == null)
        {
            errors.AddError(exerciseKey,
                $"Exercise '{exerciseName}' must have either a weight unit or a distance unit specified.");
        }
                
        if (exerciseType == ExerciseType.Distance && (weightUnit == null || distanceUnit == null))
        {
            errors.AddError(exerciseKey,
                $"Exercise '{exerciseName}' is of type 'Distance' and must have both a weight unit and a distance unit specified.");
        }
    }
    
    public static void ValidateExclusions(
        Dictionary<string, List<string>> errors,
        string exerciseKey,
        string exerciseName,
        ExerciseType exerciseType,
        WeightUnit? weightUnit,
        DistanceUnit? distanceUnit,
        EffortRatingType? effortType,
        bool? showOneRepMax)
    
    {
        if ((exerciseType == ExerciseType.Reps || exerciseType == ExerciseType.Time) &&
            distanceUnit != null)
        {
            errors.AddError(exerciseKey,
                $"Exercise '{exerciseName}' is of type '{exerciseType}' and should not have a distance unit specified.");
        }

        if (exerciseType == ExerciseType.Cardio && weightUnit != null)
        {
            errors.AddError(exerciseKey,
                $"Exercise '{exerciseName}' is of type 'Cardio' and should not have a weight unit specified.");
        }
                
        if ((exerciseType == ExerciseType.Time || exerciseType == ExerciseType.Cardio ||
             exerciseType == ExerciseType.Distance) &&
            effortType == EffortRatingType.Rir)
        {
            errors.AddError(exerciseKey,
                $"Exercise '{exerciseName}' is of type '{exerciseType}' and should not use an RIR effort rating.");
        }
        
        if (exerciseType != ExerciseType.Reps && showOneRepMax == true)
        {
            errors.AddError(exerciseKey,
                $"Exercise '{exerciseName}' is of type '{exerciseType}' and should not have ShowOneRepMax set to true.");
        }
    }
}