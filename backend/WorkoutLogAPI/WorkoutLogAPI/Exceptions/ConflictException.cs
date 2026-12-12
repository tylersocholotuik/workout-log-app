namespace WorkoutLogAPI.Exceptions;

// Thrown when an operation would conflict with existing state
// Maps to 409 Conflict in GlobalExceptionHandler.
public class ConflictException : InvalidOperationException
{
    public ConflictException(string message) : base(message)
    {
    }
}
