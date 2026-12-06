using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace WorkoutLogAPI.Extensions;

public static class ModelStateDictionaryExtensions
{
    // Converts per-field error lists into a
    // ModelStateDictionary so ValidationProblem() can return them in the same
    // { title, errors: { field: string[] } } shape as automatic model-binding
    // validation failures, which the frontend already knows how to parse.
    public static ModelStateDictionary ToModelState(this Dictionary<string, List<string>> errors)
    {
        var modelState = new ModelStateDictionary();

        foreach (var (key, messages) in errors)
        {
            foreach (var message in messages)
            {
                modelState.AddModelError(key, message);
            }
        }

        return modelState;
    }
}