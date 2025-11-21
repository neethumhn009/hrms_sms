using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

// Dtos/PayRegisterItemDto.cs
namespace HRMS.Entity.DTO.PayRegisterDTO
{
    public class PayRegisterItemDto
    {
        public int ComponentId { get; set; }
        public string ComponentName { get; set; } = "";
        public decimal Amount { get; set; }
        public bool IsManual { get; set; }
        public bool IsAdd { get; set; }
        public bool IsDeduct { get; set; }
    }
}
