using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.SalaryComponentDTO
{
    public class SalaryComponentDto
    {
        public int Id { get; set; }
        public Guid? AdminId { get; set; }
        public int SchoolId { get; set; }
        public string? ComponentName { get; set; }
        public string? Description { get; set; }
        public int? ParentComponentNameId { get; set; }
        public string? ParentComponentName { get; set; }
        public float? Percent { get; set; }
        public bool IsAdd { get; set; }
        public bool IsDeduct { get; set; }
        public bool IsNet { get; set; }
    }


    public class SalaryComponentCreateDto
    {
        public Guid? AdminId { get; set; }
        public int SchoolId { get; set; }

        [Required, MaxLength(50)]
        [RegularExpression(
        @"[A-Za-z]+(?:[ -][A-Za-z]+)*$",
        ErrorMessage = "ComponentName may contain Alphabets and single spaces or hyphens between words.")]
        [DefaultValue("Component Name")]
        public string ComponentName { get; set; } = "Component Name"!;

        [MaxLength(200)]
        public string? Description { get; set; }
        public int? ParentComponentNameId { get; set; }

        [Range(0, 100, ErrorMessage = "Percent cannot be negative or exceed 100")]
        public float? Percent { get; set; }
        public bool IsAdd { get; set; } = false;
        public bool IsDeduct { get; set; } = false;
    }

    public class SalaryComponentUpdateDto
    {
        public int SchoolId { get; set; }
        public Guid? AdminId { get; set; }

        [MaxLength(50)]
        [RegularExpression(
        @"[A-Za-z]+(?:[ -][A-Za-z]+)*$",
        ErrorMessage = "ComponentName may contain Alphabets and single spaces or hyphens between words.")]
        [DefaultValue("Component Name")]
        public string ComponentName { get; set; } = "Component Name"!;

        [MaxLength(200)]
        public string? Description { get; set; }
        public int? ParentComponentNameId { get; set; }

        [Range(0, 100, ErrorMessage = "Percent cannot be negative or exceed 100")]
        public float? Percent { get; set; }
        public bool? IsAdd { get; set; }
        public bool? IsDeduct { get; set; }

    }
}
