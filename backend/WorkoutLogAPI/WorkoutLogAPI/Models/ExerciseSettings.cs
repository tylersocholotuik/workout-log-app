using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using WorkoutLogAPI.Enums;

namespace WorkoutLogAPI.Models;

[Table("exercise_settings")]
[PrimaryKey(nameof(ExerciseId), nameof(UserId))]
public class ExerciseSettings : IAuditableEntity
{
    [Column("exercise_id")]
    public int ExerciseId { get; set; }
    
    [Column("user_id")]
    public string UserId { get; set; } = null!;

    [Column("weight_unit")] 
    public WeightUnit? WeightUnit { get; set; } = null;
    
    [Column("distance_unit")]
    public DistanceUnit? DistanceUnit { get; set; } = null;
    
    [Column("effort_type")]
    public EffortRatingType? EffortType { get; set; } = null;
    
    [Column("show_one_rep_max")]
    public bool? ShowOneRepMax { get; set; } = null;
    
    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")] 
    public DateTime? UpdatedAt { get; set; } = null;
    
    // Navigation properties
    // Only ExerciseId navigation property is needed for exercise name display.
    [ForeignKey(nameof(ExerciseId))]
    public Exercise Exercise { get; set; } = null!;
}