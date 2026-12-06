namespace WorkoutLogAPI.Exceptions;

public class FieldValidationException : Exception
{
    public Dictionary<string, List<string>> Errors { get; }
    
    public FieldValidationException(Dictionary<string, List<string>> errors)
        : base("Field validation failed")
    {
        Errors = errors;
    }
}