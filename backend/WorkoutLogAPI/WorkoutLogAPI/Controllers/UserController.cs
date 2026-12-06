using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkoutLogAPI.DTOs.Users;
using WorkoutLogAPI.Extensions;
using WorkoutLogAPI.Services;
using WorkoutLogAPI.Exceptions;

namespace WorkoutLogAPI.Controllers;

[Authorize]
[ApiController]
[Route("api/users/me")]
public class UserController : ControllerBase
{
    private readonly UserService _userService;
    private readonly UserSettingsService _userSettingsService;
    private readonly ExerciseSettingsService _exerciseSettingsService;
    private readonly ILogger<UserController> _logger;
    
    private string UserId => this.GetUserId();

    public UserController(
        UserService userService, 
        UserSettingsService userSettingsService,
        ExerciseSettingsService exerciseSettingsService,
        ILogger<UserController> logger)
    {
        _userService = userService;
        _userSettingsService = userSettingsService;
        _exerciseSettingsService = exerciseSettingsService;
        _logger = logger;
    }
    
    [HttpGet]
    public async Task<ActionResult<UserDto>> Me()
    {
        try
        {
            var user = await _userService.GetUserByIdAsync(UserId);
            return Ok(UserDto.FromUser(user));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (Exception)
        {
            return StatusCode(500, new { error = "An error occurred while retrieving user info" });
        }
    }
    
    [HttpGet("settings")]
    public async Task<ActionResult<UserSettingsDto>> GetMySettings()
    {
        try
        {
            var settings = await _userSettingsService.GetUserSettingsByUserIdAsync(UserId);
            return Ok(UserSettingsDto.FromUserSettings(settings));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (Exception)
        {
            return StatusCode(500, new { error = "An error occurred while retrieving user settings" });
        }
    }

    [HttpGet("settings/exercises")]
    public async Task<ActionResult<List<ExerciseSettingsResponse>>> GetMyExerciseSettings()
    {
        try
        {
            var exerciseSettings = await _exerciseSettingsService.GetUserExerciseSettingsAsync(UserId);
            var exerciseSettingsResponses = exerciseSettings
                .Select(ExerciseSettingsResponse.FromExerciseSettings)
                .ToList();
            return Ok(exerciseSettingsResponses);
        }
        catch (Exception)
        {
            return StatusCode(500, new { error = "An error occurred while retrieving exercise settings" });
        }
    }

    [HttpGet("settings/exercises/{exerciseId:int}")]
    public async Task<ActionResult<ExerciseSettingsResponse?>> GetMyExerciseSettingsByExerciseId(int exerciseId)
    {
        try
        {
            var exerciseSettings = await _exerciseSettingsService.GetExerciseSettingsByExerciseIdAsync(UserId, exerciseId);
            var response = exerciseSettings == null ? null : ExerciseSettingsResponse.FromExerciseSettings(exerciseSettings);

            // No override is a routine outcome (not every exercise has one), so return 200 with a
            // literal JSON null body rather than 404 - callers resolve defaults on every exercise
            // add/change. Ok(null) would be collapsed into 204 by the default output formatter, so
            // JsonResult is used instead to force a real 200 with a null body.
            return new JsonResult(response) { StatusCode = 200 };
        }
        catch (Exception)
        {
            return StatusCode(500, new { error = "An error occurred while retrieving exercise settings by exercise ID" });
        }
    }

    [HttpPatch]
    public async Task<ActionResult<UserDto>> UpdateMyInfo([FromBody] PatchUserDto patchDto)
    {
        try
        {
            var updatedUser = await _userService.UpdateUserAsync(UserId, patchDto);
            return Ok(UserDto.FromUser(updatedUser));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Error updating user info: {Message}", ex.Message);
            return Conflict(new { error = ex.Message });
        }
        catch (Exception)
        {
            return StatusCode(500, new { error = "An error occurred while updating user info" });
        }
    }
    
    [HttpPatch("settings")]
    public async Task<ActionResult<UserSettingsDto>> UpdateMySettings([FromBody] PatchUserSettingsDto patchDto)
    {
        try
        {
            var updatedSettings = await _userSettingsService.UpdateUserSettingsAsync(UserId, patchDto);
            return Ok(UserSettingsDto.FromUserSettings(updatedSettings));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (Exception)
        {
            return StatusCode(500, new { error = "An error occurred while updating user settings" });
        }
    }

    [HttpPut("settings/exercises/{exerciseId:int}")]
    public async Task<ActionResult<ExerciseSettingsResponse>> AddOrUpdateMyExerciseSettings(
        int exerciseId, [FromBody] ExerciseSettingsRequest settingsRequest)
    {
        try
        {
            var exerciseSettings = await _exerciseSettingsService.UpsertExerciseSettingsAsync(UserId, exerciseId, settingsRequest);
            
            // UpsertExerciseSettingsAsync returns null if the settings were deleted
            // (i.e., the user set all settings to their default values)
            if (exerciseSettings == null)
            {
                return NoContent();
            }
            
            return Ok(ExerciseSettingsResponse.FromExerciseSettings(exerciseSettings));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (FieldValidationException ex)
        {
            return ValidationProblem(ex.Errors.ToModelState());
        }
        catch (Exception)
        {
            return StatusCode(500, new { error = "An error occurred while adding or updating exercise settings" });
        }
    }

    [HttpDelete("settings/exercises/{exerciseId:int}")]
    public async Task<ActionResult> DeleteMyExerciseSettingsByExerciseId(int exerciseId)
    {
        try
        {
            await _exerciseSettingsService.DeleteExerciseSettingsAsync(UserId, exerciseId);
            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (Exception)
        {
            return StatusCode(500, new { error = "An error occurred while deleting exercise settings" });
        }
    }
}