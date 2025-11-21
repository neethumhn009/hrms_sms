using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{

    [Table("WorkWeeks", Schema = "HRMS")]
    public class WorkWeek
    {
        [Key] public int Id { get; set; }

        // CHANGED: int? -> Guid?
        public Guid? AdminId { get; set; }

        public int SchoolId { get; set; }
        [MaxLength(50)]  public string? OffDay { get; set; }
        [MaxLength(500)] public string? Description { get; set; }
        [MaxLength(100)] public string? RuleName { get; set; }

        // Optional header flag
        public bool? HalfDay { get; set; }

        [MaxLength(50)] public string? Day1  { get; set; }
        [MaxLength(50)] public string? Day2  { get; set; }
        [MaxLength(50)] public string? Day3  { get; set; }
        [MaxLength(50)] public string? Day4  { get; set; }
        [MaxLength(50)] public string? Day5  { get; set; }
        [MaxLength(50)] public string? Day6  { get; set; }
        [MaxLength(50)] public string? Day7  { get; set; }
        [MaxLength(50)] public string? Day8  { get; set; }
        [MaxLength(50)] public string? Day9  { get; set; }
        [MaxLength(50)] public string? Day10 { get; set; }
        [MaxLength(50)] public string? Day11 { get; set; }
        [MaxLength(50)] public string? Day12 { get; set; }
        [MaxLength(50)] public string? Day13 { get; set; }
        [MaxLength(50)] public string? Day14 { get; set; }
        [MaxLength(50)] public string? Day15 { get; set; }
        [MaxLength(50)] public string? Day16 { get; set; }
        [MaxLength(50)] public string? Day17 { get; set; }
        [MaxLength(50)] public string? Day18 { get; set; }
        [MaxLength(50)] public string? Day19 { get; set; }
        [MaxLength(50)] public string? Day20 { get; set; }
        [MaxLength(50)] public string? Day21 { get; set; }
        [MaxLength(50)] public string? Day22 { get; set; }
        [MaxLength(50)] public string? Day23 { get; set; }
        [MaxLength(50)] public string? Day24 { get; set; }
        [MaxLength(50)] public string? Day25 { get; set; }
        [MaxLength(50)] public string? Day26 { get; set; }
        [MaxLength(50)] public string? Day27 { get; set; }
        [MaxLength(50)] public string? Day28 { get; set; }
        [MaxLength(50)] public string? Day29 { get; set; }
        [MaxLength(50)] public string? Day30 { get; set; }
        [MaxLength(50)] public string? Day31 { get; set; }
        [MaxLength(50)] public string? Day32 { get; set; }
        [MaxLength(50)] public string? Day33 { get; set; }
        [MaxLength(50)] public string? Day34 { get; set; }
        [MaxLength(50)] public string? Day35 { get; set; }

       
    }
}
