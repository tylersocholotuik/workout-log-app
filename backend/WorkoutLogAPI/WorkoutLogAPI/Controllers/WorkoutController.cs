using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkoutLogAPI.Services;
using WorkoutLogAPI.DTOs.Workouts;
using WorkoutLogAPI.Extensions;

namespace WorkoutLogAPI.Controllers;

[Authorize]
[ApiController]
[Route("api/workouts")]
public class WorkoutController(WorkoutService workoutService) : ControllerBase
{
    private string UserId => this.GetUserId();

    #region GetUserWorkouts
    [HttpGet]
    public async Task<ActionResult<List<WorkoutDto>>> GetUserWorkouts()
    {
        var workouts = await workoutService.GetUserWorkouts(UserId);
        return Ok(workouts.Select(WorkoutDto.FromWorkout).ToList());
    }
    #endregion

    #region GetActiveWorkout
    [HttpGet("active")]
    public async Task<ActionResult<WorkoutDto>> GetActiveWorkout()
    {
        var workout = await workoutService.GetActiveWorkout(UserId);

        if (workout == null)
        {
            return NoContent();
        }

        return Ok(WorkoutDto.FromWorkout(workout));
    }
    #endregion

    #region GetWorkoutById
    [HttpGet("{id}")]
    public async Task<ActionResult<WorkoutDto>> GetWorkoutById(string id)
    {
        var workout = await workoutService.GetWorkoutById(id, UserId);
        return Ok(WorkoutDto.FromWorkout(workout));
    }
    #endregion

    #region GetExerciseHistory
    [HttpGet("exercise-history/{exerciseId}")]
    public async Task<ActionResult<List<ExerciseHistoryDto>>> GetExerciseHistory(int exerciseId)
    {
        var history = await workoutService.GetExerciseHistory(exerciseId, UserId);
        return Ok(history.Select(ExerciseHistoryDto.FromWorkoutExercise).ToList());
    }
    #endregion

    #region CreateWorkout
    [HttpPost]
    public async Task<ActionResult<WorkoutDto>> CreateWorkout([FromBody] WorkoutDto workoutDto)
    {
        var workout = await workoutService.CreateWorkout(workoutDto, UserId);
        return CreatedAtAction(nameof(GetWorkoutById), new { id = workout.Id }, WorkoutDto.FromWorkout(workout));
    }
    #endregion

    #region UpdateWorkout
    [HttpPut("{id}")]
    public async Task<ActionResult<WorkoutDto>> UpdateWorkout(string id, [FromBody] WorkoutDto workoutDto)
    {
        var workout = await workoutService.UpdateWorkout(id, workoutDto, UserId);
        return Ok(WorkoutDto.FromWorkout(workout));
    }
    #endregion

    #region FinishWorkout
    [HttpPatch("{id}/finish")]
    public async Task<ActionResult> FinishWorkout(string id)
    {
        await workoutService.FinishWorkout(id, UserId);
        return Ok();
    }
    #endregion

    #region DeleteWorkout
    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteWorkout(string id)
    {
        await workoutService.DeleteWorkout(id, UserId);
        return NoContent();
    }
    #endregion
}
