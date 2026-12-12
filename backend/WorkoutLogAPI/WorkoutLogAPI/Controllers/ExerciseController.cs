using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkoutLogAPI.DTOs.Exercises;
using WorkoutLogAPI.Models;
using WorkoutLogAPI.Services;
using WorkoutLogAPI.Extensions;

namespace WorkoutLogAPI.Controllers;

[Authorize]
[ApiController]
[Route("api/exercises")]
public class ExerciseController(ExerciseService exerciseService) : ControllerBase
{
    private string UserId => this.GetUserId();

    [HttpGet]
    public async Task<ActionResult<List<ExerciseDto>>> GetExercises()
    {
        List<Exercise> exercises = await exerciseService.GetExercises(UserId);
        List<ExerciseDto> exerciseDtos = exercises.Select(ExerciseDto.FromExercise).ToList();
        return Ok(exerciseDtos);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ExerciseDto>> GetExerciseById(int id)
    {
        var exercise = await exerciseService.GetExerciseById(id, UserId);
        return Ok(ExerciseDto.FromExercise(exercise));
    }

    [HttpPost]
    public async Task<ActionResult<ExerciseDto>> CreateUserExercise([FromBody] ExerciseDto exerciseDto)
    {
        var exerciseEntity = await exerciseService.CreateUserExercise(UserId, exerciseDto);
        return CreatedAtAction(nameof(GetExerciseById), new { id = exerciseEntity.Id }, ExerciseDto.FromExercise(exerciseEntity));
    }
}
