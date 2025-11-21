using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("PayRegisterItems", Schema = "HRMS")]
    public class PayRegisterItem
    {
        [Key] public int Id { get; set; }

        [Required] public int PayRegisterId { get; set; }
        [ForeignKey(nameof(PayRegisterId))] public PayRegister PayRegister { get; set; } = null!;

        public int ComponentId { get; set; }
        [MaxLength(200)] public string ComponentName { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public bool IsManual { get; set; }
        public bool IsAdd { get; set; }
        public bool IsDeduct { get; set; }
    }
}
