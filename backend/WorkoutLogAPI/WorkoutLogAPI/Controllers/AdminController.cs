using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkoutLogAPI.DTOs.Admin;
using WorkoutLogAPI.Services;

namespace WorkoutLogAPI.Controllers;

[Authorize(Policy = "AdminOnly")]
[ApiController]
[Route("api/admin")]
public class AdminController(WorkoutService workoutService, UserService userService, IConfiguration configuration) : ControllerBase
{
    [HttpDelete("workouts")]
    // Used to clean up Playwright test user workouts.
    public async Task<IActionResult> HardDeleteTestWorkouts([FromBody] HardDeleteTestWorkoutsRequest request)
    {
        // This endpoint is only enabled in development and staging environments to prevent accidental deletion of user data in production.
        var isEndpointEnabled = configuration.GetValue<bool>("AdminEndpoints:HardDeleteTestWorkoutsEnabled");

        if (!isEndpointEnabled)
        {
            return NotFound();
        }

        var user = await userService.GetUserByEmailAsync(request.email);

        await workoutService.HardDeleteUserWorkouts(user.Id);

        return NoContent();
    }
}
