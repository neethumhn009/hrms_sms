using HRMS.Entity.DTO.SalaryStructureDTO;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.Json.Serialization;

namespace HRMS.Entity.DTO.SalaryStructureDTO
{
    public class SalaryStructureItemDto
    {
        public int Id { get; set; }
        public int ComponentId { get; set; }
        public string? ComponentName { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Amount cannot be negative.")]
        public decimal? Amount { get; set; }
        public bool IsManual { get; set; }
    }

    public class SalaryStructureDto
    {
        public int Id { get; set; }
        public Guid? AdminId { get; set; }
        public Guid? UserId { get; set; }
        public int SchoolId { get; set; }
        public string Name { get; set; } = default!;
        public string? Description { get; set; }
        
        [JsonIgnore]
        public DateTime CreatedAt { get; set; }
        
        [JsonPropertyName("createdAt")]
        public string CreatedAtDate => CreatedAt.ToString("yyyy-MM-dd");
        
        public IEnumerable<SalaryStructureItemDto> Items { get; set; } = Array.Empty<SalaryStructureItemDto>();
    }


    public class SalaryStructureItemCreateDto
    {
        [Required, Range(1, int.MaxValue, ErrorMessage = "componentId must be > 0")]
        public int ComponentId { get; set; }

        // Optional; if omitted, service can derive or treat as 0 depending on your rules
        [Range(0, double.MaxValue, ErrorMessage = "Amount cannot be negative.")]
        public decimal? Amount { get; set; }
    }


    public class SalaryStructureCreateDto
    {
        [Required] public Guid? AdminId { get; set; }

        [Required, Range(1, int.MaxValue, ErrorMessage = "schoolId must be > 0")]
        [DefaultValue(1)]
        public int SchoolId { get; set; } = 1!;

        [Required, MaxLength(100)]
        [RegularExpression(@"^(?=.{1,100000000}$)(?=.*[A-Za-z])[A-Za-z0-9]+(?:[ -][A-Za-z0-9]+)*$",
       ErrorMessage = "Name may contain letters/numbers and single spaces or hyphens, and must include at least one letter.")]
        [DefaultValue("Component Name")]
        public string Name { get; set; } = "Salary Structure Name"!;
        [MaxLength(500)] public string? Description { get; set; }

        [Required] public List<SalaryStructureItemCreateDto> Items { get; set; } = new();
    }

    public class SalaryStructureUpdateDto
    {
        [Required, Range(1, int.MaxValue, ErrorMessage = "schoolId must be > 0")]
        [DefaultValue(1)]
        public int? SchoolId {get; set; } = 1!;
        public Guid? AdminId { get; set; }

        [MaxLength(100)]
        [RegularExpression(@"^(?=.{1,100000000}$)(?=.*[A-Za-z])[A-Za-z0-9]+(?:[ -][A-Za-z0-9]+)*$",
         ErrorMessage = "Name may contain letters/numbers and single spaces or hyphens, and must include at least one letter.")]
        [DefaultValue("Salary Structure Name")]
        public string? Name { get; set; } = "Salary Structure Name"!;
        [MaxLength(500)] public string? Description { get; set; }
        public List<SalaryStructureItemCreateDto>? Items { get; set; }
    }

    public class SalaryStructureAddItemsDto
    {
        [Required]
        public List<SalaryStructureItemCreateDto> Items { get; set; } = new();
    }

    public class SalaryStructureUpdateItemDto
    {
        [Range(0, double.MaxValue, ErrorMessage = "Amount cannot be negative.")]
        public decimal Amount { get; set; }
    }

}