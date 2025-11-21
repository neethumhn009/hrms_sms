using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.BankAccountDTO
{
    public class BankAccountUpdateDto
    {
        [Required(ErrorMessage = "User ID is required")]
        public Guid UserId { get; set; }

        [Required(ErrorMessage = "Account holder name is required")]
        [MaxLength(100, ErrorMessage = "Account holder name cannot exceed 100 characters")]
        [MinLength(2, ErrorMessage = "Account holder name must be at least 2 characters")]
        [RegularExpression(@"^[a-zA-Z\s]+$", ErrorMessage = "Account holder name can only contain letters and spaces")]
        public required string AccountHolderName { get; set; }

        [Required(ErrorMessage = "Account number is required")]
        [MaxLength(30, ErrorMessage = "Account number cannot exceed 30 characters")]
        [MinLength(8, ErrorMessage = "Account number must be at least 8 characters")]
        [RegularExpression(@"^[0-9]+$", ErrorMessage = "Account number can only contain numbers")]
        public required string AccountNumber { get; set; }

        [Required(ErrorMessage = "Bank name is required")]
        [MaxLength(30, ErrorMessage = "Bank name cannot exceed 30 characters")]
        [MinLength(2, ErrorMessage = "Bank name must be at least 2 characters")]
        public required string BankName { get; set; }

        [Required(ErrorMessage = "Branch name is required")]
        [MaxLength(30, ErrorMessage = "Branch name cannot exceed 30 characters")]
        [MinLength(2, ErrorMessage = "Branch name must be at least 2 characters")]
        public required string BranchName { get; set; }

        [Required(ErrorMessage = "IFSC code is required")]
        [MaxLength(30, ErrorMessage = "IFSC code cannot exceed 30 characters")]
        [RegularExpression(@"^[A-Z]{4}0[A-Z0-9]{6}$", ErrorMessage = "IFSC code must be in valid format (e.g., SBIN0001234)")]
        public required string IfscCode { get; set; }

        [MaxLength(30, ErrorMessage = "City name cannot exceed 30 characters")]
        [RegularExpression(@"^[a-zA-Z\s]*$", ErrorMessage = "City name can only contain letters and spaces")]
        public string? City { get; set; }

        [MaxLength(30, ErrorMessage = "ESI number cannot exceed 30 characters")]
        [RegularExpression(@"^[0-9]*$", ErrorMessage = "ESI number can only contain numbers")]
        public string? EsiNumber { get; set; }

        [MaxLength(12, ErrorMessage = "PF number cannot exceed characters")]
        // [RegularExpression(@"^[A-Z]{2}/[A-Z]{3}/[0-9]{7}/[0-9]{3}/[0-9]{7}$", ErrorMessage = "PF number must be in valid format (e.g., KA/BNG/1234567/123/1234567)")]
        public string? PfNumber { get; set; }
    }
}

