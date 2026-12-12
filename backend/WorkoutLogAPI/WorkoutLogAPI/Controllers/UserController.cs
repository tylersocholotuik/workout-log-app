using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkoutLogAPI.DTOs.Users;
using WorkoutLogAPI.Extensions;
using WorkoutLogAPI.Services;

namespace WorkoutLogAPI.Controllers;

[Authorize]
[ApiController]
[Route("api/users/me")]
public class UserController(
    UserService userService,
    UserSettingsService userSettingsService,
    ExerciseSettingsService exerciseSettingsService) : ControllerBase
{
    private string UserId => this.GetUserId();

    [HttpGet]
    public async Task<ActionResult<UserDto>> Me()
    {
        var user = await userService.GetUserByIdAsync(UserId);
        return Ok(UserDto.FromUser(user));
    }

    [HttpGet("settings")]
    public async Task<ActionResult<UserSettingsDto>> GetMySettings()
    {
        var settings = await userSettingsService.GetUserSettingsByUserIdAsync(UserId);
        return Ok(UserSettingsDto.FromUserSettings(settings));
    }

    [HttpGet("settings/exercises")]
    public async Task<ActionResult<List<ExerciseSettingsResponse>>> GetMyExerciseSettings()
    {
        var exerciseSettings = await exerciseSettingsService.GetUserExerciseSettingsAsync(UserId);
        var exerciseSettingsResponses = exerciseSettings
            .Select(ExerciseSettingsResponse.FromExerciseSettings)
            .ToList();
        return Ok(exerciseSettingsResponses);
    }

    [HttpGet("settings/exercises/{exerciseId:int}")]
    public async Task<ActionResult<ExerciseSettingsResponse?>> GetMyExerciseSettingsByExerciseId(int exerciseId)
    {
        var exerciseSettings = await exerciseSettingsService.GetExerciseSettingsByExerciseIdAsync(UserId, exerciseId);
        var response = exerciseSettings == null ? null : ExerciseSettingsResponse.FromExerciseSettings(exerciseSettings);

        // No override is a routine outcome (not every exercise has one), so return 200 with a
        // literal JSON null body rather than 404 - callers resolve defaults on every exercise
        // add/change. Ok(null) would be collapsed into 204 by the default output formatter, so
        // JsonResult is used instead to force a real 200 with a null body.
        return new JsonResult(response) { StatusCode = 200 };
    }

    [HttpPatch]
    public async Task<ActionResult<UserDto>> UpdateMyInfo([FromBody] PatchUserDto patchDto)
    {
        var updatedUser = await userService.UpdateUserAsync(UserId, patchDto);
        return Ok(UserDto.FromUser(updatedUser));
    }

    [HttpPatch("settings")]
    public async Task<ActionResult<UserSettingsDto>> UpdateMySettings([FromBody] PatchUserSettingsDto patchDto)
    {
        var updatedSettings = await userSettingsService.UpdateUserSettingsAsync(UserId, patchDto);
        return Ok(UserSettingsDto.FromUserSettings(updatedSettings));
    }

    [HttpPut("settings/exercises/{exerciseId:int}")]
    public async Task<ActionResult<ExerciseSettingsResponse>> AddOrUpdateMyExerciseSettings(
        int exerciseId, [FromBody] ExerciseSettingsRequest settingsRequest)
    {
        var exerciseSettings = await exerciseSettingsService.UpsertExerciseSettingsAsync(UserId, exerciseId, settingsRequest);

        // UpsertExerciseSettingsAsync returns null if the settings were deleted
        // (i.e., the user set all settings to their default values)
        if (exerciseSettings == null)
        {
            return NoContent();
        }

        return Ok(ExerciseSettingsResponse.FromExerciseSettings(exerciseSettings));
    }

    [HttpDelete("settings/exercises/{exerciseId:int}")]
    public async Task<ActionResult> DeleteMyExerciseSettingsByExerciseId(int exerciseId)
    {
        await exerciseSettingsService.DeleteExerciseSettingsAsync(UserId, exerciseId);
        return NoContent();
    }
}
