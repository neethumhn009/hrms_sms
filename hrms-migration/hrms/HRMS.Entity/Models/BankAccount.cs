using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("BankAccounts", Schema ="HRMS")]
    public class BankAccount
    {
        [Key]
        public int Id { get; set; }
        public required Guid? UserId { get; set; }
        public required string AccountHolderName { get; set; }
        [MaxLength(30)]
        public required string AccountNumber { get; set; }
        [MaxLength(30)]
        public required string BankName { get; set; }
        [MaxLength(30)]
        public required string BranchName { get; set; }
        [MaxLength(30)]
        public required string IfscCode { get; set; }
        [MaxLength(30)]
        public string? City { get; set; }
        public string? EsiNumber { get; set; }
        public string? PfNumber { get; set; }
    }
}
