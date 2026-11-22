namespace WorkoutLogAPI.Validation;

public static class ValidationErrorExtensions
{
    public static void AddError(this Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out  var messages))
        {
            messages = [];
            errors[key] = messages;
        }
        
        messages.Add(message);
    }
}